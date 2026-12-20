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
  a.TintTests(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 void TintTests(Bar b){
  screen="main";block="Center";draft=p.Copy();
  C.studio["Merge"]=false;C.options["Skin"]=1;
  Navigate(0,0);settings.UpdateLayout();
  Func<string,Slider> slider=name=>Inspect<Slider>(settings).Single(s=>s.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(s)==name);
  slider("Прозрачность панели").Value=72;
  foreach(string id in new[]{"Shell","Quick","Center","Tray"})
   if(Math.Abs(C.Density("main",id,"",false)-.28)>.001)throw new Exception("Master "+id);
  Navigate(0,1);settings.UpdateLayout();
  slider("Прозрачность фона").Value=40;
  if(C.Density("main","Center","",false)!=.6||C.Density("main","Quick","",false)!=.28)throw new Exception("Block");
  search.Text="wallpaper";if(page!=0||part!=1)throw new Exception("Search wallpaper");
  search.Clear();search.Text="прозрачность";if(page!=0||part!=0)throw new Exception("Search transparency");
  LogPerf("PASS sliders, independent blocks, search");
  using(var image=new System.Drawing.Bitmap(600,150)){
   using(var g=System.Drawing.Graphics.FromImage(image)){g.Clear(System.Drawing.Color.Red);g.FillRectangle(System.Drawing.Brushes.Blue,300,0,300,150);}
   if(WallpaperSampler.Sample(image,new System.Drawing.Rectangle(0,0,300,150),"a").color.R!=255||
      WallpaperSampler.Sample(image,new System.Drawing.Rectangle(300,0,300,150),"b").color.B!=255)throw new Exception("Span");
  }
  using(var fixture=Process.Start(Path.GetFullPath("wallpaper64.exe"))){
   try{
    fixture.WaitForInputIdle(5000);Pump(300);
    var cover=new Window{Topmost=true,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Background=Brushes.Red,Left=0,Top=0,Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight};
    cover.Show();Pump(200);
    var tone=WallpaperSampler.Read(new[]{b.d})[b.d.Name];cover.Close();
    if(tone==null||tone.source!="Wallpaper Engine"||tone.color.B<190||tone.color.R>50)throw new Exception("Covered wallpaper "+(tone==null?"null":tone.source+tone.color));
    b.tone=tone;C.studio["Adaptive"]=true;
    foreach(int skin in Enumerable.Range(0,6)){
     C.options["Skin"]=skin;b.Style();
     var panel=b.Find<Border>(b.Separate?"CenterPlate":"Shell");
     var color=b.Separate?((LinearGradientBrush)panel.Background).GradientStops[0].Color:((SolidColorBrush)panel.Background).Color;
     if(color.B-color.R<35)throw new Exception("Tint "+skin);
    }
    LogPerf("PASS covered wallpaper "+tone.color+" six styles, two crops");
   }finally{fixture.CloseMainWindow();}
  }
 }
}
