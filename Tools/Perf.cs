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
  a.demo=false;a.checking=false;
  var button=Inspect<Button>(a.settings).Single(t=>Equals(t.Content,"Проверить"));
  button.IsEnabled=true;
  Action click=()=>{button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));for(int i=0;i<250&&a.updating;i++)Pump(10);if(!button.IsEnabled||a.updating)throw new Exception("Stuck "+checks+" "+button.Content+" "+a.updating+" "+a.ending);};
  click();
  if(!Equals(button.Content,"Проверить")||!Inspect<TextBlock>(a.settings).Any(t=>t.Text.Contains("Установлена последняя версия")))throw new Exception("No update");
  click();
  if(!Equals(button.Content,"Проверить")||!Inspect<TextBlock>(a.settings).Any(t=>t.Text.Contains("проверка сети")))throw new Exception("Error");
  click();
  if(!Equals(button.Content,"Обновиться")||!Inspect<TextBlock>(a.settings).Any(t=>t.Text.Contains("Доступна версия 0.3.0"))||downloads!=0)throw new Exception("Offer");
  click();
  if(downloads!=1||checks!=3||!Equals(button.Content,"Обновиться"))throw new Exception("Confirmation");
  LogPerf("PASS current, network failure, offer with zero downloads, confirmed download, retry");
  a.checking=true;a.demo=true;a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 static int checks,downloads;
 static UpdatePackage FakeCheck(){
  if(++checks==1)return null;
  if(checks==2)throw new InvalidDataException("проверка сети");
  return new UpdatePackage{Version=new Version(0,3,0)};
 }
 static string FakeDownload(){downloads++;throw new IOException("simulated failure");}
}
