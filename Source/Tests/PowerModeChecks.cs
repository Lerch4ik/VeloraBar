using System;
using System.IO;
using System.Threading.Tasks;

// Local self-checks never change the host's power preferences.
internal static class PowerModeChecks {
 static void Check(bool state,string scenario){
  if(!state)throw new InvalidDataException("Питание · "+scenario);
 }
 internal static void Run(){
  bool? source=true;
  int[] selected={1,1};
  int requests=0,delays=0;
  bool legacy=false;
  uint error=0;
  Func<bool,LaptopPower.State> read=ac=>new LaptopPower.State{
   Selected=selected[ac?1:0],Effective=0,Legacy=legacy,Error=error};
  Func<bool,int,bool,uint> write=(ac,index,old)=>{
   Check(old==legacy,"выбор API");requests++;selected[ac?1:0]=index;return 0;
  };
  Func<int,Task> wait=ms=>{delays++;return Task.FromResult(true);};
  var modes=new LaptopPower(()=>source,read,write,wait);
  Check(modes.Select(2).Result==""&&selected[1]==2&&selected[0]==1&&read(true).Hint.Contains("Экономия"),
   "максимум от сети, ограничение Windows");
  Check(modes.Select(2).Result==""&&requests==1,"повторное нажатие");
  source=false;
  Check(modes.Select(0).Result==""&&selected[0]==0&&selected[1]==2&&read(false).Hint=="","экономия от батареи");
  legacy=true;
  Check(modes.Select(1).Result==""&&selected[0]==1&&selected[1]==2&&requests==3,"баланс на предыдущей версии Windows");
  error=5;
  Check(modes.Select(0).Result!=""&&requests==3&&!modes.Busy,"отказ чтения");
  error=0;source=null;
  Check(modes.Select(0).Result!=""&&modes.Select(-1).Result!=""&&modes.Select(3).Result!=""&&requests==3,"неизвестный источник");
  source=true;
  modes=new LaptopPower(()=>source,read,(ac,index,old)=>5,wait);
  Check(modes.Select(0).Result.Contains("запрещает")&&delays==0,"запрет записи");
  requests=0;
  modes=new LaptopPower(()=>source,read,(ac,index,old)=>{requests++;return 0;},ms=>{
   if(++delays==3)selected[1]=1;
   return Task.FromResult(true);
  });
  Check(modes.Select(1).Result==""&&requests==1&&delays==3&&!modes.Busy,"отложенное подтверждение");
  modes=new LaptopPower(()=>source,read,(ac,index,old)=>{requests++;return 0;},wait);
  Check(modes.Select(2).Result!=""&&requests==2&&delays==9&&!modes.Busy,"Windows не подтвердила режим");
  modes=new LaptopPower(()=>source,read,(ac,index,old)=>{source=false;requests++;return 0;},wait);
  Check(modes.Select(2).Result.Contains("изменилось")&&requests==3&&selected[0]==1,"отключение зарядки в процессе записи");
  var pending=new TaskCompletionSource<bool>();
  var acknowledged=new TaskCompletionSource<bool>();
  var locked=new LaptopPower(()=>source,read,(ac,index,old)=>{requests++;return 0;},ms=>{
   pending.TrySetResult(true);return acknowledged.Task;
  });
  var active=locked.Select(2);
  Check(pending.Task.Wait(3000)&&locked.Busy&&locked.Select(0).Result!=""&&requests==4,"двойное нажатие");
  selected[0]=2;acknowledged.SetResult(true);
  Check(active.Result==""&&!locked.Busy,"подтверждение после повторного нажатия");
  Console.WriteLine("PASS: AC/DC isolation, effective mode override, delayed confirmation, denial, timeout, unknown and changing power source");
 }
}
