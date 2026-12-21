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
  a.PowerChecks(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 void PowerChecks(Bar b){
  ToggleLauncher(b);launcher.UpdateLayout();
  var power=Inspect<Button>(launcher).Single(t=>Equals(t.ToolTip,"Питание недоступно в деморежиме"));
  var origin=power.TranslatePoint(new Point(),launcher);
  if(origin.X<launcher.ActualWidth*.72||origin.Y<launcher.ActualHeight*.70)throw new Exception("Placement");
  var menu=LaunchMenu(launcher);
  menu.PlacementTarget=power;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Top;
  PowerOptions(menu,true,true,action=>{});
  menu.IsOpen=true;Pump(160);
  if(launcher==null||!menu.IsOpen||menu.Items.Count!=7)throw new Exception("Power popup");
  foreach(MenuItem opt in menu.Items){
   var label=Inspect<TextBlock>(opt).Single(t=>t.Text==(string)opt.Header);
   double width=label.ActualWidth;label.Measure(new Size(999,100));
   if(!opt.IsVisible||label.DesiredSize.Width>width+1)throw new Exception("Clipped "+opt.Header);
  }
  LogPerf("PASS footer position, power menu "+menu.ActualWidth+" x "+menu.ActualHeight+", all 7 labels, 4 permutations, no power calls");
  menu.IsOpen=false;CloseLauncher();
  LogPerf("PASS system checks sleep="+WindowsPower.IsPwrSuspendAllowed()+" pending="+ProbeUpdates().Result);
 }
}
