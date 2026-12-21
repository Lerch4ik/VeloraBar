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
  a.RecentChecks(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 void RecentChecks(Bar b){
  p=new Profile("{}");
  ClearRecent();recentWindows=null;
  var current=new System.Collections.Generic.Dictionary<long,uint>{{1,10}};
  var opened=new System.Collections.Generic.Dictionary<long,Item>{{1,new Item{package="Example!Test"}}};
  TrackRecent(current,opened);
  TrackRecent(current,opened);
  if(recentApps.Count!=0)throw new Exception("Startup snapshot");
  current=new System.Collections.Generic.Dictionary<long,uint>(current);current[2]=20;opened[2]=new Item{package="NewApp!Test",name="private title"};
  TrackRecent(current,opened);
  if(recentApps.Count!=1||!recentApps[0].EndsWith("NewApp!Test"))throw new Exception("New app");
  for(int i=1;i<=8;i++)RememberApp(@"shell:AppsFolder\Test"+i+"!Test");
  RememberApp(@"shell:AppsFolder\Test5!Test");RememberApp(null);RememberApp("bad.txt");
  TrackRecent(current,opened);
  if(recentApps.Count!=6||recentApps.Distinct().Count()!=6||!recentApps[0].EndsWith("Test5!Test"))throw new Exception("MRU");
  ToggleLauncher(b);launcher.UpdateLayout();
  Func<bool> visible=()=>Inspect<TextBlock>(launcher).Any(t=>t.Text=="Недавно открытые");
  if(!visible())throw new Exception("No recent row");
  var clear=Inspect<Button>(launcher).First(x=>(x.Content as string)=="Очистить"||Inspect<TextBlock>(x).Any(t=>t.Text=="Очистить"));
  clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));launcher.UpdateLayout();
  if(visible()||recentApps.Count!=0)throw new Exception("Clear");
  CloseLauncher();
  p.options["RecentApps"]=false;RememberApp(@"shell:AppsFolder\Test5!Test");
  if(recentApps.Count!=0)throw new Exception("Tracking disabled");
  LogPerf("PASS startup, new windows, MRU, limit, clear, disabled, folder");
 }
}
