using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

// These are the Windows power mode GUIDs, not power plans. Never change the
// underlying plan or turn off Energy Saver to force a requested mode.
internal sealed class LaptopPower {
 internal static readonly string[] Names={"Экономия","Баланс","Максимум"};
 static readonly Guid[] modes={
  new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a"),Guid.Empty,
  new Guid("ded574b5-45a0-4f42-8737-46345c09c238")
 };
 [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredACPowerMode(out Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerGetUserConfiguredDCPowerMode(out Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredACPowerMode(ref Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerSetUserConfiguredDCPowerMode(ref Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerGetActualOverlayScheme(out Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid value);
 [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(ref Guid value);

 internal struct State {
  internal int Selected,Effective;
  internal uint Error;
  internal bool Legacy;
  internal string Hint {
   get{
    if(Error!=0)return Failure(Error);
    if(Selected<0)return "Windows использует другой режим";
    if(Effective<0)return "Активный режим неизвестен";
    return Effective==Selected?"":"Сейчас действует «"+Names[Effective]+"»";
   }
  }
 }
 internal static Task<State> Query(bool? ac){
  return Task.Run(()=>ac.HasValue?Read(ac.Value):new State{Selected=-1,Effective=-1,Error=50});
 }
 internal static State Read(bool ac){
  var state=new State{Selected=-1,Effective=-1};
  Guid value;
  try{
   state.Error=ac?PowerGetUserConfiguredACPowerMode(out value):PowerGetUserConfiguredDCPowerMode(out value);
  }catch(EntryPointNotFoundException){
   state.Legacy=true;
   try{state.Error=PowerGetActualOverlayScheme(out value);}
   catch(EntryPointNotFoundException){state.Error=50;return state;}
  }
  if(state.Error==0)state.Selected=Array.IndexOf(modes,value);
  // Only meaningful for the currently connected power source.
  try{if(PowerGetEffectiveOverlayScheme(out value)==0)state.Effective=Array.IndexOf(modes,value);}
  catch(EntryPointNotFoundException){}
  return state;
 }
 internal static uint Write(bool ac,int mode,bool legacy){
  if(mode<0||mode>=modes.Length)return 87;
  Guid value=modes[mode];
  try{
   if(legacy)return PowerSetActiveOverlayScheme(ref value);
   return ac?PowerSetUserConfiguredACPowerMode(ref value):PowerSetUserConfiguredDCPowerMode(ref value);
  }catch(EntryPointNotFoundException){return 50;}
 }
 static string Failure(uint code){
  if(code==5||code==1260)return "Windows запрещает смену режима";
  if(code==50||code==120)return "Управление режимом недоступно";
  return "Ошибка питания Windows · "+code;
 }

 readonly Func<bool?> source;
 readonly Func<bool,State> read;
 readonly Func<bool,int,bool,uint> write;
 readonly Func<int,Task> wait;
 int changing;
 internal bool Busy{get{return Volatile.Read(ref changing)!=0;}}
 internal LaptopPower(Func<bool?> supply,Func<bool,State> query=null,Func<bool,int,bool,uint> set=null,Func<int,Task> delay=null){
  source=supply;read=query??Read;write=set??Write;wait=delay??Task.Delay;
 }
 // A successful write acknowledges a preference. Confirm it for the same
 // source, allowing Windows time to publish the change without writing twice.
 internal async Task<string> Select(int mode){
  if(mode<0||mode>=modes.Length)return Failure(87);
  if(Interlocked.CompareExchange(ref changing,1,0)!=0)return "Дождитесь смены режима";
  try{
   var ac=source();
   if(!ac.HasValue)return "Источник питания неизвестен";
   return await Task.Run(()=>Confirm(mode,ac.Value)).ConfigureAwait(false);
  }finally{Interlocked.Exchange(ref changing,0);}
 }
 async Task<string> Confirm(int mode,bool ac){
   const string changed="Питание изменилось · выберите режим заново";
   var before=read(ac);
   if(source()!=ac)return changed;
   if(before.Error!=0)return Failure(before.Error);
   if(before.Selected==mode)return "";
   uint code=write(ac,mode,before.Legacy);
   if(code!=0)return Failure(code);
   for(int attempt=0;attempt<7;attempt++){
    if(attempt!=0)await wait(150);
    if(source()!=ac)return changed;
    var state=read(ac);
    if(source()!=ac)return changed;
    if(state.Error==0&&state.Selected==mode)return "";
    if(attempt==6&&state.Error!=0)return Failure(state.Error);
   }
   return "Windows не подтвердила смену режима";
 }
}
