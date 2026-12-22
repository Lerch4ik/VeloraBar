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
  var rail=b.Find<ScrollViewer>("AppScroll");
  if(rail.FocusVisualStyle!=null||rail.Focusable||rail.IsTabStop||rail.Focus())throw new Exception("rail focus");
  if(b.Btn("Start").FocusVisualStyle==null)throw new Exception("lost button focus style");
  LogPerf("PASS tray DPI and bounds, no rail focus, button style preserved");
  var clip=new Canvas{ClipToBounds=true};
  var test=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=228,Height=62,Content=clip};
  for(int n=0;n<5;n++){var icon=new Button{Width=50,Height=50};Canvas.SetLeft(icon,6+50*n);Canvas.SetTop(icon,6);clip.Children.Add(icon);}
  test.Show();test.UpdateLayout();
  var h=new System.Windows.Interop.WindowInteropHelper(test).Handle;
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
  Func<System.Threading.Tasks.Task<bool>,bool> wait=job=>{
   for(int i=0;i<80&&!job.IsCompleted;i++)Pump(15);
   if(!job.IsCompleted)throw new Exception("tray timeout");
   return job.Result;
  };
  Func<bool> visible=()=>AuraShell.IsWindowVisible(h);
  int attempts=0;
  Func<bool> show=()=>{attempts++;test.Dispatcher.BeginInvoke(new Action(test.Show));return true;};
  if(!wait(ShowExistingTray(()=>true,visible,show))||attempts!=0)throw new Exception("already visible toggled");
  for(int n=0;n<3;n++){
   test.Hide();
   if(!wait(ShowExistingTray(()=>true,visible,show))||!visible()||attempts!=n+1)throw new Exception("open cycle");
  }
  test.Hide();
  if(wait(ShowExistingTray(()=>false,visible,show))||attempts!=3)throw new Exception("cancelled");
  if(wait(ShowExistingTray(()=>true,visible,()=>true)))throw new Exception("missing popup");
  if(wait(ShowExistingTray(()=>true,visible,()=>false)))throw new Exception("no fallback");
  test.Close();LogPerf("PASS tray open x3, already visible, cancellation, timeout, fallback");
  LogPerf(a.TestUI(b));
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>LogPerf(e.ExceptionObject.ToString());
  app.DispatcherUnhandledException+=(s,e)=>LogPerf(e.Exception.ToString());
  a.CaptionChecks(b);
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
 void CaptionChecks(Bar b){
  track="Test";artist="Artist";length=200;position=2.1;startTime=0;rate=1;playing=false;
  lyricCache[LyricKey(track,artist,length)]=Lyrics.Parse("[00:01.00]First\n[00:02.00]Second\n[00:04.00]Third");
  Player(b.Btn("Start"));card.Show();card.UpdateLayout();
  var cc=Inspect<Button>(card).Single(x=>(x.Content as string)=="CC");
  var initial=card;int count=Application.Current.Windows.Count;double compact=card.ActualHeight;
  Action toggle=()=>{cc.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();};
  toggle();
  Func<string> line=()=>Inspect<TextBlock>(card).First(t=>t.FontSize==17&&t.TextAlignment==TextAlignment.Center&&t.IsVisible).Text;
  if(line()!="Second"||initial!=card||Application.Current.Windows.Count!=count||card.ActualHeight<=compact||!Inspect<TextBlock>(card).Any(t=>t.Text=="Third"&&t.IsVisible))throw new Exception("inline CC");
  double full=card.ActualHeight;
  var active=Inspect<TextBlock>(card).First(t=>t.Text=="Second"&&t.FontSize==17);
  var following=Inspect<TextBlock>(card).First(t=>t.Text=="Third"&&t.FontSize==13);
  double gap=following.TranslatePoint(new Point(),card).Y-active.TranslatePoint(new Point(0,active.ActualHeight),card).Y;
  if(gap<1||gap>5)throw new Exception("caption gap "+gap);
  var group=(StackPanel)Inspect<Button>(card).Single(x=>(x.ToolTip as string)=="Сбросить сдвиг").Parent;
  if(group.Children.OfType<Button>().Any(x=>x.ActualHeight!=28||x.ActualHeight>group.ActualHeight))throw new Exception("footer");
  LogPerf("PASS gap "+gap+" footer "+group.ActualHeight);
  Inspect<Button>(card).Single(x=>(x.ToolTip as string)=="Показать на 0,25 с позже").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(line()!="First")throw new Exception("offset");
  toggle();if(syncCaptions!=null||Math.Abs(compact-card.ActualHeight)>1)throw new Exception("collapse");
  toggle();if(line()!="First")throw new Exception("restore");
  Inspect<Button>(card).Single(x=>(x.ToolTip as string)=="Сбросить сдвиг").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  position=5;syncCaptions();if(line()!="Third")throw new Exception("forward");
  position=1.9;syncCaptions();Pump(240);if(line()!="First")throw new Exception("pause");
  stamp=DateTime.UtcNow;playing=true;syncCaptions();Pump(155);
  var pair=(StackPanel)active.Parent;
  if(Effects&&SystemParameters.ClientAreaAnimation&&!pair.HasAnimatedProperties)throw new Exception("motion");
  Pump(210);card.UpdateLayout();
  if(Math.Abs(card.ActualHeight-full)>1||pair.Opacity!=1||((TranslateTransform)pair.RenderTransform).Y!=0)throw new Exception("unstable");
  if(line()!="Second")throw new Exception("resume");
  track="New";syncCaptions();if(line()=="Second")throw new Exception("stale");
  CloseCard();if(syncCaptions!=null)throw new Exception("cleanup");
  LogPerf("PASS inline CC, no new window, collapse, restore, offset, reset, seek, pause, playback, new song, cleanup");
 }
}
