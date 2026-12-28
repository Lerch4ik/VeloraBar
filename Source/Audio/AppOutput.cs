using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

public static partial class AuraAudio {
 // Windows 11 AudioPolicyConfig. This is a private Windows ABI; do not
 // attempt calls with an unknown IID, or fall back to changing global audio.
 [ComImport, Guid("AB3D4648-E242-459F-B02F-541C70306324"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IAppPolicy {
  // 3 IInspectable slots and 19 methods preceding the routing API.
  void GetIids();void GetRuntimeClassName();void GetTrustLevel();
  void SubscribeVolume();void UnsubscribeVolume();void SubscribeRinger();void UnsubscribeRinger();
  void SetGain();void GetGain();void ActiveGroup();void Endpoints();void Context();
  void SetMute();void GetMute();void SetRinger();void GetRinger();
  void SetChatApp();void ResetChatApp();void GetChatApp();void ChatApps();
  void SubscribeChat();void UnsubscribeChat();
  [PreserveSig] int Set(uint pid,int flow,int role,IntPtr endpoint);
  [PreserveSig] int Get(uint pid,int flow,int role,out IntPtr endpoint);
 }
 [DllImport("combase.dll",ExactSpelling=true)]
 static extern int RoGetActivationFactory(IntPtr name,ref Guid iid,out IAppPolicy value);

 const string RenderPrefix=@"\\?\SWD#MMDEVAPI#";
 const string RenderClass="#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
 internal static string PackOutput(string id){return String.IsNullOrEmpty(id)?"":RenderPrefix+id+RenderClass;}
 internal static string UnpackOutput(string path){
  if(String.IsNullOrEmpty(path))return "";
  if(!path.StartsWith(RenderPrefix,StringComparison.OrdinalIgnoreCase)||!path.EndsWith(RenderClass,StringComparison.OrdinalIgnoreCase))
   throw new NotSupportedException();
  return path.Substring(RenderPrefix.Length,path.Length-RenderPrefix.Length-RenderClass.Length);
 }
 static IAppPolicy AppPolicy(){
  IntPtr name=WindowsRuntimeMarshal.StringToHString("Windows.Media.Internal.AudioPolicyConfig");
  try{
   var id=typeof(IAppPolicy).GUID;IAppPolicy policy;
   Marshal.ThrowExceptionForHR(RoGetActivationFactory(name,ref id,out policy));
   return policy;
  }finally{WindowsRuntimeMarshal.FreeHString(name);}
 }
 static string ReadOutput(IAppPolicy policy,uint pid,int role){
  IntPtr path=IntPtr.Zero;
  try{
   int hr=policy.Get(pid,0,role,out path);
   if(hr==unchecked((int)0x80070490))return ""; // No per-app preference.
   Marshal.ThrowExceptionForHR(hr);
   return path==IntPtr.Zero?"":UnpackOutput(WindowsRuntimeMarshal.PtrToStringHString(path));
  }finally{if(path!=IntPtr.Zero)WindowsRuntimeMarshal.FreeHString(path);}
 }
 static void WriteOutput(IAppPolicy policy,uint pid,int role,string id){
  IntPtr path=String.IsNullOrEmpty(id)?IntPtr.Zero:WindowsRuntimeMarshal.StringToHString(PackOutput(id));
  try{Marshal.ThrowExceptionForHR(policy.Set(pid,0,role,path));}
  finally{if(path!=IntPtr.Zero)WindowsRuntimeMarshal.FreeHString(path);}
 }
 internal static string MixerIdentity(string path,string appId){
  if(!String.IsNullOrEmpty(appId)&&appId.Contains("!"))return "package:"+appId.ToLowerInvariant();
  return !String.IsNullOrEmpty(path)?"file:"+path.ToLowerInvariant():"";
 }
 static string Identity(uint pid){return pid==0?"":MixerIdentity(AuraNative.ProcessFile(pid),AuraNative.ProcessAppId(pid));}
 internal static string AppOutput(Row row,string desired=null){
  // The process may have exited (or its PID been reused) during a selection.
  if(String.IsNullOrEmpty(row.Identity)||row.Identity!=Identity(row.Pid))throw new InvalidOperationException();
  if(!String.IsNullOrEmpty(desired)&&!Devices(false).Any(d=>d.Id==desired))throw new InvalidOperationException();
  IAppPolicy policy=AppPolicy();
  try{
   string previous=ReadOutput(policy,row.Pid,1);
   if(desired==null)return previous;
   string console=ReadOutput(policy,row.Pid,0);
   WriteOutput(policy,row.Pid,1,desired);
   try{
    WriteOutput(policy,row.Pid,0,desired);
    if(!String.Equals(ReadOutput(policy,row.Pid,1),desired,StringComparison.OrdinalIgnoreCase)||
       !String.Equals(ReadOutput(policy,row.Pid,0),desired,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException();
   }catch{
    if(Identity(row.Pid)==row.Identity){
     try{WriteOutput(policy,row.Pid,1,previous);}catch{}
     try{WriteOutput(policy,row.Pid,0,console);}catch{}
    }
    throw;
   }
   return desired;
  }finally{Release(policy);}
 }
}
