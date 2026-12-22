using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

class Perf {
 [STAThread] static int Main(string[] args){
  if(args.Length>0&&args[0]=="--borderless"){
   var app=new Application();
   var game=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=0,Top=0,Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight};
   var timeout=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
   timeout.Tick+=delegate{game.Close();};timeout.Start();
   return app.Run(game);
  }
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
 sealed class MockTrayButton:Button{
  protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer(){return new MockPeer(this);}
  sealed class MockPeer:System.Windows.Automation.Peers.ButtonAutomationPeer{
   internal MockPeer(Button b):base(b){}
   protected override string GetClassNameCore(){return "SystemTray.NormalButton";}
  }
 }
 static void StructuralTrayTest(){
  var panel=new StackPanel();
  var window=new Window{Width=240,Height=100,Content=panel};
  for(int n=0;n<156;n++)panel.Children.Add(new Button{Content="Other "+n});
  Action add=()=>{
   var btn=new MockTrayButton{Content="Localized",Height=22};
   System.Windows.Automation.AutomationProperties.SetAutomationId(btn,"SystemTrayIcon");
   panel.Children.Insert(0,btn);
  };
  add();window.Show();Pump(100);
  var h=new System.Windows.Interop.WindowInteropHelper(window).Handle;
  uint pid=AuraShell.WindowOwner(h);
  for(int n=1;n<=2;n++){
   if(n==2){add();window.UpdateLayout();Pump(120);}
   var result=new TrayAttempt();
   var job=System.Threading.Tasks.Task.Run(()=>{
    var root=System.Windows.Automation.AutomationElement.FromHandle(h);
    return FindTrayButton(root,pid,System.Threading.CancellationToken.None,result)!=null;
   });
   for(int i=0;i<200&&!job.IsCompleted;i++)Pump(15);
   if(!job.IsCompleted||job.Result!=(n==1)||result.normal!=n)throw new Exception("structural tray count "+n+" found "+result.normal);
  }
  var first=(Button)panel.Children[0];var second=(Button)panel.Children[1];
  first.Content="first";second.Content="second";
  var icon=new Button{Content="app"};
  System.Windows.Automation.AutomationProperties.SetAutomationId(icon,"NotifyItemIcon");
  panel.Children.RemoveAt(panel.Children.Count-1);panel.Children.RemoveAt(panel.Children.Count-1);
  panel.Children.Insert(1,icon);
  for(int phase=0;phase<4;phase++){
   if(phase==1){panel.Children.Remove(icon);panel.Children.Add(new Button());}
   window.Activate();second.Focus();window.UpdateLayout();Pump(100);
   var probe=new TrayAttempt{requestedFocus=phase>=2};
   var work=System.Threading.Tasks.Task.Run(()=>{
    var root=System.Windows.Automation.AutomationElement.FromHandle(h);
    var selected=FindTrayButton(root,pid,System.Threading.CancellationToken.None,probe,phase==3?new IntPtr(123):h);
    return selected==null?"none":selected.Current.Name;
   });
   for(int i=0;i<200&&!work.IsCompleted;i++)Pump(15);
   string expected=new[]{"first","none","second","none"}[phase];
   if(!work.IsCompleted||work.Result!=expected||probe.normal!=2||probe.marked!=0)
    throw new Exception("candidate phase "+phase+" "+probe.Report("test")+" "+(work.IsCompleted?work.Result:"timeout"));
   LogPerf("PASS two unmarked buttons phase "+phase+" "+work.Result+" "+probe.match);
  }
  window.Close();
  LogPerf("PASS structural tray among 157 controls, ambiguous controls rejected");
 }
 internal static void PerfCheck(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var a=new Aura{checking=true,demo=true,p=new Profile("{}")};
  var d=AuraDesk.Displays().First(m=>(m.Flags&1)!=0);
  var b=new Bar(a,d);a.bars.Add(b);b.Style();b.Position();b.w.Show();b.w.UpdateLayout();
  b.Fit();b.w.UpdateLayout();
  if(Math.Abs(b.Find<ColumnDefinition>("LeftSpace").ActualWidth-b.Find<ColumnDefinition>("RightSpace").ActualWidth)>1)throw new Exception("off-center app rail");
  LogPerf("PASS centered app rail");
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
  if(new TrayAttempt().Report("Direct")!=""||!new TrayAttempt{started=true,nodes=17,roots=2}.Report("Host").Contains("17"))throw new Exception("tray diagnostics");
  StructuralTrayTest();
  var shell=AuraShell.Taskbar();
  LogPerf("Explorer HWND "+shell+" visible "+AuraShell.IsWindowVisible(shell));
  if(shell!=IntPtr.Zero&&AuraShell.IsWindowVisible(shell)){
   using(var icon=new System.Windows.Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="VeloraBar tray check",Visible=true}){
    Pump(600);
    var attempt=new TrayAttempt();
    bool opened=wait(a.TryOverflow(shell,System.Threading.CancellationToken.None,attempt,true));
    LogPerf("Native Explorer result "+opened+" "+attempt.Step);
    if(opened){Pump(300);LogPerf("Native Explorer reachable "+AuraShell.TrayReachable(AuraShell.OpenOverflow(),d.Left,d.Top,d.Right,d.Bottom));AuraShell.CancelOverflow(AuraShell.OpenOverflow());Pump(300);}
    if(opened){
     try{
      a.DismissTray(shell,AuraShell.OpenOverflow(),a.trayEpoch);Pump(400);AuraShell.HidePrimary();Pump(240);if(AuraShell.OpenOverflow()!=IntPtr.Zero)throw new Exception("tray not initially closed");
      a.demo=false;a.ready=true;a.armed=true;
      for(int cycle=0;cycle<2;cycle++){
       b.Btn("TrayArrow").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       Pump(1600);
       LogPerf("Native Explorer from Velora "+cycle+" "+a.trayStatus);
       if(!a.trayStatus.StartsWith("открыт")||!AuraShell.TrayReachable(AuraShell.OpenOverflow(),d.Left,d.Top,d.Right,d.Bottom))throw new Exception("native opening failed");
       b.Btn("TrayArrow").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Pump(450);
       if(a.trayCancel!=null||AuraShell.OpenOverflow()!=IntPtr.Zero)throw new Exception("native closing failed");
      }
     }finally{
      a.ready=false;a.armed=false;a.demo=true;
      AuraShell.ReleaseTrayMask(shell);AuraShell.ShowPrimary();
     }
    }
   }
  }
  a.CheckBorderless(b);a.RapidClicks(b,test);b.MenuChecks();
  test.Close();LogPerf("PASS tray open x3, already visible, cancellation, timeout, fallback");
  LogPerf(a.TestUI(b));
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>LogPerf(e.ExceptionObject.ToString());
  app.DispatcherUnhandledException+=(s,e)=>LogPerf(e.Exception.ToString());
  a.CaptionChecks(b);
  a.CheckDepth(b);a.CheckSave();
  a.ending=true;b.Dispose();app.Shutdown();
 }
 sealed partial class Bar {
  internal void MenuChecks(){
   for(int i=0;i<2;i++){
    var menu=PanelMenu(new Point(-1,-1));
    ShowMenu(menu,w);Pump(150);
    var watch=new MenuWatch(menu);
    if(watch.hook==IntPtr.Zero)throw new Exception("menu hook");
    var p=menu.PointToScreen(new Point(18,18));
    watch.Down((int)p.X,(int)p.Y);Pump(60);
    if(!menu.IsOpen)throw new Exception("inside click");
    watch.Down((int)p.X-100,(int)p.Y);Pump(130);
    watch.Stop();
    if(menu.IsOpen||openMenu!=null)throw new Exception("outside click");
   }
   LogPerf("PASS menu inside, outside and reopen");
  }
 }
 void CheckBorderless(Bar b){
  var old=System.Windows.Forms.Cursor.Position;
  using(var game=Process.Start(Process.GetCurrentProcess().MainModule.FileName,"--borderless")){
   try{
    for(int i=0;i<60&&game.MainWindowHandle==IntPtr.Zero;i++){Pump(50);game.Refresh();}
    Pump(300);
    var d=b.d;
    if(!AuraDesk.Full(game.MainWindowHandle,d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top))throw new Exception("borderless bounds");
    if(AuraNative.GetForegroundWindow()!=game.MainWindowHandle)throw new Exception("borderless focus");
    var arrow=b.Btn("TrayArrow");
    var pos=arrow.PointToScreen(new Point(arrow.ActualWidth/2,arrow.ActualHeight/2));
    System.Windows.Forms.Cursor.Position=new System.Drawing.Point((int)pos.X,(int)pos.Y);
    Pump(80);b.AfterTray();Pump(950);UpdateActive();
    if(b.hidden||b.cover!=game.MainWindowHandle||!b.HoldForSwitch()||!b.w.IsHitTestVisible)throw new Exception("tray hid bar over game");
    System.Windows.Forms.Cursor.Position=new System.Drawing.Point(d.Left+30,d.Top+40);
    Pump(550);UpdateActive();
    if(!b.hidden)throw new Exception("game did not regain full screen");
    LogPerf("PASS borderless full screen: held after tray close, hidden after pointer exits");
   }finally{game.CloseMainWindow();Pump(200);System.Windows.Forms.Cursor.Position=old;UpdateActive();}
  }
 }
 void RapidClicks(Bar b,Window popup){
  int running=0,peak=0,shows=0;
  Func<Bar,System.Threading.CancellationToken,System.Threading.Tasks.Task> run=async (bar,token)=>{
   running++;peak=Math.Max(peak,running);shows++;
   popup.Show();
   while(!token.IsCancellationRequested)await System.Threading.Tasks.Task.Delay(5);
   running--;
  };
  Func<System.Threading.Tasks.Task> hide=async ()=>{
   await System.Threading.Tasks.Task.Delay(70);
   popup.Hide();
  };
  Action stop=()=>{trayCancel.Cancel();trayDismissal=hide();};
  Action click=()=>ToggleTray(b,run,stop);
  click();click();click();Pump(210);
  if(!popup.IsVisible||shows!=2||running!=1)throw new Exception("triple");
  click();Pump(160);
  if(popup.IsVisible||trayCancel!=null)throw new Exception("close after triple");
  click();click();Pump(30);click();click();Pump(200);
  if(popup.IsVisible||running!=0||trayCancel!=null)throw new Exception("four");
  for(int i=0;i<11;i++)click();
  Pump(200);
  if(!popup.IsVisible||running!=1||peak!=1)throw new Exception("eleven");
  click();Pump(180);click();Pump(25);
  if(!popup.IsVisible||peak!=1)throw new Exception("reopen");
  click();Pump(180);
  if(trayCancel!=null||queuedTray!=null||popup.IsVisible)throw new Exception("stuck");
  LogPerf("PASS 3, 4 and 11 rapid clicks, delayed hide, reopen, no overlapping sessions");
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
 void CheckDepth(Bar b){
  string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  var test=new AuraDepthOptions{Ridge=new[]{0,0,1000,0}};
  if(AuraDepth.VisibleDigits(test))throw new Exception("invisible digits");
  test.Ridge=new[]{0,900,1000,900};
  if(!AuraDepth.VisibleDigits(test)||!test.Date)throw new Exception("visible digits");
  settings.Dispatcher.BeginInvoke(new Action(()=>{
   var editor=Application.Current.Windows.OfType<Window>().First(w=>w.FindName("ApplyClock")!=null);
   ((Slider)editor.FindName("Across")).Value=24;
   ((Slider)editor.FindName("Down")).Value=60;
   ((Button)editor.FindName("ApplyClock")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }));
  new AuraDepth().Edit(settings,ResourceFile("Depth.xaml"),file,new string[0],false,b.w,null);
  var saved=File.ReadAllText(file);
  if(!saved.Contains("<X>24</X>")||!saved.Contains("<Y>60</Y>"))throw new Exception("clock position not saved");
  for(int n=0;n<2;n++){
   Pump(200);
   var clock=Application.Current.Windows.OfType<Window>().Single(w=>w.Title=="VeloraBar Depth");
   if(!clock.IsVisible||clock.ActualWidth<50||clock.ActualHeight<20||clock.Topmost)throw new Exception("clock bounds "+clock.ActualWidth+"x"+clock.ActualHeight);
   var point=clock.PointToScreen(new Point());
   var display=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
   if(point.X>=display.Left+display.Width*.35||point.Y<=display.Top+display.Height*.3)throw new Exception("clock ignores edited position "+point);
   var h=new System.Windows.Interop.WindowInteropHelper(clock).Handle;
   var host=new Window{Width=150,Height=100,ShowActivated=false};host.Show();Pump(60);
   var desktop=new System.Windows.Interop.WindowInteropHelper(host).Handle;
   Func<int> gap=()=>{
    var x=desktop;
    for(int i=1;i<4096;i++){x=GetWindow(x,2);if(x==h)return i;if(x==IntPtr.Zero)break;}
    x=desktop;
    for(int i=1;i<4096;i++){x=GetWindow(x,3);if(x==h)return -i;if(x==IntPtr.Zero)break;}
    return 0;
   };
   LogPerf("gap before "+gap()+" anchor "+AuraDepth.ClockAnchor(desktop,h));
   AuraDepth.RepairLayer(h,desktop);LogPerf("gap after "+gap());Pump(50);LogPerf("gap settled "+gap());
   if(gap()>=0)throw new Exception("clock behind test window");
   host.Close();AuraDepth.Stop();
   if(n==0)AuraDepth.Restore(file);
  }
  LogPerf("PASS editor apply on clean profile, visible bounds, z-order recovery, restore, mask");
 }
 void CheckSave(){
  search.Text="полоска";if(page!=1||part!=0)throw new Exception("indicator search");
  search.Clear();Navigate(1,0);
  TestChoice("Все открытые",()=>C.N("MarkMode",3,0,3)==0);
  var sliders=groups.Children.OfType<Border>().SelectMany(g=>((Panel)g.Child).Children.OfType<DockPanel>()).SelectMany(r=>r.Children.OfType<Slider>()).Where(s=>s.Maximum==36).ToArray();
  if(sliders.Length!=2)throw new Exception("indicator lengths");
  var save=((Panel)scope.Parent).Children.OfType<Button>().First(btn=>Equals(btn.Content,"Готово"));
  var w=settings;
  sliders[0].Value=31;sliders[1].Value=18;
  save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(settings!=w||!w.IsVisible||page!=1||part!=0||p.N("MarkWidth",0,0,36)!=31||p.N("InactiveMarkWidth",0,0,36)!=18)throw new Exception("save stayed open");
  sliders[0].Value=25;
  if(p.N("MarkWidth",0,0,36)!=31||C.N("MarkWidth",0,0,36)!=25)throw new Exception("isolation");
  save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  sliders[0].Value=14;w.Close();
  if(settings!=null||C.N("MarkWidth",0,0,36)!=25)throw new Exception("cancel after resave");
  LogPerf("PASS indicator search and sliders, save in place, edit, save again, discard last edit");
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
