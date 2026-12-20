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
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 static bool missing,muted;
 static string selected="in1",speaker="out1";
 static AuraAudio.AudioDevice[] FakeDevices(bool input){
  if(input&&missing)return new AuraAudio.AudioDevice[0];
  return Enumerable.Range(1,2).Select(i=>new AuraAudio.AudioDevice{Id=(input?"in":"out")+i,Name=(input?"Mic":"Speaker")+i+new string('X',90),Current=(input?selected:speaker).EndsWith(i.ToString())}).ToArray();
 }
 static void FakeChoose(string id){if(id.StartsWith("in"))selected=id;else speaker=id;}
 static bool FakeMic(bool toggle,out string id){id=selected;if(toggle)muted=!muted;return muted;}
 void MixerChecks(){
  LogPerf("Mixer size "+card.ActualWidth+" x "+card.ActualHeight);
  Action<string> click=tip=>{
   var btn=Inspect<Button>(card).Single(x=>(x.ToolTip as string??"").StartsWith(tip));
   btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
  };
  click("Устройство ввода");click("Mic2");
  if(selected!="in2"||speaker!="out1"||Inspect<Slider>(card).Count()!=19)throw new Exception("Input");
  click("Выключить микрофон");
  if(!muted)throw new Exception("Mute");
  click("Устройство вывода");click("Speaker2");
  if(selected!="in2"||speaker!="out2"||!muted)throw new Exception("Output");
  missing=true;click("Устройство ввода");
  if(!Inspect<TextBlock>(card).Any(t=>t.Text=="Нет доступных устройств ввода")||card.ActualWidth>384)throw new Exception("Missing");
  LogPerf("PASS input, mute, independent output, long labels, missing input, restored 19 sliders");
 }
}
