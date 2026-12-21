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
  a.LoginCheck();
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 int polls;
 IntPtr TestShell(){return ++polls<=80?IntPtr.Zero:new IntPtr(polls<83?polls:83);}
 void LoginCheck(){
  if(RunPath!=@"Software\VeloraBarTest\MockLogin"||Installed)throw new Exception("Test environment");
  using(var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunPath)){
   string older=@"C:\Test folder\VeloraBar.exe";
   TransferLogin(k,older,Exe);
   if(Startup||k.ValueCount!=0)throw new Exception("Opt out");
   Startup=true;
   if(!Startup||k.ValueCount!=1)throw new Exception("Enable");
   Startup=false;
   if(Startup||k.ValueCount!=0)throw new Exception("Disable");
   k.SetValue("VeloraBar144",LoginCommand(older));
   k.SetValue("VeloraBarInstalled","unrelated");
   TransferLogin(k,older,Exe);
   if(!Startup||!Matches(k,"VeloraBar144",Exe)||k.ValueCount!=2)throw new Exception("Move");
   TransferLogin(k,Exe,Exe);
   if(!Startup||k.ValueCount!=2)throw new Exception("Same path");
   Startup=false;
   if(Startup||(string)k.GetValue("VeloraBarInstalled")!="unrelated")throw new Exception("Unrelated");
   LogPerf("PASS portable opt in/out, path with spaces, update migration and same-path extraction");
  }
  loginLaunch=true;
  var task=WaitForDesktop();for(int i=0;i<100&&!task.IsCompleted;i++)Pump(30);
  if(!task.IsCompleted||task.IsFaulted||polls!=84)throw new Exception("Delayed desktop "+polls);
  LogPerf("PASS desktop after 80 unavailable and 3 unstable polls");
 }
}
