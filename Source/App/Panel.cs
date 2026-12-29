using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal sealed partial class Aura {
 delegate void WinEvent(IntPtr hook,uint ev,IntPtr h,int obj,int child,uint tid,uint time);
 [DllImport("user32.dll")]static extern IntPtr SetWinEventHook(uint a,uint b,IntPtr mod,WinEvent callback,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")]static extern bool UnhookWinEvent(IntPtr hook);
 readonly List<IntPtr> hooks=new List<IntPtr>();
 WinEvent listener;
 static Window Load(string name){return (Window)XamlReader.Parse(File.ReadAllText(ResourceFile(name+".xaml")));}
 static Visibility V(bool on){return on?Visibility.Visible:Visibility.Collapsed;}
 [ThreadStatic] static Dictionary<KeyValuePair<string,double>,SolidColorBrush> paints;
 static Brush Paint(string hex,double opacity=1){
  if(paints==null)paints=new Dictionary<KeyValuePair<string,double>,SolidColorBrush>();
  var key=new KeyValuePair<string,double>(hex,opacity);
  SolidColorBrush cached;
  if(paints.TryGetValue(key,out cached))return cached;
  if(paints.Count>=256)paints.Clear();
  var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)){Opacity=Math.Max(0,Math.Min(1,opacity))};brush.Freeze();paints[key]=brush;return brush;
 }
 static string ColorKey(string s,string fallback){return System.Text.RegularExpressions.Regex.IsMatch(s,@"^#[\da-fA-F]{6}$")?s:fallback;}
 string Accent{get{return ColorKey(Profile.Get(C.options,"AccentHex"),Profile.Get(C.data,"theme")=="Ocean"?"#70E3DF":Profile.Get(C.data,"theme")=="Rose"?"#FFACC9":"#BCACFF");}}
 string Surface{get{return ColorKey(Profile.Get(C.options,"BaseHex"),Profile.ThemeSurface(Profile.Get(C.data,"theme")));}}
 bool idleSavings;
 bool UiMotion{get{return Profile.Flag(C.data,"motion",true)&&!C.On("Economy",false);}}
 bool Effects{get{return UiMotion&&!game&&!idleSavings;}}
 // WinEvent runs on the dispatcher. Only target Explorer taskbar windows.
 // The tray popup, Start menu and flyouts are separate top-level windows.
 readonly HashSet<IntPtr> nativeBars=new HashSet<IntPtr>();
 bool windowsPanel;
 bool Replacing{get{return armed&&ready&&!demo&&!ending&&!windowsPanel;}}
 void ApplyPanelMode(){
  if(!armed||demo||ending||windowsPanel==p.WindowsPanel)return;
  // Release Aura's reservation before Explorer recalculates its own work area.
  if(trayCancel!=null)trayCancel.Cancel();CloseCard();nativeBars.Clear();
  windowsPanel=p.WindowsPanel;
  foreach(var b in bars)b.ReleaseArea();
  discordChecked=-30000;
  DiscordOverflow(windowsPanel);
  if(windowsPanel)AuraShell.Restore(saved,true);
  else{PrepareTray();AuraShell.SetState(saved|1);ShellChanged();}
  Defer("Перестроение панели",300,()=>{if(windowsPanel)AuraShell.ShowPrimary();Displays();},true);
 }
 void HideNative(){
  if(!Replacing)return;
  nativeBars.Clear();
  var main=AuraShell.Taskbar();
  if(main!=maskedBar||!AuraShell.TrayMasked(main))main=AuraShell.HidePrimary();
  if(main==IntPtr.Zero)return;
  nativeBars.Add(main);
  if(C.On("ExtHideNative")&&C.On("ExtraScreens"))
   foreach(var b in bars)if(!b.primary&&!b.closed)AuraShell.Secondary(b.h,true,nativeBars);
 }
 void WatchPanels(){
  if(!ready||ending)return;
  HideNative();
  bool refresh=false,language=false,resize=false;
  var foreground=AuraNative.GetForegroundWindow();
  bool external=foreground!=IntPtr.Zero&&AuraNative.ProcessId(foreground)!=Pid;
  foreach(var b in bars){
   if(b.closed)continue;
   if(!b.hidden&&b.w.WindowState==WindowState.Minimized)b.w.WindowState=WindowState.Normal;
   if(!b.hidden&&!AuraNative.IsWindowVisible(b.h))AuraNative.ShowWindowAsync(b.h,8);
   if(!positioning)b.CheckEdge();
   if(!positioning&&!b.hidden&&b.skin==5)b.RefreshWindowStyle();
   if(b.hidden&&(b.cover==IntPtr.Zero||!b.CoverStillValid()||
      b.primary&&foreground!=IntPtr.Zero&&b.cover!=foreground))refresh=true;
   // Focus and capture notifications can be missed while a game takes back the mouse.
   if(external&&!b.hidden&&b.NeedsFullscreenRefresh(foreground))refresh=true;
   if(b.pendingArea&&!b.GameCoversMonitor())resize=true;
   language|=!b.hidden&&!windowsPanel&&C.Widget(b.primary,"Language");
  }
  if(resize&&!positioning)Displays();
  else if(refresh)UpdateActive();
  else if(language&&!languageBusy)RefreshLanguage();
  Defer("Панель Windows",750,WatchPanels);
 }
 void ShellChanged(){
  if(!Replacing)return;
  HideNative();
  Defer("Проверка панели",65,HideNative);
  Defer("После анимации Windows",360,HideNative,true);
 }
 void ReconnectShell(){
  if(!ready||!armed||ending)return;
  if(AuraShell.Taskbar()==IntPtr.Zero){Defer("Перезапуск Проводника",300,ReconnectShell);return;}
  if(Replacing&&(AuraShell.State()&1)==0)AuraShell.SetState(saved|1);
  if(windowsPanel)AuraShell.ShowPrimary();
  ShellChanged();Displays();Tasks(true);
 }
 bool HandleTaskbarEvent(uint ev,IntPtr h){
  if(!Replacing||h==IntPtr.Zero)return false;
  if(ev==0x800B&&!nativeBars.Contains(h))return false;
  if(ev!=0x8002&&ev!=0x800B&&ev!=3)return false;
  if(!AuraShell.IsTaskbarClass(AuraNative.WindowClass(h)))return false;
  if(AuraShell.IsWindowVisible(h))ShellChanged();
  return true;
 }
 void RefreshWindowStyles(){
  foreach(var bar in bars)if(!bar.hidden)bar.RefreshWindowStyle();
 }
 void InitHooks(){
  ConfigureWin();
  listener=delegate(IntPtr _,uint ev,IntPtr h,int obj,int child,uint thread,uint tick){
   if(ending||obj!=0||child!=0)return;
   if(ev==0x800B&&h!=active&&!nativeBars.Contains(h)&&!bars.Any(b=>b.cover==h)){
    if(bars.Any(b=>b.skin==5))Defer("Размер окна на мониторе",100,RefreshWindowStyles);
    return;
   }
   if(ev>=0x8000&&ev!=0x8001&&AuraNative.GetAncestor(h,2)!=h)return;
   if(HandleTaskbarEvent(ev,h))return;
   if(peek!=null&&(ev==3||((ev==0x8001||ev==0x8003)&&peek.MenuOwner==h))){
    var current=peek;
    Defer("Смена слоя миниатюры",40,()=>{if(current==peek)current.CheckLayer();},true);
    Defer("Проверка после Пуска",340,()=>{if(current==peek)current.CheckLayer();},true);
   }
   if(ev==3&&card!=null&&!preview&&card.IsVisible&&!card.IsMouseOver){
    var current=card;
    Post(()=>{if(card==current&&!current.IsActive&&!current.IsMouseOver)CloseCard();});
   }
   if(ev==0x800C){if(h==active)Defer("Заголовки",250,()=>Tasks(false));return;}
   if(ev==11||ev==32)Defer("Перенос",70,()=>Tasks(true));
   else if(ev!=0x800B)Defer("Окна",65,()=>Tasks(false));
   Defer("Фокус",ev==3?1:24,UpdateActive);
   if((ev==3||ev==11||ev==22||ev==23||ev==0x800B)&&bars.Any(b=>b.skin==5))
    Defer("После анимации окна",220,RefreshWindowStyles,true);
  };
  foreach(uint ev in new uint[]{3,11,22,23,32,0x8001,0x8002,0x8003,0x800B,0x800C}){
   var h=SetWinEventHook(ev,ev,IntPtr.Zero,listener,0,0,2);if(h!=IntPtr.Zero)hooks.Add(h);
  }
  SystemEvents.UserPreferenceChanged+=Preferences;
  SystemEvents.DisplaySettingsChanged+=DisplayChanged;
  SystemEvents.PowerModeChanged+=PowerChanged;
 }
 void Preferences(object sender,UserPreferenceChangedEventArgs e){
  Post(()=>Defer("Системная тема",350,()=>{
   bool change=SystemTransparency();
   bool redraw=change!=transparencyEnabled||bars.Any(b=>C.Look(b.key).Material!=0);
   transparencyEnabled=change;
   if(redraw)foreach(var b in bars){b.ResetMaterial();b.Style();}
  },true));
  if(e.Category==UserPreferenceCategory.Desktop)Post(()=>Defer("Обои",350,()=>{UpdateWall();foreach(var b in bars)b.Style();},true));
 }
 void DisplayChanged(object s,EventArgs e){Post(()=>Defer("Мониторы",200,Displays,true));}
 void PowerChanged(object s,PowerModeChangedEventArgs e){Post(()=>{Defer("Заряд",700,ScanDevices,true);if(e.Mode==PowerModes.Resume){WatchBatteries();AgendaTick();Displays();SyncPrivacy(true);Weather();StartMedia();}});}
 void Unhook(){
  ConfigureWin();
  SystemEvents.UserPreferenceChanged-=Preferences;
  SystemEvents.DisplaySettingsChanged-=DisplayChanged;SystemEvents.PowerModeChanged-=PowerChanged;
  foreach(var hook in hooks)UnhookWinEvent(hook);AuraDesk.EnableEdges(false);AuraNative.IconsReady=null;
 }
 void Displays(){
  if(!ready||positioning)return;
  var now=AuraDesk.Displays().Where(x=>(x.Flags&1)!=0||C.On("ExtraScreens")).ToList();
  if(!now.Any(x=>(x.Flags&1)!=0)){Defer("Мониторы",700,Displays);return;}
  bool changed=now.Count!=bars.Count||now.Any(d=>!bars.Any(b=>b.d.Equals(d)));
  positioning=true;
  try{
   foreach(var old in bars.Where(b=>!now.Any(x=>x.Name==b.d.Name&&x.Flags==b.d.Flags)).ToArray()){old.Dispose();bars.Remove(old);}
   AuraDesk.ClearEdges();
   foreach(var d in now){
    var bar=bars.Find(b=>b.d.Name==d.Name);
    if(bar==null)bars.Add(bar=new Bar(this,d));
    bar.d=d;bar.Position();bar.Style();bar.Time();bar.Apps();bar.Music();
   }
   AuraDesk.EnableEdges(armed&&C.On("WindowSnap"));
   AuraDepth.SetDisplays(C.On("MirrorClock",false),plain);AuraDepth.Refresh();
  }finally{positioning=false;}
  SyncPrivacy();
  if(changed&&C.Rule("Adaptive"))UpdateWall();
  HideNative();SetBadges();UpdateActive();Progress();
  if(settings!=null&&page==0&&displayList!=null&&
    !displayList.Children.OfType<Button>().Select(btn=>btn.Tag as string).SequenceEqual(bars.Select(b=>b.key)))RefreshPage();
 }
 void Safety(){
  Tasks(false);UpdateActive();AuraDepth.RepairDesktop();
  Defer("Сверка",hooks.Count<6?2000:game?30000:15000,Safety);
 }
 void Clock(){
  var now=DateTime.Now;
  string clock=now.ToString(C.On("ClockSeconds",false)?"HH:mm:ss":"HH:mm");
  string date=now.ToString("dd.MM.yyyy"),language=null;
  bool? iconsHidden=null;
  foreach(var b in bars){
   if(b.closed)continue;
   if(b.E("CalendarButton").Visibility==Visibility.Visible)b.ShowTime(clock,date);
   if(b.E("Language").Visibility==Visibility.Visible){
    if(language==null)language=AuraNative.InputLanguage(InputWindow());
    b.Lang(language);
   }
   if(b.E("DesktopIcons").Visibility==Visibility.Visible){
    if(!iconsHidden.HasValue)iconsHidden=AuraDesk.DesktopIconState()==0;
    b.Show("DesktopSlash",iconsHidden.Value);
   }
  }
  string minute=now.ToString("yyyyMMddHHmm");
  if(lastMinute!=minute){
   lastMinute=minute;ClockInfo();AuraDepth.Refresh();
   if(C.Rule("Night"))foreach(var b in bars)b.Style();
  }
  Defer("Часы",C.On("ClockSeconds",false)?1010-now.Millisecond:(60-now.Second)*1000-now.Millisecond+5,Clock,true);
 }
 string lastMinute="",scene="";
 void Idle(){
  bool waiting=C.On("IdleSavings")&&!demo&&!checking;
  bool resting=waiting&&!SettingsVisible&&card==null&&launcher==null&&AuraNative.IdleSeconds()>=60;
  if(resting!=idleSavings){idleSavings=resting;Motion();Meter();Progress();}
  bool hide=!demo&&p.Rule("AutoIcons")&&AuraNative.IdleSeconds()>=60*Profile.Number(p.studio,"Idle",5,1,60);
  if(hide!=autoIcons){
   int state=AuraDesk.DesktopIconState();
   if(hide&&state==1)MarkIcons(AuraDesk.ToggleDesktopIcons());
   else if(!hide&&state>=0&&(state==1||AuraDesk.ToggleDesktopIcons()))MarkIcons(false);
  }
  if(waiting||p.Rule("AutoIcons")||autoIcons)Defer("Ярлыки",autoIcons?600:idleSavings?1500:5000,Idle,true);
 }
 void UpdateActive(){
  var fg=AuraNative.GetForegroundWindow();
  UpdateForeground(fg,fg!=IntPtr.Zero&&AuraNative.ProcessId(fg)!=Pid);
 }
 void UpdateForeground(IntPtr fg,bool external){
  var previousActive=active;
  if(external&&fg!=previousActive){
   var cls=AuraNative.WindowClass(fg);
   if(cls=="WorkerW"||cls=="Progman")Defer("Слой часов",160,AuraDepth.RepairDesktop,true);
  }
  if(external){active=fg;activeOwner=AuraNative.ProcessId(fg);}
  var prev=scene;
  if(external){
   bool browser=C.Rule("Browser");
   scene=C.Rule("Desktop")||browser||bars.Any(b=>C.Look(b.key).On("Dynamic"))?AuraNative.Scene(browser):"";
  }
  bool gaming=false,launcher=false,visibilityChanged=false;
  if(external&&!checking){
   switch(AuraNative.WindowClass(fg)){
    case "Windows.UI.Core.CoreWindow":case "Windows.UI.Composition.DesktopWindowContentBridge":
    case "WinUIDesktopWin32WindowClass":case "XamlExplorerHostIslandWindow":
     launcher=AuraNative.StartHost(fg)!=IntPtr.Zero||AuraShell.LauncherVisible();break;
   }
  }
  // Minimize first so the same foreground event can also hide the bar.
  if(external&&!launcher&&CanYieldSettings&&bars.Any(b=>b.CoveredBy(fg)))
   settings.WindowState=WindowState.Minimized;
  foreach(var b in bars){
   var d=b.d;
   int offset=external&&!launcher?b.FullscreenOffset(fg):-1;
   bool full=offset>=0;
   // A null foreground is common for one event during Alt+Tab.
   if(fg==IntPtr.Zero&&b.hidden&&!SettingsVisible&&b.GameCoversMonitor())full=true;
   gaming|=full;
   if(full&&external)b.RememberGame(fg,activeOwner,offset);
   b.cover=full?b.lastGame:b.primary||!C.On("ExtFullHide")?IntPtr.Zero:AuraDesk.SecondaryCover(d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top,Pid,fg);
   bool hide=b.cover!=IntPtr.Zero&&b.FullHide&&!SettingsVisible;
   if(hide&&(b==launchBar||b==traySource||b.HoldForSwitch()))hide=false;
   if(hide&&launcher&&AuraShell.SameScreen(b.h,fg))hide=false;
   if(hide&&peek!=null&&peek.Owner==b.w)CloseCard();
   if(hide!=b.hidden){visibilityChanged=true;b.SetHidden(hide);}
   if(hide&&offset>0)b.RecoverShift(fg,activeOwner,offset);
   if(active!=previousActive)b.Mark();b.Lang();
   if(prev!=scene||b.skin==5)b.Style();else b.DynamicChanged();
   b.Align();
  }
  gaming&=C.On("GameMode")&&C.Rule("QuietGame",true);
  if(gaming!=game){
   game=gaming;if(game&&toast!=null)toast.Close();Motion();
   foreach(var b in bars){b.Style();b.Music();}
   Progress();if(!game){ScanDevices();Weather();Defer("После игры",900,DispatchNotices,true);}
  }else if(visibilityChanged)Progress();
  if(peek!=null)peek.Reposition();
  Meter();
 }
 void Motion(){
  AuraIconMotion.Configure(Effects&&SystemParameters.ClientAreaAnimation,C.Skin==4,C.N("IconEffect",0,0,5),C.N("Duration",155,60,400),C.N("Lift",4,0,5),C.N("ZoomPct",15,0,24));
 }
 sealed partial class Bar {
  internal Window w;internal IntPtr h,cover;
  internal AuraDesk.Display d;
  readonly Aura a;
  Profile c{get{return a.C;}}
  internal bool primary{get{return (d.Flags&1)!=0;}}
  internal string key{get{return primary?"main":d.Name;}}
  internal bool registered,hidden,closed;
  bool tucked,merged;
  string zones;
  int reserved;
  internal bool pendingArea;
  AuraShell.Rect rect;
  string placement;
  Profile.ScreenStyle look{get{return c.Look(key);}}
  int height{get{return look.Height;}}
  internal int skin{get{return look.Skin;}}
  int gap{get{return skin==0||skin==3?0:look.N("BottomGap",8,0,32);}}
  double scale{get{return Math.Max(1,HwndSource.FromHwnd(h).CompositionTarget.TransformToDevice.M11);}}
  internal T Find<T>(string id)where T:class{return w.FindName(id) as T;}
  internal FrameworkElement E(string id){return Find<FrameworkElement>(id);}
  internal Button Btn(string id){return Find<Button>(id);}
  internal TextBlock Txt(string id){return Find<TextBlock>(id);}
  internal void Show(string id,bool on){E(id).Visibility=V(on);}
  internal Bar(Aura app,AuraDesk.Display display){
   a=app;d=display;w=Load("Panel");w.ShowActivated=false;w.Opacity=0;w.Width=1;w.Height=1;
   w.Left=d.Left;w.Top=d.Top;
   h=new WindowInteropHelper(w).EnsureHandle();
   AuraDesk.PanelStyle(h);
   HwndSource.FromHwnd(h).AddHook(Messages);
   if(primary)AuraNative.RegisterShellHookWindow(h);
   w.Closing+=(s,e)=>{if(!closed&&!a.ending){e.Cancel=true;a.Post(a.Quit);}};
   w.PreviewMouseDown+=delegate{if(!hidden)HoldPanel(420);};
   w.MouseEnter+=delegate{if(a.idleSavings)a.Idle();Wings();};
   w.MouseLeave+=delegate{a.Defer("Скрытие "+key,310,()=>{
    if(closed)return;
    if(interacting&&!w.IsMouseOver&&!w.IsMouseCaptureWithin&&!OwnsFlyout()){
     interacting=false;a.UpdateActive();
    }
    Wings();
   },true);};
   // A widget can finish measuring after Fit() (e.g. a folder or the
   // player's template). Recheck the real row widths before the first
   // frame, not on the next change of style or app list.
   foreach(var row in new[]{E("Quick"),E("Tray"),(FrameworkElement)Find<Border>("AppRail").Child})
    row.SizeChanged+=(s,e)=>{if(!closed&&e.WidthChanged)Fit();};
   Find<ScrollViewer>("AppScroll").PreviewMouseWheel+=(s,e)=>{var scroll=(ScrollViewer)s;scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;};
   Find<ScrollViewer>("AppScroll").ScrollChanged+=(s,e)=>{bool join=e.ExtentWidth-e.ViewportWidth>1&&look.Merge;if(join!=merged){merged=join;Style();}};
   Wire();
   Click("Privacy",()=>a.PrivacyCard(E("Privacy")));
   foreach(var id in Profile.Normal.Split(',','|').Concat(new[]{"Start"}))if(id!="PlayerCapsule")AuraIconMotion.Attach(E(id));
   w.Show();AuraDesk.Place(h,d.Left,d.Top,1,1);
  }
  IntPtr Messages(IntPtr window,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(closed||!a.ready)return IntPtr.Zero;
   if(msg==0x21){
    // WM_MOUSEACTIVATE can arrive before WPF has updated IsMouseOver.
    var cursor=System.Windows.Forms.Cursor.Position;
    var point=new Point(cursor.X,cursor.Y);
    var icons=E("Apps");
    if(((lp.ToInt64()>>16)&0xffff)==0x201&&icons.IsVisible&&
       new Rect(icons.RenderSize).Contains(icons.PointFromScreen(point))&&
       new Rect(E("AppScroll").RenderSize).Contains(E("AppScroll").PointFromScreen(point))){
     // Let the user's actual app click activate the bar and dismiss the shell.
     // Capture the foreground BEFORE Windows changes it for this mouse press.
     mouseOrigin=AuraNative.GetForegroundWindow();mouseTick=Environment.TickCount;
     if(AuraNative.StartHost(mouseOrigin)!=IntPtr.Zero||AuraShell.LauncherVisible())StartInteraction();
     handled=true;return new IntPtr(1); // MA_ACTIVATE, deliver the click
    }
    foreach(var id in new[]{"Language","Start"}){
     var control=E(id);if(!control.IsVisible)continue;
     var local=control.PointFromScreen(point);
     if(control.IsMouseOver||new Rect(control.RenderSize).Contains(local)){
      handled=true;return new IntPtr(3);
     }
    }
   }
   if(msg==ShellMsg){
    a.Defer("Окна",42,()=>a.Tasks(false));a.Defer("Фокус",8,a.UpdateActive);
   }
   if(msg==Explorer&&Explorer!=0&&a.armed){
    registered=false;reserved=0;
    if(primary)AuraNative.RegisterShellHookWindow(h);
    a.ShellChanged();a.Defer("Перезапуск Проводника",220,a.ReconnectShell,true);
   }
   if(msg==0x2e0||(!a.positioning&&(msg==0x7e||(msg==AppBar&&wp.ToInt32()==1))))a.Defer("Мониторы",130,a.Displays,true);
   if(primary&&msg==0x219){a.batteryRevision++;a.DeviceChanged();}
   if(msg==0x51)a.Defer("Язык",40,()=>Lang());
   return IntPtr.Zero;
  }
  bool OwnEdge{get{return !primary&&a.Replacing&&(c.On("ExtHideNative")||
   !AuraShell.SecondaryAtBottom(d.Left,d.Right,d.Bottom));}}
  bool placedAtEdge;
  internal string PanelStatus(){
   var mode=a.demo?"демо":a.windowsPanel?"виджеты":primary?"замена":placedAtEdge?"у края":"над панелью Windows";
   return (primary?"Основной":"Дополнительный")+" · "+mode+" · "+(hidden?"скрыта":
    "до края окна панели "+AuraShell.BottomDistance(h,d.Bottom)+" · отступ блоков "+gap+" ед.")+
    " · "+(look.Prefix==""?"общий стиль":"свой стиль")+" · "+
    (skin==5?"По окну · "+(merged?"объединение из-за ширины":solidByWindow?"сплошная":"островки"):
     new[]{"Сплошной","Плавающий","Стекло","Компактный","Док"}[skin])+
    " · резерв "+reserved+" пкс"+(pendingArea?" (отложен)":"")+
    (shift>0&&GameCoversMonitor()?" · сдвиг игры вверх на "+shift+" пкс":"");
  }
  double placedScale;
  int placedHeight;
  internal void CheckEdge(){
   if(closed||hidden||!registered||primary||placedHeight<=0||w.WindowState!=WindowState.Normal)return;
   if(placedAtEdge!=OwnEdge){a.Defer("Изменение места панели",80,a.Displays);return;}
   if(!placedAtEdge)return;
   if(placedScale!=scale){
    a.Defer("Пересчёт DPI",32,a.Displays);return;
   }
   if(AuraDesk.RepairEdge(h,d.Left,d.Right,d.Bottom,placedHeight)&&a.peek!=null&&a.peek.Owner==w)
    a.peek.Reposition();
  }
  internal bool RegisterArea(){
   if(!registered)registered=AuraShell.Taskbar()!=IntPtr.Zero&&AuraShell.Register(h,AppBar);
   return registered;
  }
  internal bool Positioned{get{return (registered&&reserved>0||pendingArea)&&placementFailure<0;}}
  long placementFailure=-1;
  internal void Position(){
   if(closed)return;
   try{PlacePanel();placementFailure=-1;}
   catch(IOException){
    if(placementFailure<0)placementFailure=a.life.ElapsedMilliseconds;
    if(!PlacementRetry(a.loginLaunch,a.life.ElapsedMilliseconds-placementFailure))throw;
    ReleaseArea();
    a.Defer("Повтор размещения "+key,500,()=>{if(!closed&&placementFailure>=0)a.Displays();});
   }
  }
  // ABM_SETPOS broadcasts a work-area change. Some borderless games resize
  // to that area even when the editor only previews a different bar height.
  bool UpdateReservation(int reserve,string signature){
   bool change=reserved!=reserve||placement!=signature||d.WorkBottom!=rect.Top;
   pendingArea=change&&(reserved==0||placement==signature)&&GameCoversMonitor();
   return change&&!pendingArea;
  }
  void PlacePanel(){
   if(closed)return;
   double dpi=scale;
   int size=(int)Math.Round((height+gap)*dpi),cap=(int)Math.Round(20*dpi);
   int top=d.Bottom-size,left=d.Left,width=d.Right-left;
   if(a.armed){
    if(reserved==0)CheckFirstPlacement();
    if(!primary&&a.Replacing)AuraShell.Secondary(h,c.On("ExtHideNative"));
    int reserve=c.On("AutoHide",false)?2:size;
    bool atEdge=placedAtEdge=OwnEdge;
    var signature=String.Join("/",new[]{d.Left,d.Right,d.Top,d.Bottom,atEdge?1:0});
    if(UpdateReservation(reserve,signature)){
     if(!RegisterArea())throw new IOException("Windows не зарезервировала место для панели.");
     var box=AuraShell.ReserveSecondary(h,d.Left,d.Top,d.Right,d.Bottom,reserve,atEdge);
     if(box.Right<=box.Left||box.Bottom<=box.Top)throw new IOException("Недоступна рабочая область "+d.Name);
     rect=box;reserved=reserve;placement=signature;
    }
    // Win and the editor may reveal the bar temporarily before its first reservation.
    if(reserved>0){
     top=AuraDesk.PanelTop(d.Bottom,rect.Bottom,size,atEdge);
     if(!atEdge){left=rect.Left;width=rect.Right-left;}
    }
   }else top=Math.Min(d.Bottom,d.WorkBottom)-size-8;
   if(!hidden){w.Width=width/dpi;w.Height=(size+cap)/dpi;}
   if(!hidden&&!AuraDesk.Place(h,left,top-cap,width,size+cap))throw new IOException("Не удалось расположить панель.");
   if(!hidden){
    placedScale=dpi;placedHeight=size+cap;w.Opacity=1;
    if(placedAtEdge)a.Defer("Привязка "+key,65,CheckEdge,true);
   }
   AuraDesk.AddEdge(h,top,(int)(dpi*96));
  }
  internal void Align(){
   if(hidden||closed)return;
   int trim=c.N("CenterTrim",0,-8,8);
   double extent=44;
   if(Separate)foreach(var name in new[]{"QuickPlate","CenterPlate","TrayPlate"}){
    var plate=E(name);
    if(plate.IsVisible&&!Double.IsNaN(plate.Height))extent=Math.Max(extent,plate.Height);
   }
   double offset=gap==0?double.NaN:AuraDesk.PanelAlignment(h,Pid,scale,(int)Math.Round(20*scale),(int)Math.Ceiling(extent*scale),trim);
   double room=Math.Max(0,Math.Floor((height-extent)*scale/2)/scale);
   offset=Math.Max(-room,Math.Min(room,double.IsNaN(offset)?trim:offset));
   var shift=E("Strip").RenderTransform as TranslateTransform;
   if(shift==null||shift.Y!=offset){
    E("Strip").RenderTransform=new TranslateTransform(0,offset);BackdropLayout(null,null);
   }
  }
  internal IntPtr lastGame;
  internal uint lastGamePid;
  internal bool FullHide{get{return c.On(primary?"FullHide":"ExtFullHide");}}
  internal bool CoveredBy(IntPtr window){return FullscreenOffset(window)>=0;}
  internal bool CoverStillValid(){
   if(cover==lastGame)return lastGamePid!=0&&AuraNative.ProcessId(cover)==lastGamePid&&shift==FullscreenOffset(cover);
   return !primary&&AuraDesk.StillCovered(cover,d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top,true);
  }
  internal bool GameCoversMonitor(){
   return lastGame!=IntPtr.Zero&&lastGamePid!=0&&AuraNative.ProcessId(lastGame)==lastGamePid&&CoveredBy(lastGame);
  }
  internal bool NeedsFullscreenRefresh(IntPtr foreground){
   if(a.SettingsVisible&&!a.CanYieldSettings)return false;
   if(!a.SettingsVisible&&(!FullHide||a.launchBar==this||a.traySource==this))return false;
   if(!CoveredBy(foreground))return false;
   if(a.CanYieldSettings)return true;
   // A button-up can go to the game. Release only this panel's stale capture.
   if(w.IsMouseCaptureWithin&&a.drag==null&&!OwnsFlyout()&&!AuraShell.TrayMouse())
    System.Windows.Input.Mouse.Capture(null);
   return !HoldForSwitch();
  }
  internal void EndEditingHold(){
   if(closed)return;
   if(w.IsMouseCaptured)w.ReleaseMouseCapture();
   if(a.launchBar==this||a.traySource==this||a.drag!=null||OwnsFlyout())return;
   holdUntil=launcherUntil=0;
   interacting=false;
  }
  long holdUntil,launcherUntil;
  internal bool ConsumeLauncher(){
   bool recent=a.life.ElapsedMilliseconds<launcherUntil;
   launcherUntil=0;return recent;
  }
  internal void StartInteraction(){
   launcherUntil=a.life.ElapsedMilliseconds+900;
   HoldPanel(600);
  }
  internal void SetHidden(bool hide){
   hidden=hide;w.Opacity=hide?0:1;w.Topmost=!hide;w.IsHitTestVisible=!hide;
   if(!hide)Position();
   UpdateBackdrops();
  }
  internal void HoldPanel(int ms){
   long until=a.life.ElapsedMilliseconds+ms;
   interacting=true;
   if(until<=holdUntil)return;
   holdUntil=until;
   a.Defer("После выбора "+key,ms+15,()=>{if(!closed)a.UpdateActive();},true);
  }
  bool interacting,afterTray,trayMouseDown;
  System.Drawing.Point trayClosePointer;
  // Explorer can capture the mouse without a matching WPF MouseEnter on release.
  // Keep only this already-visible bar until the pointer leaves its actual strip.
  internal bool PointerOver(FrameworkElement element){
   if(closed||hidden||!element.IsVisible||!element.IsLoaded)return false;
   var p=System.Windows.Forms.Cursor.Position;
   return new Rect(element.RenderSize).Contains(element.PointFromScreen(new Point(p.X,p.Y)));
  }
  internal void AfterTray(){
   if(closed||a.ending)return;
   HoldPanel(400);
   trayClosePointer=System.Windows.Forms.Cursor.Position;
   trayMouseDown=AuraShell.TrayMouse();
   afterTray=true;
   a.Defer("Курсор трея "+key,100,CheckTrayPointer,true);
  }
  void CheckTrayPointer(){
   if(closed||a.ending||!afterTray)return;
   if(a.traySource==this){afterTray=false;return;}
   var pointer=System.Windows.Forms.Cursor.Position;
   bool down=AuraShell.TrayMouse();
   bool clicked=down&&!trayMouseDown;
   trayMouseDown=down;
   if(PointerOver(E("Strip"))||PointerOver(Btn("TrayArrow"))||
      (!clicked&&pointer==trayClosePointer&&a.life.ElapsedMilliseconds<holdUntil)){
    a.Defer("Курсор трея "+key,100,CheckTrayPointer,true);
    return;
   }
   afterTray=false;
   if(!OwnsFlyout()&&!w.IsMouseCaptureWithin)interacting=false;
   Wings();a.UpdateActive();
  }
  bool OwnsFlyout(){
   return afterTray||openMenu!=null&&openMenu.IsOpen||
    a.card!=null&&a.anchor!=null&&Window.GetWindow(a.anchor)==w||
    a.peek!=null&&a.peek.Owner==w;
  }
  internal bool HoldForSwitch(){
   // Only retain an already revealed bar. Hover alone must never expose a hidden monitor.
   if(a.life.ElapsedMilliseconds<holdUntil)return true;
   if(!hidden&&(OwnsFlyout()||a.drag!=null||w.IsMouseCaptureWithin||
      interacting&&w.IsMouseOver&&PointerOver(E("Strip"))))return true;
   interacting=false;
   return false;
  }
  internal void Wings(){
   bool rest=!afterTray&&a.launchBar!=this&&openMenu==null&&!w.IsMouseCaptureWithin&&!w.IsMouseOver&&!a.SettingsVisible&&a.card==null&&a.drag==null&&a.traySource!=this;
   bool previous=tucked;tucked=c.On("AutoHide",false)&&rest;
   if(previous!=tucked&&a.ready)a.Defer("Видимость",5,()=>{a.Meter();a.Progress();});
   E("Stage").Visibility=tucked?Visibility.Hidden:Visibility.Visible;
   E("RevealEdge").Height=tucked?5:Math.Max(5,gap+1);
   Show("RevealEdge",c.On("AutoHide",false));
   foreach(string id in new[]{"QuickWrap","TrayWrap"})E(id).Opacity=rest&&c.Rule("Minimal")?0:1;
   UpdateBackdrops();
  }
  bool solidByWindow;
  IntPtr recentWindow;
  bool WindowIsExpanded(){
   return AuraDesk.SolidPanel(d,a.active,Pid,(int)Math.Ceiling(8*scale),ref recentWindow);
  }
  internal void RefreshWindowStyle(){
   if(closed||skin!=5||WindowIsExpanded()==solidByWindow)return;
   Style();Align();
  }
  internal bool Separate{get{return Profile.SeparateBlocks(skin,merged,solidByWindow);}}
  readonly PanelFinish finish=new PanelFinish();
  internal void PaintBackground(){
   if(closed)return;
   string[] hues={a.Surface,"#252147","#103341","#422239","#123929","#282A32"};
   var bg=hues[Profile.Number(c.studio,key+":hue",0,0,5)];
   solidByWindow=skin==5&&WindowIsExpanded();
   bool floating=Separate;
   var sample=c.Rule("Adaptive")?tone:null;
   bool bright=sample!=null&&sample.Bright;
   if(sample!=null){
    var original=((SolidColorBrush)Paint(bg)).Color;
    var rgb=sample.color;
    bg=Color.FromRgb((byte)(original.R*.62+rgb.R*.23),(byte)(original.G*.62+rgb.G*.23),(byte)(original.B*.62+rgb.B*.23)).ToString();
   }
   var shell=Find<Border>("Shell");
   var baseColor=((SolidColorBrush)Paint(bg)).Color;
   var accent=sample==null?((SolidColorBrush)Paint(a.Accent)).Color:Color.FromRgb(sample.color.R,sample.color.G,sample.color.B);
   int state=CurrentBackdropScene();
   bool fade=state!=lastBackdropScene&&a.Effects&&!a.checking&&SystemParameters.ClientAreaAnimation;
   lastBackdropScene=state;
   if(skin==2){
    double sat=look.N("Saturation",100,0,180)/100d;
    baseColor=PanelFinish.Saturate(baseColor,sat);accent=PanelFinish.Saturate(accent,sat);
   }
   if(state!=0)baseColor=PanelFinish.Mix(baseColor,state==1?accent:Colors.Black,state==1?.17:.19);
   finish.Select(skin,baseColor,accent);
   // Keep the gaps hit-testable without adding a visible full-width background.
   if(floating){
    shell.Background=Paint(bg,1d/255);shell.BorderThickness=new Thickness(0);
   }else finish.Apply(shell,Math.Max(1d/255,FillDensity("Shell",bright)),true,fade);
   Grid.SetRowSpan(shell,floating?1:2);
   Find<RowDefinition>("BottomSpace").Height=new GridLength(gap);
   E("Strip").Opacity=c.Rule("Night")&&Profile.IsNight(DateTime.Now.Hour)?.8:1;
   foreach(string id in new[]{"Quick","Center","Tray"}){
    string prefix=key+":"+id+":";
    var plate=Find<Border>(id+"Plate");plate.Visibility=V(floating);
    double amount=FillDensity(id,bright);
    plate.VerticalAlignment=VerticalAlignment.Center;
    plate.Height=Profile.Number(c.studio,prefix+"height",look.BlockHeight,46,height);
    plate.CornerRadius=new CornerRadius(Profile.Number(c.studio,prefix+"radius",look.Radius,0,32));
    finish.Apply(plate,amount,false,fade);
    if(a.editing){plate.BorderThickness=new Thickness(1);plate.BorderBrush=Paint(a.Accent);}
   }
   UpdateBackdrops();
  }
  internal void Style(){
   if(closed)return;
   var accent=Paint(a.Accent);var surface=Paint(a.Surface);
   if(w.Resources["Accent"]!=accent){w.Resources["Accent"]=accent;w.Resources["Tint"]=Paint(a.Accent,.22);}
   if(w.Resources["Surface"]!=surface)w.Resources["Surface"]=surface;
   var scroll=Find<ScrollViewer>("AppScroll");
   merged=look.Merge&&scroll.ExtentWidth-scroll.ViewportWidth>1;
   PaintBackground();
   if(a.page==0&&a.settings!=null&&a.displayList!=null&&a.screen==key&&a.separateSettings!=Separate)
    a.Defer("Фон экрана",110,()=>{if(!closed&&a.page==0&&a.settings!=null&&a.screen==key&&a.separateSettings!=Separate)a.RefreshPage();},true);
   if(zones!=c.Zones){
    zones=c.Zones;
    foreach(var name in Profile.Normal.Split(',','|')){var item=E(name);var parent=item.Parent as Panel;if(parent!=null)parent.Children.Remove(item);}
    var lanes=zones.Split('|');
    for(int i=0;i<3;i++)foreach(var name in lanes[i].Split(',').Where(x=>x.Length>0))Find<Panel>(new[]{"Quick","MiddleTools","Tray"}[i]).Children.Add(E(name));
   }
   foreach(string lane in new[]{"Quick","MiddleTools","Tray"}){
    int spacing=lane=="Quick"?c.N("LeftGap",1,0,10):lane=="Tray"?c.N("RightGap",1,0,10):c.N("Gap",2,0,10);
    foreach(FrameworkElement child in Find<Panel>(lane).Children)
     child.Margin=new Thickness(spacing,child.Margin.Top,spacing,child.Margin.Bottom);
   }
   E("Start").Margin=new Thickness(c.N("Gap",2,0,10),0, c.N("Gap",2,0,10),0);
   foreach(string id in Profile.Normal.Split(',','|').Concat(new[]{"Start","Apps"}))
    if(id!="Privacy")Show(id,!(a.windowsPanel&&Profile.SuppliedByWindows(id))&&(id=="PlayerCapsule"?c.PlayerVisible(primary,a.session!=null,key):c.Widget(primary,id,key)));
   PrivacyIndicator();
   E("Apps").Resources["DockNeighbours"]=skin==4;
   Show("AppScroll",!a.windowsPanel||Find<Panel>("MiddleTools").Children.Cast<UIElement>().Any(x=>x.Visibility==Visibility.Visible));
   Show("Date",c.On(primary?"SeeDate":"ExtDate"));Show("DesktopSlash",AuraDesk.DesktopIconState()==0);
   Btn("Settings").Background=a.settings!=null?Paint(a.Accent,.32):Brushes.Transparent;
   Battery();Fit();Wings();
  }
  double DisplayWidth{get{return (d.Right-d.Left)/scale;}}
  internal void Fit(){
   var l=E("QuickWrap");var r=E("TrayWrap");
   double available=Math.Max(200,DisplayWidth-30);
   foreach(var side in new[]{l,r}){
    var inner=(Panel)((Panel)side).Children[1];
    side.Visibility=V(inner.Children.Cast<UIElement>().Any(x=>x.Visibility==Visibility.Visible));
    side.LayoutTransform=Transform.Identity;side.Measure(new Size(double.PositiveInfinity,height+20));
   }
   double left=l.DesiredSize.Width,right=r.DesiredSize.Width;
   double ratio=Math.Max(.25,Math.Min(1,(available-130)/Math.Max(1,left+right)));
   if(ratio<1)foreach(var side in new[]{l,r})side.LayoutTransform=new ScaleTransform(ratio,ratio);
   // Reserve matching space on both sides when the icon rail can fit.
   // Keep Auto sizing so rounded margins cannot clip the outer widgets.
   l.Measure(new Size(double.PositiveInfinity,height+20));
   r.Measure(new Size(double.PositiveInfinity,height+20));
   double reserve=Math.Max(l.DesiredSize.Width,r.DesiredSize.Width);
   reserve=Math.Min(reserve,Math.Max(0,(available-130)/2));
   // A crowded rail uses the free side space instead of staying centred and clipping Start.
   var rail=Find<Border>("AppRail");
   rail.LayoutTransform=Transform.Identity;rail.Padding=new Thickness(14,20,14,0);
   Show("StartDivider",E("Apps").Visibility==Visibility.Visible&&E("Start").Visibility==Visibility.Visible&&Find<Panel>("Apps").Children.Count>0);
   rail.InvalidateMeasure();rail.Measure(new Size(double.PositiveInfinity,height+20));
   double wanted=rail.DesiredSize.Width;
   if(wanted>available-2*reserve)reserve=0;
   // On narrow screens the icons shrink to fit; scrolling starts only below 60%.
   double room=available-l.DesiredSize.Width-r.DesiredSize.Width;
   if(reserve==0&&wanted>room&&room>0){
    double shrink=Math.Max(.6,room/wanted);
    rail.LayoutTransform=new ScaleTransform(shrink,shrink);
    rail.Padding=new Thickness(14,20/shrink,14,0);
   }
   rail.InvalidateMeasure();
   Find<ColumnDefinition>("LeftSpace").MinWidth=reserve;
   Find<ColumnDefinition>("RightSpace").MinWidth=reserve;
  }
  internal void ShowTime(string clock,string date){
   var text=Txt("Clock");if(text.Text!=clock)text.Text=clock;
   text=Txt("Date");if(text.Text!=date)text.Text=date;
  }
  internal void Time(){
   var now=DateTime.Now;
   ShowTime(now.ToString(c.On("ClockSeconds",false)?"HH:mm:ss":"HH:mm"),now.ToString("dd.MM.yyyy"));Lang();
   Show("DesktopSlash",AuraDesk.DesktopIconState()==0);
  }
  internal void UpdateNetwork(){
   if(!closed&&!a.demo)Txt("NetworkGlyph").Text=a.networkSymbol;
  }
  internal void Battery(){
   UpdateNetwork();
   Device laptop;
   bool known=a.devices.TryGetValue("computer",out laptop);
   bool visible=known&&!a.windowsPanel&&c.Widget(primary,"PowerBox");
   bool network=!a.windowsPanel&&c.Widget(primary,"Network");
   bool sound=!a.windowsPanel&&c.Widget(primary,"Sound");
   bool resize=E("PowerBox").Visibility!=V(visible);
   Show("NetworkGlyph",network);Show("Sound",sound);Show("PowerBox",visible);
   Show("Network",network||sound||visible);
   if(resize){Fit();Wings();}
   if(!visible)return;
   double width=44*laptop.Value/100d;
   Txt("BatteryText").Text=laptop.Value+"%";
   Show("ChargeBolt",laptop.ChargingNow);
   var inset=new Thickness(0,0,Math.Min(8,44-width),0);
   E("BatteryLabel").Margin=E("BatteryLabelInk").Margin=inset;
   E("PowerBox").ToolTip="Ноутбук · "+laptop.Value+"%"+(laptop.Charging?" · От сети":" · От батареи");
   var fill=Find<Border>("BatteryFill");fill.Width=width;
   fill.Background=AuraSystemBattery.Low(laptop.Value,Profile.Threshold(c.studio,"computer"),laptop.Charging)?Paint("#FF8893"):Brushes.White;
   E("BatteryInk").Clip=new RectangleGeometry(new Rect(0,0,width,15),2.5,2.5);
  }
  internal void Lang(string current=null){
   if(closed||a.windowsPanel||!c.Widget(primary,"Language"))return;
   var button=Btn("Language");
   string code=current??AuraNative.InputLanguage(a.InputWindow());
   if((string)button.Content!=code)button.Content=code;
  }
  internal void ReleaseArea(){
   if(registered)AuraShell.Remove(h);
   registered=false;reserved=0;placement=null;pendingArea=false;
  }
  internal void Dispose(){
   if(openMenu!=null)openMenu.IsOpen=false;
   if(a.launchBar==this)a.CloseLauncher();
   closed=true;ClearBackdrops();if(a.traySource==this&&a.trayCancel!=null)a.trayCancel.Cancel();if(primary)AuraNative.DeregisterShellHookWindow(h);
   ReleaseArea();
   if(a.armed&&!primary&&!a.windowsPanel)AuraShell.Secondary(h,false);
   w.Close();
  }
 }
}
