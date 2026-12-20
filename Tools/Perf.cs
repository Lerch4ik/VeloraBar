using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

class Perf {
 [STAThread] static int Main(string[] args){
  if(args.Length>0)return new Application().Run(new Window{Title="Fullscreen test",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=0,Top=0,Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight});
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
  a.settings.Activate();a.Navigate(0,1);a.C.options["FullHide"]=true;a.C.options["GameMode"]=false;
  var draft=a.draft;
  Pump(200);
  using(var gameWindow=Process.Start(Process.GetCurrentProcess().MainModule.FileName,"-game")){
   try{
    gameWindow.WaitForInputIdle(6000);
    for(int i=0;i<30&&gameWindow.MainWindowHandle==IntPtr.Zero;i++){Pump(50);gameWindow.Refresh();}
    var h=gameWindow.MainWindowHandle;AuraNative.SetForegroundWindow(h);Pump(300);
    LogPerf("foreground="+(AuraNative.GetForegroundWindow()==h)+" full="+AuraDesk.Full(h,d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top)+" minimized="+a.settings.WindowState+" hidden="+b.hidden+" editing="+a.editing);
    if(a.settings.WindowState!=WindowState.Minimized||!b.hidden||a.editing)throw new Exception("Fullscreen focus");
    a.OpenSettings(b);Pump(200);
    if(!a.SettingsVisible||a.draft!=draft||a.part!=1||!a.editing||b.hidden)throw new Exception("Restore draft "+a.part+" "+b.hidden);
    a.settings.WindowState=WindowState.Minimized;Pump(120);
    if(a.SettingsVisible||a.editing)throw new Exception("Manual minimize");
    LogPerf("PASS fullscreen, taskbar, restore draft and tab, manual minimize");
   }finally{gameWindow.CloseMainWindow();}
  }
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
}
