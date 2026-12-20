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
  var other=d;other.Flags=0;other.Name="Simulated";
  a.C.options["ExtMedia"]=true;a.C.options["ExtSound"]=true;a.C.options["AudioMeter"]=true;
  var second=new Bar(a,other);a.bars.Add(second);second.Style();second.Position();second.w.Show();
  a.playing=true;a.length=240;
  Action layout=()=>{foreach(var bar in a.bars){bar.Style();bar.Music();}a.Progress();second.w.UpdateLayout();};
  a.SetBadges();b.Time();second.Time();layout();layout();
  double width=second.E("PlayerCapsule").ActualWidth;
  var sound=second.E("Sound").PointToScreen(new Point());
  Action check=()=>{
   second.w.UpdateLayout();
   var delta=second.E("PlayerCapsule").ActualWidth-width;
   var drift=(second.E("Sound").PointToScreen(new Point())-sound).Length;
   bool visible=second.E("LevelBars").IsVisible&&second.E("TrackLine").IsVisible&&second.E("Sound").IsVisible;
   LogPerf("meter+progress+sound="+visible+" width change="+delta+" sound drift="+drift);
   if(UpdatePackage.CurrentVersion=="0.2.8"&&(!visible||width<=0||Math.Abs(delta)>.1||drift>.1))throw new Exception("Player layout");
  };
  check();b.hidden=true;a.game=true;layout();check();
  second.hidden=true;layout();second.hidden=false;second.w.UpdateLayout();check();
  b.hidden=false;
  foreach(bool enabled in new[]{true,false,true}){
   a.p.data["motion"]=enabled;
   a.game=true;a.ToggleLauncher(b);check();
   var menu=a.launcher;
   var shell=(FrameworkElement)menu.Content;
   var search=Inspect<TextBox>(menu).First(t=>t.IsVisible);
   var initial=search.PointToScreen(new Point());
   double drift=0;
   bool gradient=false;int largest=0;
   if(!enabled&&shell.OpacityMask!=null)throw new Exception("Unexpected mask");
   for(int i=0;i<32;i++){
    Pump(15);
    var mask=shell.OpacityMask as LinearGradientBrush;
    if(mask!=null){
     if(mask.StartPoint.Y<=mask.EndPoint.Y)throw new Exception("Direction");
     int delta=mask.GradientStops[0].Color.A-mask.GradientStops[5].Color.A;
     if(delta<0)throw new Exception("Reversed fade");
     largest=Math.Max(largest,delta);
     if(delta>20)gradient=true;
    }
    drift=Math.Max(drift,(search.PointToScreen(new Point())-initial).Length);
   }
   LogPerf("alpha gap="+largest+" mask removed="+(shell.OpacityMask==null));
   if(shell.OpacityMask!=null||enabled&&UpdatePackage.CurrentVersion=="0.2.8"&&!gradient)throw new Exception("Fade failed");
   LogPerf("motion="+enabled+" max displacement="+drift+" opacity="+shell.Opacity);
   if(shell.Opacity!=1||drift>.1)throw new Exception("Position or opacity failed");
   a.CloseLauncher();
  }
  a.bars.Remove(second);second.Dispose();a.game=false;a.playing=false;a.length=0;b.Music();a.Progress();
  LogPerf(a.TestUI(b));
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
}
