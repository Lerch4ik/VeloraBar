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
  var other=d;other.Flags=0;other.Name="Simulated";var second=new Bar(a,other);a.bars.Add(second);second.Style();
  var start=b.Btn("Start");
  Pump(400);
  using(var process=Process.GetCurrentProcess()){
   var cpu=process.TotalProcessorTime;
   Pump(3000);
   LogPerf("idle CPU ms in 3s "+(process.TotalProcessorTime-cpu).TotalMilliseconds);
  }
  Measure("two backgrounds",500,()=>{b.PaintBackground();second.PaintBackground();});
  Measure("weather icons",300,()=>WeatherArt.Draw(WeatherData.Sky.Partly,false));
  Measure("hover cycles",300,()=>{foreach(bool on in new[]{true,false})AuraIconMotion.Animate(start,on,false,0,155,4,15,false,false);});
  Measure("two music layouts",150,()=>{b.Music();second.Music();});
  Measure("clock with two panels",500,a.Clock);
  Measure("two styles",200,()=>{b.Style();second.Style();});
  foreach(string id in Profile.Normal.Split(',','|').Concat(new[]{"Start"})){
   if(id=="PlayerCapsule")continue;
   var tile=b.Find<FrameworkElement>(id);
   if(tile is Button)((Button)tile).ApplyTemplate();
   for(int i=0;i<6;i++)foreach(bool on in new[]{true,false})AuraIconMotion.Animate(tile,on,false,i,155,4,15,false,false);
  }
  var presenter=(FrameworkElement)start.Template.FindName("MotionContent",start);
  for(int mode=0;mode<5;mode++){
   AuraIconMotion.Animate(start,true,false,mode,60,4,15,false,false);
   var group=presenter.RenderTransform as TransformGroup;
   if(group==null||!group.Children.Any(t=>t.HasAnimatedProperties))throw new Exception("No animation: "+mode);
   AuraIconMotion.Animate(start,false,false,mode,60,4,15,false,false);
  }
  AuraIconMotion.Animate(start,true,false,5,60,4,15,false,false);
  if(!presenter.RenderTransform.Value.IsIdentity)throw new Exception("Disabled motion");
  AuraIconMotion.Animate(start,true,false,1,65,4,15,false,false);
  Pump(120);
  if(presenter.RenderTransform.Value.M11!=presenter.RenderTransform.Value.M22)throw new Exception("Zoom mismatch");
  AuraIconMotion.Animate(start,true,false,2,65,4,15,false,false);
  Pump(200);
  LogPerf("pulse after zoom: "+presenter.RenderTransform.Value.M11);
  if(UpdatePackage.CurrentVersion!="0.2.4"&&!presenter.RenderTransform.Value.IsIdentity)throw new Exception("Stuck pulse");
  LogPerf("widget motion passed");
  a.bars.Remove(second);second.Dispose();
  LogPerf(a.TestUI(b));
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
}
