using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

// Windows records current capability use for the signed-in user here. Never open
// a capture endpoint, resolve paths from the registry or persist this snapshot.
internal sealed class PrivacyUsage : IDisposable {
 const string Store=@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
 [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 [DllImport("advapi32.dll",ExactSpelling=true)]
 static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key,bool subtree,uint filter,SafeWaitHandle changed,bool asynchronous);

 // An empty array means no active entries. Null means the data is unavailable.
 internal string[] Microphone,Camera;
 internal bool MicOn{get{return Microphone!=null&&Microphone.Length!=0;}}
 internal bool CameraOn{get{return Camera!=null&&Camera.Length!=0;}}
 internal bool Active{get{return MicOn||CameraOn;}}
 static bool Same(string[] a,string[] b){return a==b||a!=null&&b!=null&&a.SequenceEqual(b);}
 internal bool Matches(PrivacyUsage other){
  return other!=null&&Same(Microphone,other.Microphone)&&Same(Camera,other.Camera);
 }
 internal static bool InUse(object start,object stop,long boot,long now){
  // Consent alone, a missing stop or an orphaned entry from a previous boot
  // is not evidence of live use. CAM explicitly writes a zero QWORD on start.
  return start is long&&stop is long&&(long)stop==0&&(long)start>0&&(long)start>=boot&&(long)start<=now;
 }
 static string Stem(string key,bool desktop){
  if(desktop||key.IndexOf('#')>=0){
   string file=key.Substring(key.LastIndexOfAny(new[]{'#','\\','/'})+1);
   return file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?file.Substring(0,file.Length-4):file;
  }
  int suffix=key.IndexOfAny(new[]{'_','!'});
  return suffix>0?key.Substring(0,suffix):key;
 }
 internal static string AppName(string key,bool desktop){
  string name=Regex.Replace(Stem(key,desktop),@"[\p{Cc}\p{Cf}]","").Trim();
  switch(name.ToLowerInvariant()){
   case "chrome":return "Google Chrome";
   case "msedge":return "Microsoft Edge";
   case "firefox":return "Mozilla Firefox";
   case "ms-teams":case "teams":case "msteams":case "microsoftteams":return "Microsoft Teams";
   case "microsoft.windowscamera":return "Камера Windows";
   case "microsoft.windowssoundrecorder":return "Звукозапись Windows";
   case "microsoft.skypeapp":return "Skype";
   case "telegrammessengerllp.telegramdesktop":return "Telegram Desktop";
   default:return name.Length==0?"Неизвестное приложение":name;
  }
 }
 static bool DesktopStillRunning(string key,long start){
  // Desktop crashes can leave a zero stop behind until the next session.
  // Never start or load the executable named by the key.
  string stem=Stem(key,true);
  if(stem.Length==0)return true;
  try{
   bool live=false;
   foreach(var proc in Process.GetProcessesByName(stem)){
    using(proc){
     try{if(proc.StartTime.ToUniversalTime().ToFileTimeUtc()<=start)live=true;}
     catch(Exception){live=true;} // A protected process may still be active.
    }
   }
   return live;
  }catch(Exception){return true;}
 }
 static bool Entries(RegistryKey key,bool desktop,HashSet<string> apps,long boot,long now){
  bool complete=true;
  foreach(string name in key.GetSubKeyNames())try{
   using(var entry=key.OpenSubKey(name,false)){
    if(entry==null){complete=false;continue;}
    if(!desktop&&String.Equals(name,"NonPackaged",StringComparison.OrdinalIgnoreCase)){
     complete&=Entries(entry,true,apps,boot,now);
     continue;
    }
    var start=entry.GetValue("LastUsedTimeStart",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    var stop=entry.GetValue("LastUsedTimeStop",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    if(InUse(start,stop,boot,now)&&(!desktop||DesktopStillRunning(name,(long)start)))
     apps.Add(AppName(name,desktop));
   }
  }catch(Exception){complete=false;}
  return complete;
 }

 // Arm before reading. One wait covers both subtrees and coalesces the start
 // and stop value changes. The next scan owns a fresh pair of subscriptions.
 AutoResetEvent changed;
 RegistryKey microphoneKey,cameraKey;
 RegisteredWaitHandle wait;
 bool watching=true;
 string[] Read(string capability,out RegistryKey key){
  key=null;
  try{
   key=Registry.CurrentUser.OpenSubKey(Store+capability,false);
   if(key==null){watching=false;return null;}
   const uint namesAndWrites=1|4,threadAgnostic=0x10000000;
   try{
    if(changed==null||RegNotifyChangeKeyValue(key.Handle,true,namesAndWrites|threadAgnostic,changed.SafeWaitHandle,true)!=0)watching=false;
   }catch(SystemException){watching=false;}
   long now=DateTime.UtcNow.ToFileTimeUtc();
   long boot=now-(long)GetTickCount64()*TimeSpan.TicksPerMillisecond;
   var apps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(!Entries(key,false,apps,boot,now)&&apps.Count==0)return null;
   return apps.OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
  }catch(Exception){watching=false;return null;}
 }
 internal static PrivacyUsage Read(){
  var state=new PrivacyUsage();
  try{state.changed=new AutoResetEvent(false);}catch(SystemException){}
  state.Microphone=state.Read("microphone",out state.microphoneKey);
  state.Camera=state.Read("webcam",out state.cameraKey);
  return state;
 }
 internal bool Watch(Action refresh){
  // Retry if a key has not yet been created. Revalidate active sessions more
  // often than idle ones even if Windows misses a notification.
  if(changed==null)return false;
  try{
   wait=ThreadPool.RegisterWaitForSingleObject(changed,(o,t)=>refresh(),null,!watching?5000:Active?15000:90000,true);
   return true;
  }catch(SystemException){return false;}
 }
 public void Dispose(){
  if(wait!=null)wait.Unregister(null);
  if(microphoneKey!=null)microphoneKey.Dispose();
  if(cameraKey!=null)cameraKey.Dispose();
  if(changed!=null)changed.Dispose();
 }
}
