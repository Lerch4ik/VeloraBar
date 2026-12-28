using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

public static partial class AuraAudio {
 [ComVisible(true), Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 public interface INewSession {
  [PreserveSig] int OnSessionCreated(IntPtr session);
 }

 // All subscriptions and enumeration live on the same MTA worker. A COM
 // callback only signals the worker, never blocks Core Audio or touches WPF.
 [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
 public sealed class LevelMemory : INewSession {
  readonly AutoResetEvent changed=new AutoResetEvent(false);
  readonly Dictionary<string,IManager> managers=new Dictionary<string,IManager>();
  Dictionary<string,int> requested;
  HashSet<string> known=new HashSet<string>();
  internal LevelMemory(Dictionary<string,int> levels){
   requested=levels;
   var thread=new Thread(Run){Name="VeloraBar · App volumes",IsBackground=true};
   thread.SetApartmentState(ApartmentState.MTA);
   thread.Start();
  }
  public int OnSessionCreated(IntPtr session){
   try{changed.Set();}catch(ObjectDisposedException){}
   return 0;
  }
  internal void Update(Dictionary<string,int> levels){
   Volatile.Write(ref requested,levels);
   OnSessionCreated(IntPtr.Zero);
  }
  void ReleaseManager(string id){
   IManager manager=managers[id];managers.Remove(id);
   try{manager.UnregisterSessionNotification(this);}catch{}
   Release(manager);
  }
  internal static bool FirstVisit(HashSet<string> known,HashSet<string> seen,string id){
   return !String.IsNullOrEmpty(id)&&seen.Add(id)&&!known.Contains(id);
  }
  void Refresh(){
   var seen=new HashSet<string>();
   var endpoints=new HashSet<string>();
   var levels=Volatile.Read(ref requested);
   if(levels==null)return;
   RenderEndpoints((device,id)=>{
    IManager manager;
    if(!managers.TryGetValue(id,out manager)){
     manager=Manager(device);
     try{
      Marshal.ThrowExceptionForHR(manager.RegisterSessionNotification(this));
      managers.Add(id,manager);
     }catch{Release(manager);throw;}
    }
    try{
     VisitSessions(manager,(control,state)=>{
      string instance;uint pid;
      if(control.IsSystemSoundsSession()!=1||control.GetProcessId(out pid)!=0||pid==0||
         control.GetSessionInstanceIdentifier(out instance)<0||!FirstVisit(known,seen,instance))return false;
      int percent;
      if(levels.TryGetValue(Identity(pid),out percent)&&Volatile.Read(ref requested)==levels){
       // Restore once for a new session. Never unmute, reapply on every
       // scan or override a subsequent change made from Windows itself.
       var context=Guid.Empty;
       if(((IVolume)control).SetMasterVolume(percent/100f,ref context)<0)seen.Remove(instance);
      }
      return false;
     });
     endpoints.Add(id);
    }catch{ReleaseManager(id);throw;}
   });
   foreach(string id in managers.Keys.Where(k=>!endpoints.Contains(k)).ToArray())ReleaseManager(id);
   known=seen;
  }
  void Run(){
   try{
    while(Volatile.Read(ref requested)!=null){
     // Driver errors may also be mapped to managed exceptions by Marshal.
     // Keep the worker alive so newly attached endpoints can recover.
     try{Refresh();}catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
     // A slow refresh also discovers newly attached outputs. New sessions
     // on subscribed outputs trigger the event immediately.
     if(Volatile.Read(ref requested)!=null)changed.WaitOne(20000);
    }
   }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
   finally{
    foreach(string id in managers.Keys.ToArray())ReleaseManager(id);
    changed.Dispose();
   }
  }
 }
}

internal sealed partial class Aura {
 AuraAudio.LevelMemory mixerMemory;
 internal static Dictionary<string,int> SavedLevels(Profile profile){
  object entries;var levels=new Dictionary<string,int>();
  if(profile.data.TryGetValue("mixerLevels",out entries)&&entries is Map){
   foreach(var pair in (Map)entries)
    if(pair.Value is int&&(int)pair.Value>=0&&(int)pair.Value<=100&&
       (pair.Key.StartsWith("file:",StringComparison.Ordinal)||pair.Key.StartsWith("package:",StringComparison.Ordinal)))
     levels[pair.Key]=(int)pair.Value;
  }
  return levels;
 }
 void StartMixerLevels(){
  if(demo||checking||ending)return;
  var levels=SavedLevels(p);
  if(levels.Count==0){StopMixerLevels();return;}
  if(mixerMemory==null)mixerMemory=new AuraAudio.LevelMemory(levels);
  else mixerMemory.Update(levels);
 }
 void StopMixerLevels(){
  if(mixerMemory!=null){mixerMemory.Update(null);mixerMemory=null;}
 }
 void RememberMixerLevel(string id,int percent,bool toggle=false){
  if(String.IsNullOrEmpty(id)||percent<0||percent>100)return;
  object entries;
  if(!toggle&&(!p.data.TryGetValue("mixerLevels",out entries)||!(entries is Map)||!((Map)entries).ContainsKey(id)))return;
  var map=Profile.Sub(p.data,"mixerLevels");
  if(toggle&&map.ContainsKey(id))map.Remove(id);
  else{
   if(Profile.Number(map,id,-1,0,100)==percent)return;
   map[id]=percent;
  }
  if(draft!=null)draft.data["mixerLevels"]=new Map(map);
  Save();
  // Coalesce slider movement. Muting and automatic value refreshes never
  // write a remembered level.
  if(toggle)StartMixerLevels();
  else if(!demo&&!checking)Defer("Громкость приложений",150,StartMixerLevels,true);
 }
}
