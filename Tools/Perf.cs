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
  a.PreviewChecks(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 static string dispatch;
 static void TestDispatch(string id){dispatch=id;}
 void PreviewChecks(Bar b){
  var tile=b.Btn("Start");var item=new Item{id="check",name="Test",path=""};
  var wins=Enumerable.Range(0,20).Select(i=>new Window{Title="Test window "+i,Width=480,Height=300,ShowActivated=false}).ToList();
  foreach(var w in wins){w.Show();titles[new System.Windows.Interop.WindowInteropHelper(w).Handle.ToInt64()]=w.Title;}
  var handles=wins.Select(w=>new System.Windows.Interop.WindowInteropHelper(w).Handle).ToList();
  foreach(int count in new[]{3,20,1}){
   var group=handles.Take(count).ToList();
   Preview(tile,item,group);card.UpdateLayout();peek.Reposition();
   var captions=Inspect<TextBlock>(card).Where(t=>t.Text.StartsWith("Test window ")).ToList();
   if(captions.Count!=count||Inspect<Button>(card).Count(t=>Equals(t.ToolTip,"Закрыть окно приложения"))!=count||card.ShowActivated)throw new Exception("Missing previews "+count);
   if(count==3&&captions.Select(t=>t.PointToScreen(new Point()).Y).Distinct().Count()!=1)throw new Exception("Not one row");
   if(count==20){
    var scroll=Inspect<ScrollViewer>(card).First();scroll.ScrollToEnd();card.UpdateLayout();peek.Reposition();
    if(card.ActualHeight>=SystemParameters.PrimaryScreenHeight)throw new Exception("Overflow");
   }
   LogPerf("PASS group "+count+" "+card.ActualWidth+" x "+card.ActualHeight);
   if(count==1){
    wins[0].WindowState=WindowState.Minimized;
    var before=AuraNative.GetForegroundWindow();
    peek.ShowLook();
    var look=(Window)typeof(WindowPreview).GetField("look",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(peek);
    if(wins[0].WindowState!=WindowState.Minimized||AuraNative.GetForegroundWindow()!=before)throw new Exception("Changed focus");
    LogPerf("PASS focus unchanged, preview visible="+(look!=null&&look.IsVisible));
    peek.StopLook();if(look!=null&&look.IsVisible)throw new Exception("Overlay leak");
   }
   CloseCard();
  }
  foreach(var w in wins)w.Close();
  foreach(var pair in new[]{"Bluetooth|ms-settings:bluetooth","Экран|ms-settings:display","Диспетчер задач|taskmgr.exe","Показать рабочий стол|ToggleDesktop"}){
   dispatch=null;
   var spec=pair.Split('|');
   Hub(tile);Pump(150);
   Inspect<Button>(card).Single(t=>Equals(t.ToolTip,spec[0])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Pump(150);if(card!=null||dispatch!=spec[1])throw new Exception("Dispatch "+pair);
   LogPerf("PASS dispatch "+pair);
  }
  foreach(var name in new[]{"Звук","Сеть","Редактор панели"}){
   Hub(tile);Pump(150);var old=card;
   var button=Inspect<Button>(card).Single(t=>Equals(t.ToolTip,name));
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(180);
   if(old.IsVisible||(name=="Редактор панели"?page!=0:card==null||!card.IsVisible||card.Title!=(name=="Звук"?"Звук":"Подключение")))throw new Exception("Hub "+name);
   LogPerf("PASS hub "+name);
   CloseCard();
  }
 }
}
