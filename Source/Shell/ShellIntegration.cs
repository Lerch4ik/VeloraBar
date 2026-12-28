using System;
using System.Runtime.InteropServices;
public static class AuraShell {
 // Private Explorer COM interfaces. Unused slots preserve the ABI for the specified IIDs.
 [ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Services {
  void QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object value);
 }
 [ComImport,Guid("4D4C1E64-E410-4FAA-BAFA-59CA069BFEC2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Monitors {
  void CountSlot(); void ConnectedSlot(); void AtSlot();
  void GetFromHandle(IntPtr display,[MarshalAs(UnmanagedType.IUnknown)] out object monitor);
 }
 [ComImport,Guid("D8D60399-A0F1-F987-5551-321FD1B49864"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Launcher {
  void ShowStartView(int method,int flags);
  void Dismiss();
  void Slot5(); void Slot6();
  void IsVisible(out int visible);
  void Slot8(); void Slot9();
  void ConnectToMonitor([MarshalAs(UnmanagedType.IUnknown)] object monitor);
 }
 static object Service(object shell,string id,Type type){
  Guid sid=new Guid(id),iid=type.GUID;
  object value;
  ((Services)shell).QueryService(ref sid,ref iid,out value);
  return value;
 }
 static void ReleaseService(object o){
  if(o!=null && Marshal.IsComObject(o))Marshal.ReleaseComObject(o);
 }
 // Documented IAppVisibility is independent of the launcher window title,
 // process name and the implementation of the private launcher service.
 [ComImport,Guid("2246EA2D-CAEA-4444-A3C4-6DE827E44313"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AppVisibility {
  [PreserveSig] int GetAppVisibilityOnMonitor(IntPtr monitor,out int state);
  [PreserveSig] int IsLauncherVisible(out int visible);
 }
 public static bool LauncherVisible(){
  object instance=null;
  try{
   instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("7E5FE3D9-985F-4908-91F9-EE19F9FD1514"),true));
   int visible;
   return ((AppVisibility)instance).IsLauncherVisible(out visible)>=0&&visible!=0;
  }catch{return false;}finally{ReleaseService(instance);}
 }
 public static bool SameScreen(IntPtr panel,IntPtr other){
  if(panel==IntPtr.Zero||other==IntPtr.Zero)return false;
  IntPtr monitor=MonitorFromWindow(panel,0);
  return monitor!=IntPtr.Zero&&monitor==MonitorFromWindow(other,0);
 }
 public static string ToggleStart(IntPtr panel,bool closeOnly,bool probe){
  IntPtr target=MonitorFromWindow(panel,0);
  if(target==IntPtr.Zero)return "No display";
  object shell=null,monitors=null,monitor=null,launcher=null;
  string step="Shell";
  try {
   shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239"),true));
   step="Launcher";
   launcher=Service(shell,"6F86E01C-C649-4D61-BE23-F1322DDECA9D",typeof(Launcher));
   Launcher start=(Launcher)launcher;
   if(closeOnly&&!probe&&LauncherVisible()){
    step="Dismiss";start.Dismiss();return "Closed";
   }
   step="IsVisible";
   int visible;
   start.IsVisible(out visible);
   if(probe)return visible!=0 ? "Visible" : "Hidden";
   if(visible!=0){step="Dismiss";start.Dismiss();return "Closed";}
   if(closeOnly)return "AlreadyClosed";
   step="MonitorService";
   monitors=Service(shell,"47094E3A-0CF2-430F-806F-CF9E4F0F12DD",typeof(Monitors));
   step="GetFromHandle";
   ((Monitors)monitors).GetFromHandle(target,out monitor);
   if(monitor==null)return "Missing monitor";
   step="ConnectToMonitor";
   start.ConnectToMonitor(monitor);
   step="ShowStartView";
   start.ShowStartView(11,0);
   return "Requested";
  }catch(Exception e){return step+" 0x"+Marshal.GetHRForException(e).ToString("X8");}
  finally{ReleaseService(monitor);ReleaseService(monitors);ReleaseService(launcher);ReleaseService(shell);}
 }

 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
 [StructLayout(LayoutKind.Sequential)] struct AppBarData { public uint Size; public IntPtr Window; public uint Callback,Edge; public Rect Bounds; public IntPtr Param; }
 [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
 static AppBarData Data(IntPtr window) { var d=new AppBarData(); d.Size=(uint)Marshal.SizeOf(typeof(AppBarData)); d.Window=window; return d; }
 public static IntPtr Taskbar() { return FindWindow("Shell_TrayWnd",null); }
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect box);
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 public static int DefaultBarHeight(){
  var h=Taskbar(); Rect box;
  if(h==IntPtr.Zero || !GetWindowRect(h,out box))return 48;
  uint dpi=GetDpiForWindow(h);
  if(dpi==0 || box.Right-box.Left<=box.Bottom-box.Top)return 48;
  int dip=(int)Math.Round((box.Bottom-box.Top)*96.0/dpi);
  return dip>=48 && dip<=76 ? dip : 48;
 }
 public static int State() { var d=Data(Taskbar()); return unchecked((int)SHAppBarMessage(4,ref d).ToUInt64()); }
 public static void SetState(int state) { var d=Data(Taskbar()); d.Param=new IntPtr(state); SHAppBarMessage(10,ref d); }
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 public static uint WindowOwner(IntPtr h){
  uint process;return GetWindowThreadProcessId(h,out process)==0 ? 0u : process;
 }
 internal static bool TrayButton(string cls,string id){
  return cls=="SystemTray.NormalButton"&&id=="SystemTrayIcon";
 }
 internal static bool TrayGlyph(string name){
  return name=="\uE971"||name=="\uE972"||name=="\uE70E"||name=="\uE70D";
 }
 internal static bool TrayFocusHost(IntPtr bar,IntPtr foreground,uint pid){
  return pid!=0&&bar!=IntPtr.Zero&&foreground!=IntPtr.Zero&&WindowOwner(foreground)==pid&&
   (foreground==bar||GetAncestor(foreground,2)==bar);
 }
 public static bool IsChevron(string cls,string id,string label){
  if(id=="OverflowButton"&&(cls??"").StartsWith("SystemTray.",StringComparison.Ordinal))return true;
  // IconView is also the shell's generic wrapper for the chevron. A
  // NotifyIconView belongs to an app, so never trust its tooltip alone.
  if(cls=="SystemTray.NotifyIconView"&&id!="SystemTrayIconChevron"&&id!="HiddenIconsButton"&&id!="SystemTrayChevron")return false;
  if(cls=="Button"&&id=="1502")return true; // Explorer TrayNotifyWnd
  string[] names={"Chevron","ChevronIconView","ChevronIcon","ChevronButton","NotificationChevron","SystemTrayIconChevron","SystemTrayChevron","HiddenIconsButton","OverflowChevron","HiddenIconsMenu","SystemTrayChevronButton","NotificationAreaChevron","SystemTrayOverflowButton"};
  foreach(var name in names){
   if(cls=="SystemTray."+name||id==name||id=="SystemTray."+name||cls==name)return true;
  }
  string text=(label??"").Trim().Replace('\u00a0',' ').Replace("\u200e","").Replace("\u200f","");
  if(text.EndsWith(".",StringComparison.Ordinal))text=text.Substring(0,text.Length-1);
  // Some shells append a state or the localized keyboard hint after a comma.
  // Only strip that suffix on Explorer's own system button.
  if(TrayButton(cls,id)){
   int split=text.IndexOfAny(new[]{',','\n','\r'});
   if(split>0)text=text.Substring(0,split).TrimEnd();
  }
  if(cls=="SystemTray.IconView"&&id!=""&&id!="SystemTrayIcon"&&id!="SystemTray.IconView")return false;
  foreach(string name in new[]{"Отобразить скрытые значки","Отображать скрытые значки области уведомлений","Показать скрытые значки","Отображение скрытых значков","Показ скрытых значков","Показать скрытые значки области уведомлений","Скрытые значки","Меню скрытых значков","Отображать скрытые значки","Показать скрытые значки на панели задач","Notification Chevron","Show hidden icons","Hidden icons menu","Hidden icons","Pokaż ukryte ikony","Menu ukrytych ikon","Ausgeblendete Symbole einblenden","Mostrar iconos ocultos","Afficher les icônes cachées","Показати приховані піктограми"}){
   if(text.Equals(name,StringComparison.OrdinalIgnoreCase)||text.StartsWith(name+" (",StringComparison.OrdinalIgnoreCase))return true;
  }
  return false;
 }
 public static IntPtr[] TrayRoots(IntPtr bar){
  var roots=new System.Collections.Generic.List<IntPtr>();
  uint pid=WindowOwner(bar);
  if(pid==0)return roots.ToArray();
  var notify=FindWindowEx(bar,IntPtr.Zero,"TrayNotifyWnd",null);
  foreach(var parent in new[]{notify,bar}){
   if(parent==IntPtr.Zero||WindowOwner(parent)!=pid)continue;
   foreach(string cls in new[]{"Windows.UI.Composition.DesktopWindowContentBridge","Microsoft.UI.Content.DesktopChildSiteBridge","Windows.UI.Input.InputSite.WindowClass"}){
    var bridge=IntPtr.Zero;
    for(int i=0;i<8;i++){
     bridge=FindWindowEx(parent,bridge,cls,null);
     if(bridge==IntPtr.Zero)break;
     if(WindowOwner(bridge)==pid)roots.Add(bridge);
    }
   }
   roots.Add(parent);
  }
  return roots.ToArray();
 }
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int id,out int value,int size);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [StructLayout(LayoutKind.Sequential)] struct TrayPoint{public int X,Y;}
 [DllImport("user32.dll")] static extern bool GetCursorPos(out TrayPoint p);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(TrayPoint p);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int max);
 public static bool TrayEscape(){return GetAsyncKeyState(27)<0;}
 public static bool TrayMouse(){return GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0||GetAsyncKeyState(4)<0;}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
 const int TransitionsForcedDisabled=3;
 // The process may exit in the middle of opening the tray. Tag changes on
 // Explorer's exact HWND so the independent guard can also undo them.
 const string OverflowStage="VeloraBar.OverflowStage.v1",OverflowMotion="VeloraBar.OverflowMotion.v1";
 static IntPtr stagedOverflow;
 internal static bool IsStagedOverflow(IntPtr h){return h!=IntPtr.Zero&&h==stagedOverflow;}
 internal static bool StageOverflow(IntPtr h){
  int style=GetWindowLongW(h,-20);
  if((style&Layered)!=0||!SetProp(h,OverflowStage,new IntPtr(1)))return false;
  SetWindowLongW(h,-20,style|Layered);
  if(SetLayeredWindowAttributes(h,0,0,2))return true;
  ReleaseOverflowStage(h);return false;
 }
 internal static bool ReleaseOverflowStage(IntPtr h){
  if(GetProp(h,OverflowStage)==IntPtr.Zero)return true;
  int style=GetWindowLongW(h,-20);
  if((style&Layered)!=0){
   SetWindowLongW(h,-20,style&~Layered);
   if((GetWindowLongW(h,-20)&Layered)!=0)return false;
  }
  RemoveProp(h,OverflowStage);
  return true;
 }
 internal static void RevealStagedOverflow(uint owner){
  var h=stagedOverflow;
  if(h==IntPtr.Zero)return;
  if(owner!=0&&WindowOwner(h)==owner&&!ReleaseOverflowStage(h))return;
  stagedOverflow=IntPtr.Zero;
 }
 internal static void RestoreOverflowTransitions(IntPtr h,uint pid){
  if(WindowOwner(h)!=pid||pid==0||GetProp(h,OverflowMotion)==IntPtr.Zero)return;
  int enabled=0;
  if(DwmSetWindowAttribute(h,TransitionsForcedDisabled,ref enabled,4)==0)RemoveProp(h,OverflowMotion);
 }
 static void RestoreOverflowWindows(uint owner){
  if(owner==0)return;
  foreach(string cls in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
   IntPtr h=IntPtr.Zero;
   for(int i=0;i<12;i++){
    h=FindWindowEx(IntPtr.Zero,h,cls,null);
    if(h==IntPtr.Zero)break;
    if(WindowOwner(h)!=owner)continue;
    if(ReleaseOverflowStage(h)&&h==stagedOverflow)stagedOverflow=IntPtr.Zero;
    RestoreOverflowTransitions(h,owner);
   }
  }
 }
 internal static void PositionHiddenOverflow(IntPtr bar,int center,int edge,int left,int top,int right,int bottom,
  System.Collections.Generic.HashSet<IntPtr> suppressedTransitions){
  uint pid=WindowOwner(bar);
  if(pid==0||bar!=Taskbar())return;
  foreach(string cls in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
   IntPtr h=IntPtr.Zero;
   for(int i=0;i<12;i++){
    h=FindWindowEx(IntPtr.Zero,h,cls,null);
    if(h==IntPtr.Zero)break;
    Rect box;
    if(WindowOwner(h)!=pid||IsWindowVisible(h)||!GetWindowRect(h,out box))continue;
    int width=box.Right-box.Left,height=box.Bottom-box.Top;
    if(width<16||height<16||width>right-left||height>bottom-top)continue;
    // Explorer can reset the initial position as part of opening the XAML flyout.
    // Keep an existing flyout out of composition until the opening loop moves it.
    if(stagedOverflow==IntPtr.Zero&&cls=="TopLevelWindowForOverflowXamlIsland"){
     // DWM cloaking is refused for another process's window; zero alpha is not.
     int current;
     if(DwmGetWindowAttribute(h,14,out current,4)==0&&current==0&&StageOverflow(h))stagedOverflow=h;
    }
    int disabled;
    if(!suppressedTransitions.Contains(h)&&
       DwmGetWindowAttribute(h,TransitionsForcedDisabled,out disabled,4)==0&&disabled==0&&
       SetProp(h,OverflowMotion,new IntPtr(1))){
     disabled=1;
     if(DwmSetWindowAttribute(h,TransitionsForcedDisabled,ref disabled,4)==0)
      suppressedTransitions.Add(h);
     else RemoveProp(h,OverflowMotion);
    }
    var pos=OverflowBounds(width,height,center,edge,left,top,right,bottom);
    if(pos.Left!=box.Left||pos.Top!=box.Top)
     SetWindowPos(h,IntPtr.Zero,pos.Left,pos.Top,0,0,0x4215u);
   }
  }
 }
 // Reuse only an initialized Explorer flyout, never a placeholder or another process.
 public static bool RevealOverflow(IntPtr bar){
  uint pid=WindowOwner(bar);
  if(pid==0||bar!=Taskbar()||OpenOverflow()!=IntPtr.Zero)return false;
  IntPtr candidate=IntPtr.Zero;
  // A hidden XAML island can have valid bounds but no rendered icons.
  foreach(string cls in new[]{"NotifyIconOverflowWindow"}){
   IntPtr h=IntPtr.Zero;
   for(int i=0;i<12;i++){
    h=FindWindowEx(IntPtr.Zero,h,cls,null);if(h==IntPtr.Zero)break;
    Rect box;int cloaked;
    if(WindowOwner(h)!=pid||IsWindowVisible(h)||!GetWindowRect(h,out box)||
       box.Right-box.Left<32||box.Bottom-box.Top<32||
       DwmGetWindowAttribute(h,14,out cloaked,4)!=0||cloaked!=0)continue;
    var child=FindWindowEx(h,IntPtr.Zero,"ToolbarWindow32",null);
    if(child==IntPtr.Zero||WindowOwner(child)!=pid)continue;
    if(candidate!=IntPtr.Zero)return false;
    candidate=h;
   }
  }
  return candidate!=IntPtr.Zero&&Taskbar()==bar&&WindowOwner(candidate)==pid&&
   WindowOwner(bar)==pid&&OpenOverflow()==IntPtr.Zero&&ShowWindowAsync(candidate,8);
 }
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
 internal static bool TrayReachable(IntPtr h,int left,int top,int right,int bottom){
  Rect r;
  if(h==IntPtr.Zero||!IsWindowVisible(h)||!GetWindowRect(h,out r)||
     r.Left<left-3||r.Top<top-3||r.Right>right+3||r.Bottom>bottom+3)return false;
  int width=r.Right-r.Left,height=r.Bottom-r.Top;
  if(width<16||height<16)return false;
  if(ModernOverflow(h)){
   var child=FindWindowEx(h,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null);
   if(child==IntPtr.Zero)child=FindWindowEx(h,IntPtr.Zero,"Microsoft.UI.Content.DesktopChildSiteBridge",null);
   if(child!=IntPtr.Zero&&!IsWindowVisible(child))return false;
  }
  for(int i=1;i<=3;i++){
   var hit=WindowFromPoint(new TrayPoint{X=r.Left+width*i/4,Y=r.Top+height/2});
   if(hit==h||GetAncestor(hit,2)==h)return true;
  }
  return false;
 }
 internal static bool RaiseOverflow(IntPtr h){
  if(h==IntPtr.Zero||h!=OpenOverflow())return false;
  // Raise within the existing band. Do not change Explorer's topmost style.
  return SetWindowPos(h,(GetWindowLongW(h,-20)&8)!=0?new IntPtr(-1):IntPtr.Zero,0,0,0,0,0x4053);
 }
 public static bool OutsideOverflow(IntPtr popup){
  TrayPoint p;Rect r;
  if(!GetCursorPos(out p))return false;
  if(popup!=IntPtr.Zero&&GetWindowRect(popup,out r)&&p.X>=r.Left&&p.X<r.Right&&p.Y>=r.Top&&p.Y<r.Bottom)return false;
  var cls=new System.Text.StringBuilder(128);
  GetClassName(WindowFromPoint(p),cls,cls.Capacity);
  return cls.ToString()!="#32768";
 }
 public static void CancelOverflow(IntPtr popup){
  if(popup==IntPtr.Zero||popup!=OpenOverflow())return;
  // Target Explorer's verified popup only. Never send a global Escape or WM_CLOSE.
  PostMessageW(popup,0x1F,IntPtr.Zero,IntPtr.Zero);
  PostMessageW(popup,0x100,new IntPtr(27),new IntPtr(0x00010001));
  PostMessageW(popup,0x101,new IntPtr(27),new IntPtr(unchecked((int)0xC0010001)));
 }
 public static bool HideStuckOverflow(IntPtr bar,uint owner,IntPtr popup){
  if(owner==0||bar==IntPtr.Zero||popup==IntPtr.Zero||bar!=Taskbar()||WindowOwner(bar)!=owner)return false;
  // Never close or destroy Explorer's windows. Only hide the same visible overflow.
  return popup==OpenOverflow()&&WindowOwner(popup)==owner&&ShowWindowAsync(popup,0);
 }
 public static IntPtr OpenOverflow(){
  uint pid=WindowOwner(Taskbar());if(pid==0)return IntPtr.Zero;
  foreach(string cls in new[]{"TopLevelWindowForOverflowXamlIsland","NotifyIconOverflowWindow"}){
   IntPtr h=IntPtr.Zero;
   for(int i=0;i<12;i++){
    h=FindWindowEx(IntPtr.Zero,h,cls,null);if(h==IntPtr.Zero)break;
    int cloaked;Rect box;
    if(WindowOwner(h)!=pid||!IsWindowVisible(h)||!GetWindowRect(h,out box)||
       box.Right-box.Left<16||box.Bottom-box.Top<16)continue;
    if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)continue;
    return h;
   }
  }
  return IntPtr.Zero;
 }
 // Windows 11's five-column overflow has 40 DIP cells and 4 DIP padding.
 // Only repair a stable, partially visible row on this specific layout.
 internal static int OverflowHeight(int width,int height,uint dpi,int contentHeight,int available){
  if(dpi<96||dpi>480||height<=0||available<=height)return height;
  double scale=dpi/96.0;
  if(contentHeight>height+1&&contentHeight<=available&&contentHeight-height<=40*scale)
   return contentHeight;
  if(Math.Abs(width-208*scale)>2||height<40*scale)return height;
  double rows=(height/scale-8)/40;
  double fraction=rows-Math.Floor(rows);
  if(fraction<.15||fraction>.94)return height;
  int full=(int)Math.Round((8+40*Math.Ceiling(rows))*scale);
  return full<=available?full:height;
 }
 // Explorer may retain the width from another display. Prefer the actual
 // XAML bridge extent. Only infer a missing column on a known 40 DIP grid.
 internal static int OverflowWidth(int width,int height,uint dpi,int contentWidth,int available){
  if(dpi<96||dpi>480||width<=0||available<=width)return width;
  double scale=dpi/96.0;
  if(contentWidth>width+1&&contentWidth<=available&&contentWidth-width<=40*scale)
   return contentWidth;
  double rows=(height/scale-8)/40;
  int rowCount=(int)Math.Round(rows);
  if(rowCount<1||Math.Abs(rows-rowCount)*40*scale>2.5)return width;
  double columns=(width/scale-8)/40;
  double partial=columns-Math.Floor(columns);
  if(columns<1||columns>=5||partial<.15||partial>.94)return width;
  int full=(int)Math.Round((8+40*Math.Ceiling(columns))*scale);
  return full<=available?full:width;
 }
 internal static Rect OverflowBounds(int width,int height,int center,int edge,int left,int top,int right,int bottom){
  int x=Math.Max(left,Math.Min(right-width,center-width/2));
  int y=Math.Max(top,Math.Min(bottom,edge)-height);
  return new Rect{Left=x,Top=y,Right=x+width,Bottom=y+height};
 }
 internal static bool ModernOverflow(IntPtr h){
  var cls=new System.Text.StringBuilder(80);
  return GetClassName(h,cls,cls.Capacity)>0&&cls.ToString()=="TopLevelWindowForOverflowXamlIsland";
 }
 internal static int IconWidth(int width,int height,int first,int last,int cell,int available){
  // Mirror the first cell's inset even if UIA clips the last button's right edge.
  if(cell<24||cell>200||first<0||first>cell/2||last<first||last>width+cell)return width;
  int measured=last+cell+first;
  return measured>width+2&&measured-width<=cell&&measured<=available&&height>=cell?measured:width;
 }
 internal static int SingleRowWidth(int width,int height,uint dpi,int available){
  if(dpi<96||dpi>480)return width;
  double step=40*dpi/96.0;
  // Some builds add a one-pixel border on each side outside the padding.
  if(Math.Abs(height-1.2*step)>3||width<height)return width;
  double steps=(width-height)/step;
  int count=(int)Math.Ceiling(steps);
  if(count>4||steps%1<.15||steps%1>.94)return width;
  int full=height+(int)Math.Round(count*step);
  return full<=available?full:width;
 }
 internal sealed class OverflowLayout {
  int lastWidth,lastHeight,attempts,childAttempts;
  long changedAt,nextCheck;
  internal int IconLeft,IconLast,IconCell;
  internal void SetIcons(int[] icons){IconLeft=icons[0];IconLast=icons[1];IconCell=icons[2];}
  internal string Report="";
  internal bool Settled(int width,int height,long now){
   if(lastWidth!=width||lastHeight!=height){
    lastWidth=width;lastHeight=height;changedAt=now;return false;
   }
   return now-changedAt>=180&&now>=nextCheck;
  }
  internal void Position(IntPtr h,int center,int edge,int left,int top,int right,int bottom,long now){
   Rect r;
   if(h==IntPtr.Zero||!GetWindowRect(h,out r))return;
   int width=r.Right-r.Left,height=r.Bottom-r.Top;
   if(width<16||height<16)return;
   int target=height,targetWidth=width;
   if(Settled(width,height,now)&&ModernOverflow(h)){
    nextCheck=now+350;
    uint dpi=GetDpiForWindow(h);
    IntPtr child=FindWindowEx(h,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null);
    if(child==IntPtr.Zero)child=FindWindowEx(h,IntPtr.Zero,"Microsoft.UI.Content.DesktopChildSiteBridge",null);
    Rect content=new Rect();
    bool measured=child!=IntPtr.Zero&&WindowOwner(child)==WindowOwner(h)&&GetWindowRect(child,out content);
    int cw=measured&&Math.Abs(content.Left-r.Left)<=2?content.Right-r.Left:0;
    int ch=measured&&Math.Abs(content.Top-r.Top)<=2?content.Bottom-r.Top:0;
    int available=right-left;
    int desired=IconWidth(width,height,IconLeft,IconLast,IconCell,available);
    if(desired==width){
     desired=OverflowWidth(width,height,dpi,cw,available);
     if(cw<=width+1)desired=Math.Max(desired,SingleRowWidth(width,height,dpi,available));
    }
    if(attempts<2){
     targetWidth=desired;
     target=OverflowHeight(desired,height,dpi,ch,Math.Min(edge,bottom)-top);
    }
    Report=" · "+width+"×"+height+" · DPI "+dpi+" · XAML "+cw+"×"+ch+" · UIA "+IconLeft+"/"+IconLast+"/"+IconCell+" · цель "+desired+" · попытки "+attempts+"/"+childAttempts;
    // A correctly sized popup can still contain a stale, narrower XAML surface.
    if(desired==width&&cw>0&&width-cw>4&&width-cw<=Math.Max(IconCell,40*dpi/96.0)&&
       Math.Abs(ch-height)<=2&&childAttempts<1&&h==OpenOverflow()&&IsWindowVisible(child)){
     childAttempts++;
     SetWindowPos(child,IntPtr.Zero,0,0,width,content.Bottom-content.Top,0x4016u);
    }
   }
   var pos=OverflowBounds(targetWidth,target,center,edge,left,top,right,bottom);
   bool grow=target>height||targetWidth>width;
   if(!grow&&Math.Abs(r.Left-pos.Left)<=1&&Math.Abs(r.Top-pos.Top)<=1)return;
   if(h!=OpenOverflow())return;
   if(grow)attempts++;
   SetWindowPos(h,IntPtr.Zero,pos.Left,pos.Top,targetWidth,target,grow?0x4014u:0x4015u);
  }
 }
 public static void ShowPrimary(){
  var bar=Taskbar();
  if(bar!=IntPtr.Zero&&!IsWindowVisible(bar))ShowWindowAsync(bar,8);
 }
 public static IntPtr HidePrimary(){
  var w=Taskbar();
  if(w!=IntPtr.Zero&&IsWindowVisible(w))ShowWindowAsync(w,0);
  return w;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string name,IntPtr value);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr h,string name);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr h,string name);
 // Keep the shell's real bounds, region and accessibility tree intact.
 // A property on this exact HWND also lets AuraGuard undo the change on exit.
 const string TrayAlpha="AuraDesktop.TrayAlpha.v2";
 const int Layered=0x80000;
 [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
 [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h,int index,int value);
 [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h,out uint color,out byte alpha,out uint flags);
 [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint color,byte alpha,uint flags);
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
 public static bool TrayMasked(IntPtr bar){
  uint color,flags;byte alpha;
  return bar!=IntPtr.Zero&&bar==Taskbar()&&GetProp(bar,TrayAlpha)!=IntPtr.Zero&&
   GetLayeredWindowAttributes(bar,out color,out alpha,out flags)&&(flags&2)!=0&&alpha==0;
 }
 public static bool ReleaseTrayMask(IntPtr bar){
  if(bar==IntPtr.Zero||bar!=Taskbar())return false;
  long saved=GetProp(bar,TrayAlpha).ToInt64();
  if(saved==0)return true;
  if(saved==1){
   int style=GetWindowLongW(bar,-20);
   if((style&Layered)!=0){
    SetWindowLongW(bar,-20,style&~Layered);
    if((GetWindowLongW(bar,-20)&Layered)!=0)return false;
   }
  }else{
   uint color,flags;byte alpha;
   if(!GetLayeredWindowAttributes(bar,out color,out alpha,out flags))return false;
   if(alpha==0&&!SetLayeredWindowAttributes(bar,color,(byte)(saved>>8),(uint)(saved&3)))return false;
  }
  RemoveProp(bar,TrayAlpha);return true;
 }
 public static string EnableTrayHost(IntPtr bar){
  if(bar==IntPtr.Zero||bar!=Taskbar()||IsHungAppWindow(bar))return "Проводник недоступен";
  if(!TrayMasked(bar)){
   if(IsWindowVisible(bar)||!ReleaseTrayMask(bar))return "состояние панели изменилось";
   int style=GetWindowLongW(bar,-20);
   uint color=0,flags=0;byte alpha=255;
   bool layered=(style&Layered)!=0;
   if(layered&&!GetLayeredWindowAttributes(bar,out color,out alpha,out flags))return "Проводник не предоставил прозрачность";
   int saved=layered?4|(alpha<<8)|(int)(flags&3):1;
   if(!SetProp(bar,TrayAlpha,new IntPtr(saved)))return "не удалось сохранить состояние панели";
   if(!layered)SetWindowLongW(bar,-20,style|Layered);
   if(!SetLayeredWindowAttributes(bar,color,0,flags|2)||!TrayMasked(bar)){
    ReleaseTrayMask(bar);return "невозможно скрыть фон панели";
   }
  }
  if(!IsWindowVisible(bar)&&!ShowWindowAsync(bar,8)){
   ReleaseTrayMask(bar);return "Проводник не принял запрос";
  }
  return null;
 }
 public static void DisableTrayHost(IntPtr bar){
  if(bar!=IntPtr.Zero&&bar==Taskbar()&&GetProp(bar,TrayAlpha)!=IntPtr.Zero)ShowWindowAsync(bar,0);
 }
 const string Marker="AuraDesktop.SecondaryHidden.v1";
 public static bool IsTaskbarClass(string cls){
  return cls=="Shell_TrayWnd"||cls=="Shell_SecondaryTrayWnd";
 }
 public static bool SecondaryAtBottom(int left,int right,int bottom){
  IntPtr h=IntPtr.Zero;
  uint owner=WindowOwner(Taskbar());
  if(owner==0)return true; // do not claim new space while Explorer restarts
  for(int n=0;n<64;n++){
   h=FindWindowEx(IntPtr.Zero,h,"Shell_SecondaryTrayWnd",null);
   if(h==IntPtr.Zero)break;
   Rect box;
   if(WindowOwner(h)==owner&&IsWindowVisible(h)&&GetWindowRect(h,out box)&&
      box.Left<right&&box.Right>left&&box.Top<bottom-2&&box.Bottom>=bottom-2)return true;
  }
  return false;
 }
 public static string BottomDistance(IntPtr panel,int bottom){
  Rect r;
  return GetWindowRect(panel,out r)?(bottom-r.Bottom)+" пкс":"—";
 }
 public static void Secondary(IntPtr panel,bool hide,System.Collections.Generic.HashSet<IntPtr> known=null){
  IntPtr monitor=MonitorFromWindow(panel,2),h=IntPtr.Zero;
  uint owner=hide?WindowOwner(Taskbar()):0;
  if(hide&&owner==0)return;
  if(hide && (panel==IntPtr.Zero || monitor==IntPtr.Zero))return;
  for(int n=0;n<64;n++){
   h=FindWindowEx(IntPtr.Zero,h,"Shell_SecondaryTrayWnd",null);
   if(h==IntPtr.Zero)break;
   if(panel!=IntPtr.Zero && MonitorFromWindow(h,2)!=monitor)continue;
   if(hide){
    if(WindowOwner(h)!=owner)continue;
    if(known!=null)known.Add(h);
    if(IsWindowVisible(h) && (GetProp(h,Marker)!=IntPtr.Zero || SetProp(h,Marker,new IntPtr(1))))ShowWindowAsync(h,0);
   }else if(RemoveProp(h,Marker)!=IntPtr.Zero)ShowWindow(h,8);
  }
 }
 public static bool Restore(int state,bool wasVisible) {
  var w=Taskbar(); if(w==IntPtr.Zero){Secondary(IntPtr.Zero,false);return false;}
  RestoreOverflowWindows(WindowOwner(w));
  bool unmasked=ReleaseTrayMask(w);
  if(wasVisible) ShowWindow(w,5);
  SetState(state);Secondary(IntPtr.Zero,false);
  return unmasked&&Taskbar()==w&&(State()&1)==(state&1);
 }
 public static bool Register(IntPtr window,uint callback) { var d=Data(window); d.Callback=callback; return SHAppBarMessage(0,ref d)!=UIntPtr.Zero; }
 public static void Remove(IntPtr window) { if(window==IntPtr.Zero) return; var d=Data(window); SHAppBarMessage(1,ref d); }
 // ABM_QUERYPOS can still include the space of a hidden Explorer bar.
 // Reserve only the missing portion when Aura owns the display edge.
 public static int ReserveTop(int bottom,int offered,int height,bool ownEdge){
  return ownEdge?Math.Min(offered-1,bottom-height):offered-height;
 }
 public static Rect ReserveSecondary(IntPtr window,int left,int top,int right,int bottom,int height,bool ownEdge=false){
  var d=Data(window);d.Edge=3;
  d.Bounds=new Rect{Left=left,Top=bottom-height,Right=right,Bottom=bottom};
  if(SHAppBarMessage(2,ref d)==UIntPtr.Zero || d.Bounds.Bottom>bottom || d.Bounds.Bottom-height<top || d.Bounds.Right<=left || d.Bounds.Left>=right)return new Rect();
  d.Bounds.Top=ReserveTop(bottom,d.Bounds.Bottom,height,ownEdge);
  if(SHAppBarMessage(3,ref d)==UIntPtr.Zero)return new Rect();
  return d.Bounds;
 }
 public static Rect Position(IntPtr window,int height) {
  int width=GetSystemMetrics(0),bottom=GetSystemMetrics(1);
  var r=ReserveSecondary(window,0,0,width,bottom,height);
  if(r.Left<0 || r.Right>width || r.Right<=r.Left || r.Top<0 || r.Bottom>bottom || r.Bottom-r.Top!=height)
   return new Rect();
  return r;
 }
}
