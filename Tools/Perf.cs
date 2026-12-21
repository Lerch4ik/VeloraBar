using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

class Perf {
 [STAThread] static int Main(){
  try{LogicTests.Run();Aura.PerfCheck();return 0;}
  catch(Exception e){File.AppendAllText("perf.txt",e.ToString());return 1;}
 }
}
internal sealed partial class Aura {
 static void LogPerf(string s){File.AppendAllText("perf.txt",UpdatePackage.CurrentVersion+" "+s+"\n");}
 static void Measure(string name,int count,Action run){
  run();var samples=new long[5];
  for(int n=0;n<5;n++){
   var sw=Stopwatch.StartNew();
   for(int i=0;i<count;i++)run();
   samples[n]=sw.ElapsedMilliseconds;
  }
  LogPerf(name+" x"+count+" median "+samples.OrderBy(v=>v).ElementAt(2)+" ms");
 }
 static void Pump(int ms){
  var frame=new System.Windows.Threading.DispatcherFrame();
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
  timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();
  System.Windows.Threading.Dispatcher.PushFrame(frame);
 }
 internal static void PerfCheck(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var a=new Aura{checking=true,demo=true,p=new Profile("{}")};
  var d=AuraDesk.Displays().First(m=>(m.Flags&1)!=0);
  var b=new Bar(a,d);a.bars.Add(b);b.Style();b.Position();b.w.Show();b.w.UpdateLayout();
  LogPerf(a.TestUI(b));
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>LogPerf(e.ExceptionObject.ToString());
  app.DispatcherUnhandledException+=(s,e)=>LogPerf(e.Exception.ToString());
  LogPerf("PASS tray geometry, stable rows and delayed layout");
  a.BatteryChecks(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 void BatteryChecks(Bar b){
  game=true;
  LogPerf("Opening battery");BatteryCard(b.Btn("Start"));card.UpdateLayout();
  for(int n=0;n<100&&scanning;n++)Pump(50);
  if(scanButton==null||!scanButton.IsEnabled||scanFailed)throw new Exception("Initial scan");
  LogPerf("Repeat");scanButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  for(int n=0;n<100&&scanning;n++)Pump(50);
  if(!scanButton.IsEnabled||scanFailed)throw new Exception("Button scan");
  var pad=new ControllerBattery.Pad{Key="pad:x:1",Name="GameSir",Details="XInput"};
  var found=new System.Collections.Generic.List<ControllerBattery.Pad>{pad};
  Action render=()=>{ApplyControllers(found);DrawDevices();card.UpdateLayout();};
  Func<string,bool> visible=s=>Inspect<TextBlock>(card).Any(t=>t.Text==s);
  render();if(visible("Нет данных")||visible("GameSir"))throw new Exception("unknown");
  pad.Level="Средний";render();if(!visible("Средний")||devices.ContainsKey(pad.Key))throw new Exception("level");
  pad.Percent=65;render();if(!visible("65%")||visible("Средний"))throw new Exception("percent");
  found.Clear();render();if(devices.ContainsKey(pad.Key)||visible("GameSir"))throw new Exception("disconnect");

  var xbox=new ControllerBattery.Pad{Key="pad:0",Name="Контроллер Xbox 360 для Windows",Hardware="vid_045e&pid_028e",Percent=100};
  var hid=new ControllerBattery.Pad{Key="pad:1",Name="HID",Hardware="vid_0079&pid_0006"};
  found.Add(xbox);found.Add(hid);
  var slot=new ControllerBattery.Pad{Wired=true};
  var slots=new System.Collections.Generic.List<ControllerBattery.Pad>{slot};
  ControllerBattery.Merge(found,slots);render();
  if(visible("100%")||devices.ContainsKey(xbox.Key)||visible(xbox.Name)||visible(hid.Name))throw new Exception("wired");
  slot.Wired=false;slot.Level="Низкий";ControllerBattery.Merge(found,slots);render();
  if(!visible("Низкий")||hid.Level!=null)throw new Exception("wrong slot");
  var measurements=new System.Collections.Generic.List<AuraBatteryHid.Reading>{new AuraBatteryHid.Reading{Id="hid_vid_0079&pid_0006",Name="HID",Percent=43}};
  ApplyHidPads(measurements);render();
  if(!visible("43%")||!visible("Низкий"))throw new Exception("HID report");
  ApplyHidPads(new System.Collections.Generic.List<AuraBatteryHid.Reading>());render();
  if(visible("43%"))throw new Exception("stale");
  xbox.Hardware="vid_3537&pid_1098";
  var gs=new AuraBatteryHid.Reading{Name="GameSir · 2,4 ГГц",Id=@"hid\vid_3537&pid_1098&mi_02\test",Source="GameSir",Percent=22};
  measurements.Add(gs);
  ApplyHidPads(measurements);render();
  if(!visible("22%")||!visible("43%")||visible(xbox.Name))throw new Exception("receiver percent");
  gs.Percent=null;gs.Charging=true;
  ApplyHidPads(measurements);render();
  if(!visible("Заряжается")||visible("22%")||visible(xbox.Name))throw new Exception("charging");
  gs.Charging=false;gs.Status="wake";
  ApplyHidPads(measurements);render();
  if(!visible("Нет ответа")||visible("Заряжается"))throw new Exception("offline");
  gs.Percent=62;ApplyHidPads(new System.Collections.Generic.List<AuraBatteryHid.Reading>{gs});render();
  if(!visible("62%")||visible(hid.Name)||visible(xbox.Name)||visible("Нет данных"))throw new Exception("extra HID");
  hid.Charging=true;render();if(!visible("Заряжается"))throw new Exception("charging without percentage");
  devices.Clear();found.Clear();ApplyHidPads(new System.Collections.Generic.List<AuraBatteryHid.Reading>{new AuraBatteryHid.Reading{Id="hid",Name="HID"}});render();
  if(visible("HID")||!visible("Нет данных о заряде. Включи устройство и повтори поиск."))throw new Exception("empty list");
  LogPerf("PASS 62 percent without extra HID, charging, empty list");
  CloseCard();game=false;
  LogPerf("PASS GameSir 3537:1098, 22 percent, charging, no response, extra HID");
 }
}
