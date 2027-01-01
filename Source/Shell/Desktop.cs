using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Net.NetworkInformation;
using System.Collections.Generic;

public static class AuraDesk {
 [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
 public static bool QuietMode(){bool presenting;return QuietMode(out presenting);}
 public static bool QuietMode(out bool presenting){
  int state;
  if(SHQueryUserNotificationState(out state)!=0)state=0;
  presenting=state==4; // QUNS_PRESENTATION_MODE
  return state==2||state==3||presenting;
 }
 [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
 [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h,int index,int value);
 public static void PanelStyle(IntPtr h){
  // A click on a taskbar should not make it the keyboard input target.
  // Independently hosted flyouts and Settings can still activate normally.
  const int WS_EX_NOACTIVATE=0x08000000,WS_EX_TOOLWINDOW=0x80,WS_EX_APPWINDOW=0x40000;
  SetWindowLongW(h,-20,(GetWindowLongW(h,-20)|WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW)&~WS_EX_APPWINDOW);
 }
 public static void PassiveToast(IntPtr h){
  SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x08000000|0x80|0x20);
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
 public static void SettingsFrame(IntPtr h){
  int dark=1,none=-2; // DWMWA_COLOR_NONE on Windows 11
  DwmSetWindowAttribute(h,20,ref dark,4);
  DwmSetWindowAttribute(h,34,ref none,4);
 }
 public static void RoundPreview(IntPtr h){int mode=2;DwmSetWindowAttribute(h,33,ref mode,4);}
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 public static bool RouteStart(IntPtr menu,IntPtr panel){
  Rect r,bar;
  if(!GetWindowRect(menu,out r) || !GetWindowRect(panel,out bar))return false;
  IntPtr target=MonitorFromWindow(panel,0),source=MonitorFromWindow(menu,0);
  if(target==IntPtr.Zero || source==IntPtr.Zero || source==target)return false;
  var dst=new MonitorInfo();dst.size=Marshal.SizeOf(typeof(MonitorInfo));
  var src=new MonitorInfo();src.size=dst.size;
  if(!GetMonitorInfo(target,ref dst) || !GetMonitorInfo(source,ref src))return false;
  int w=r.r-r.l,h=r.b-r.t;
  if(w<150 || h<150)return false;
  Rect a=src.work,b=dst.work;
  int space=a.r-a.l-w,available=Math.Max(0,b.r-b.l-w);
  int x=b.l+(space<=0 ? available/2 : (int)Math.Round(available*Math.Max(0,Math.Min(1,(r.l-a.l)/(double)space))));
  int gap=Math.Max(0,Math.Min(32,a.b-r.b));
  int y=Math.Max(b.t,Math.Min(bar.t,b.b)-gap-h);
  return SetWindowPos(menu,IntPtr.Zero,x,y,0,0,0x4015);
 }
 // Clamp the actual HWND in device pixels. Monitor origin may be negative.
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
 [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int size;public Rect bounds,work;public uint flags; }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
 public static int Fit(int desired,int size,int start,int end){
  return Math.Max(start,Math.Min(desired,end-size));
 }
 // All edges are physical desktop coordinates, including negative origins.
 public static double CenterOffset(int top,int bottom,int frame,int edge,int plate,double dpi,int trim){
  int room=Math.Max(0,(bottom-top-plate)/2);
  double delta=((frame-top)+(edge-bottom))/2.0;
  if(Math.Abs(frame-top)>24*dpi || Math.Abs(edge-bottom)>16*dpi)delta=0;
  return Math.Max(-room,Math.Min(room,Math.Round(delta+trim*dpi)))/dpi;
 }
 public static bool FillsWork(int l,int t,int r,int b,int left,int top,int right,int bottom,int tolerance){
  return Math.Abs(l-left)<=tolerance && Math.Abs(r-right)<=tolerance &&
   Math.Abs(t-top)<=tolerance && Math.Abs(b-bottom)<=tolerance;
 }
 public static double PanelAlignment(IntPtr panel,uint pid,double dpi,int header,int plate,int trim){
  var info=new MonitorInfo();info.size=Marshal.SizeOf(typeof(MonitorInfo));
  IntPtr monitor=MonitorFromWindow(panel,0);
  Rect bar;
  if(monitor==IntPtr.Zero || !GetMonitorInfo(monitor,ref info) || !GetWindowRect(panel,out bar) ||
     bar.b-bar.t<=header || dpi<=0)return double.NaN;
  int start=bar.t+header;
  var area=info.work;
  int tolerance=(int)Math.Ceiling(12*dpi);
  double result=double.NaN;
  var name=new System.Text.StringBuilder(128);
  // Inspect the visible band even when focus is on Aura or the other monitor.
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   if(!IsWindowVisible(h) || IsIconic(h) || Owner(h)==pid || (GetWindowLongW(h,-20)&0x08000080)!=0)return true;
   Rect box,visible;
   if(!GetWindowRect(h,out box) || box.l>area.l+tolerance || box.r<area.r-tolerance ||
      box.t>area.t+tolerance || box.b<start-2*tolerance || MonitorFromWindow(h,0)!=monitor)return true;
   name.Length=0;GetClassName(h,name,name.Capacity);
   switch(name.ToString()){
    case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
    case "Windows.UI.Core.CoreWindow":case "Windows.UI.Composition.DesktopWindowContentBridge":return true;
   }
   int cloaked;
   if(ReadCloaked(h,14,out cloaked,4)==0 && cloaked!=0)return true;
   bool measured=DwmGetWindowAttribute(h,9,out visible,16)==0 && visible.r>visible.l && visible.b>visible.t;
   if(measured)box=visible;
   if(!IsZoomed(h) && !FillsWork(box.l,box.t,box.r,box.b,area.l,area.t,area.r,start,tolerance))return true;
   result=CenterOffset(start,bar.b,measured?box.b:start,info.bounds.b,plate,dpi,trim);
   return false;
  },IntPtr.Zero);
  return result;
 }
 public static bool Maximized(IntPtr h){return IsZoomed(h);}
 // A normal foreground window takes priority over a maximized window behind it.
 // Null means the window is not a suitable source for this display.
 static bool? WindowShape(IntPtr window,IntPtr monitor,MonitorInfo info,int tolerance){
  if(window==IntPtr.Zero||!IsWindowVisible(window)||IsIconic(window)||
     MonitorFromWindow(window,0)!=monitor||(GetWindowLongW(window,-20)&0x080000A0)!=0)return null;
  var name=new System.Text.StringBuilder(128);GetClassName(window,name,128);
  switch(name.ToString()){
   case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
   case "Windows.UI.Composition.DesktopWindowContentBridge":case "XamlExplorerHostIslandWindow":
   case "tooltips_class32":case "#32768":case "TaskListThumbnailWnd":return null;
  }
  int cloaked;
  if(ReadCloaked(window,14,out cloaked,4)==0&&cloaked!=0)return null;
  if(IsZoomed(window))return true;
  Rect r;
  if((DwmGetWindowAttribute(window,9,out r,16)!=0||r.r<=r.l||r.b<=r.t)&&!GetWindowRect(window,out r))return null;
  var area=info.work;var bounds=info.bounds;
  if(FillsWork(r.l,r.t,r.r,r.b,area.l,area.t,area.r,area.b,tolerance)||
     FillsWork(r.l,r.t,r.r,r.b,bounds.l,bounds.t,bounds.r,bounds.b,tolerance))return true;
  if(r.r-r.l<120||r.b-r.t<80||GetWindow(window,4)!=IntPtr.Zero)return null;
  return false;
 }
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window,uint command);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(ClientPoint point,uint flags);
 internal static bool SolidPanel(Display display,IntPtr foreground,uint pid,int tolerance,ref IntPtr recent){
  // Use the display assigned to this bar, even while its HWND is hidden or moving.
  var monitor=MonitorFromPoint(new ClientPoint{x=display.Left+(display.Right-display.Left)/2,
    y=display.Top+(display.Bottom-display.Top)/2},0);
  var info=new MonitorInfo();info.size=Marshal.SizeOf(typeof(MonitorInfo));
  if(monitor==IntPtr.Zero||!GetMonitorInfo(monitor,ref info))return false;
  bool? solid=WindowShape(foreground,monitor,info,tolerance);
  if(solid.HasValue){recent=foreground;return solid.Value;}
  // Keep the last active app on this display while the other one has focus.
  // Recheck its current bounds, visibility and monitor on every refresh.
  if(recent!=IntPtr.Zero&&recent!=foreground){
   solid=WindowShape(recent,monitor,info,tolerance);
   if(solid.HasValue)return solid.Value;
  }
  recent=IntPtr.Zero;
  EnumWindows(delegate(IntPtr window,IntPtr unused){
   if(window==foreground||Owner(window)==pid||!IsWindowVisible(window)||IsIconic(window))return true;
   solid=WindowShape(window,monitor,info,tolerance);
   // Floating always-on-top controls must not mask a maximized app below them.
   if(solid==false&&(GetWindowLongW(window,-20)&8)!=0)solid=null;
   return !solid.HasValue;
  },IntPtr.Zero);
  return solid==true;
 }
 public static int MapAxis(int value,int start,int span,int size,int target,int targetSpan){
  int room=Math.Max(0,targetSpan-size);
  double fraction=span>size ? Math.Max(0,Math.Min(1,(value-start)/(double)(span-size))) : 0.5;
  return target+(int)Math.Round(room*fraction);
 }
 public static bool MoveApplication(IntPtr h,int left,int top,int width,int height){
  Rect r;var src=new MonitorInfo();src.size=Marshal.SizeOf(typeof(MonitorInfo));
  if(width<=0 || height<=0 || IsIconic(h) || IsZoomed(h) || !GetWindowRect(h,out r) ||
     !GetMonitorInfo(MonitorFromWindow(h,2),ref src))return false;
  int w=r.r-r.l,b=r.b-r.t;
  if(w<=0 || b<=0)return false;
  int x=MapAxis(r.l,src.work.l,src.work.r-src.work.l,w,left,width);
  int y=MapAxis(r.t,src.work.t,src.work.b-src.work.t,b,top,height);
  // Asynchronous, no activation, no Z order change.
  return SetWindowPos(h,IntPtr.Zero,x,y,Math.Min(width,w),Math.Min(height,b),0x4014);
 }
 public static void ConstrainCard(IntPtr panel,IntPtr popup){
  if(panel==IntPtr.Zero || popup==IntPtr.Zero)return;
  var info=new MonitorInfo();info.size=Marshal.SizeOf(typeof(MonitorInfo));
  Rect box;
  if(!GetMonitorInfo(MonitorFromWindow(panel,2),ref info) || !GetWindowRect(popup,out box))return;
  int x=Fit(box.l,box.r-box.l,info.work.l,info.work.r);
  int y=Fit(box.t,box.b-box.t,info.work.t,info.work.b);
  if(x!=box.l || y!=box.t)SetWindowPos(popup,IntPtr.Zero,x,y,0,0,0x15);
 }
 // Fresh monitor geometry, including displays attached after Explorer starts.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 public struct Display {
  public int Size,Left,Top,Right,Bottom,WorkLeft,WorkTop,WorkRight,WorkBottom,Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
 }
 delegate bool DisplayCallback(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr context);
 [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,DisplayCallback callback,IntPtr context);
 [DllImport("user32.dll",EntryPoint="GetMonitorInfoW",ExactSpelling=true)] static extern bool ReadDisplay(IntPtr monitor,ref Display display);
 public static Display[] Displays(){
  var list=new List<Display>();
  bool ok=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr context){
   Display d=new Display();d.Size=Marshal.SizeOf(typeof(Display));
   if(!ReadDisplay(monitor,ref d))return false;
   list.Add(d);return true;
  },IntPtr.Zero);
  return ok ? list.ToArray() : new Display[0];
 }
 // Refresh z-order even when position and size have not changed. Do not
 // activate the preview or move the owner in front of other windows.
 public static bool RaisePreview(IntPtr h,int x,int y,int width,int height){
  return SetWindowPos(h,new IntPtr(-1),x,y,width,height,0x0210);
 }
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(ClientPoint point);
 // Positive = all sampled points belong to this particular preview.
 // Zero = inconclusive. Negative = Start intercepts the preview.
 public static int PreviewLayer(IntPtr preview,IntPtr menu,Func<IntPtr,IntPtr> root){
  Rect r;
  if(preview==IntPtr.Zero||menu==IntPtr.Zero||!GetWindowRect(preview,out r)||r.r-r.l<32||r.b-r.t<32)return 0;
  int pad=Math.Max(8,Math.Min(18,(r.r-r.l)/20));
  int[] xs={(r.l+r.r)/2,r.l+pad,r.r-pad-1};
  int[] ys={(r.t+r.b)/2,r.t+pad,r.b-pad-1};
  int hits=0;
  foreach(int y in ys)foreach(int x in xs){
   var hit=WindowFromPoint(new ClientPoint{x=x,y=y});
   if(hit==IntPtr.Zero)continue;
   var top=root(hit);
   if(top==menu)return -1;
   if(top==preview)hits++;
  }
  return hits==9?1:0;
 }
 public static bool Intersects(int x,int y,int width,int height,int l,int t,int r,int b){
  return width>0&&height>0&&l<r&&t<b&&x<r&&x+width>l&&y<b&&y+height>t;
 }
 // Native Start is not necessarily the HWND returned by a mouse hit test.
 // Compare actual screen rectangles, even before the preview has an HWND.
 public static IntPtr StartInWay(IntPtr panel,IntPtr foreground,int x,int y,int width,int height,Func<IntPtr,IntPtr> identify){
  IntPtr monitor=MonitorFromWindow(panel,0),found=IntPtr.Zero;
  if(monitor==IntPtr.Zero)return found;
  Func<IntPtr,bool> overlaps=h=>{
   Rect r;
   return h!=IntPtr.Zero&&IsWindowVisible(h)&&!IsIconic(h)&&GetWindowRect(h,out r)&&
    Intersects(x,y,width,height,r.l,r.t,r.r,r.b)&&MonitorFromWindow(h,0)==monitor;
  };
  if(overlaps(foreground)){
   var menu=identify(foreground);
   if(menu!=IntPtr.Zero&&overlaps(menu))return menu;
  }
  var name=new System.Text.StringBuilder(128);
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   if(h==foreground||h==panel||!IsWindowVisible(h))return true;
   name.Length=0;
   if(GetClassName(h,name,name.Capacity)==0)return true;
   switch(name.ToString()){
    case "Windows.UI.Core.CoreWindow":case "Windows.UI.Composition.DesktopWindowContentBridge":
    case "WinUIDesktopWin32WindowClass":case "XamlExplorerHostIslandWindow":break;
    default:return true;
   }
   if(!overlaps(h))return true;
   var menu=identify(h);
   if(menu==IntPtr.Zero||!overlaps(menu))return true;
   found=menu;return false;
  },IntPtr.Zero);
  return found;
 }
 // A Start host can include a transparent full-monitor margin, or have
 // several visible surfaces. Probe real hit targets only after obstruction.
 public static bool StartSpace(IntPtr menu,int x,int y,int width,int height,
     int left,int top,int right,int bottom,int pad,out int px,out int py,out double scale){
  uint pid=Owner(menu);
  Func<int,int,bool> blocked=(tx,ty)=>{
   var h=WindowFromPoint(new ClientPoint{x=tx,y=ty});
   return h==menu||h==IntPtr.Zero||pid!=0&&Owner(h)==pid;
  };
  return PreviewSpace(x,y,width,height,left,top,right,bottom,pad,blocked,out px,out py,out scale);
 }
 public static bool PreviewSpace(int x,int y,int width,int height,int left,int top,int right,int bottom,
     int pad,Func<int,int,bool> blocked,out int px,out int py,out double scale){
  px=x;py=y;scale=1;
  if(width<=0||height<=0||right<=left||bottom<=top||pad<0)return false;
  // The last row of the card always clears the taskbar. Prefer full-sized
  // views. Search from the monitor edges towards the natural anchor.
  foreach(int pct in new[]{100,85,70,60}){
   int w=(int)Math.Ceiling(width*pct/100.0)+2,h=(int)Math.Ceiling(height*pct/100.0)+2;
   int l=left+pad,r=right-pad-w,t=top+pad,b=Math.Min(y+height,bottom-pad)-h;
   if(r<l||b<t)continue;
   int ax=Fit(x+(width-w)/2,w,l,right-pad);
   int bestX=0,bestY=0,best=int.MaxValue;
   Func<int,int,bool> clear=(cx,cy)=>{
    int x0=cx-pad+1,x1=cx+w+pad-2,midX=cx+w/2;
    int y0=cy-pad+1,y1=cy+h+pad-2,midY=cy+h/2;
    return !blocked(midX,midY)&&!blocked(x0,midY)&&!blocked(x1,midY)&&
           !blocked(midX,y0)&&!blocked(midX,y1)&&!blocked(x0,y0)&&!blocked(x1,y0)&&
           !blocked(x0,y1)&&!blocked(x1,y1);
   };
   for(int side=0;side<3;side++){
    int dx=side==0?-1:side==1?1:0,dy=side==2?-1:0;
    int hi=side==0?ax-l:side==1?r-ax:b-t,lo=0;
    if(!clear(ax+dx*hi,b+dy*hi))continue;
    for(int step=0;hi>lo&&step<12;step++){
     int mid=(lo+hi)/2;
     if(clear(ax+dx*mid,b+dy*mid))hi=mid;else lo=mid+1;
    }
    if(hi<best){best=hi;bestX=ax+dx*hi;bestY=b+dy*hi;}
   }
   if(best==int.MaxValue)continue;
   px=bestX;py=bestY;scale=pct/100.0;return true;
  }
  return false;
 }
 // Read the final physical bounds after WPF / Explorer have finished placement.
 public static bool RepairEdge(IntPtr h,int left,int right,int bottom,int height){
  Rect r;
  if(!GetWindowRect(h,out r))return false;
  if(r.l==left&&r.r==right&&r.b==bottom&&r.t==bottom-height)return false;
  // Leave flyout stacking and keyboard focus unchanged.
  return SetWindowPos(h,IntPtr.Zero,left,bottom-height,right-left,height,0x214);
 }
 public static int PanelTop(int monitorBottom,int reservedBottom,int size,bool ownEdge){
  return (ownEdge?monitorBottom:reservedBottom)-size;
 }
 public static bool Place(IntPtr h,int x,int y,int w,int height){
  Rect r;
  if((GetWindowLongW(h,-20)&8)!=0 && GetWindowRect(h,out r) && r.l==x && r.t==y && r.r==x+w && r.b==y+height)return true;
  return SetWindowPos(h,new IntPtr(-1),x,y,w,height,0x10);
 }
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int l,t,r,b;}
 [StructLayout(LayoutKind.Sequential)] struct Size {public int w,h;}
 [StructLayout(LayoutKind.Sequential)] struct Props {
  public uint flags; public Rect destination,source; public byte opacity;
  [MarshalAs(UnmanagedType.Bool)] public bool visible;
  [MarshalAs(UnmanagedType.Bool)] public bool client;
 }
 [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumb);
 [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out Size size);
 [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Props props);
 [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out Rect bounds);
 [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
 [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
 [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr window,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 public static uint Owner(IntPtr window){uint pid;GetWindowThreadProcessId(window,out pid);return pid;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 static IntPtr cachedIconList;
 static uint desktopPid;
 // Only use Explorer's desktop view, never a regular folder or a wallpaper window.
 static IntPtr FindIconView(uint pid){
  cachedIconList=IntPtr.Zero;
  if(pid==0)return IntPtr.Zero;
  foreach(string cls in new[]{"Progman","WorkerW"}){
   IntPtr host=IntPtr.Zero;
   for(int i=0;i<128;i++){
    host=FindWindowEx(IntPtr.Zero,host,cls,null);
    if(host==IntPtr.Zero)break;
    if(Owner(host)!=pid)continue;
    IntPtr view=FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null);
    if(view==IntPtr.Zero || Owner(view)!=pid)continue;
    IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
    if(list==IntPtr.Zero || Owner(list)!=pid)continue;
    cachedIconList=list;desktopPid=pid;
    return view;
   }
  }
  return IntPtr.Zero;
 }
 // UI thread only. -1 indicates a missing shell, 0 hidden, 1 visible.
 public static int DesktopIconState(){
  uint pid=Owner(GetShellWindow());
  if(pid==0)return -1;
  if(cachedIconList==IntPtr.Zero || desktopPid!=pid || Owner(cachedIconList)!=pid){
   if(FindIconView(pid)==IntPtr.Zero)return -1;
  }
  return (GetWindowLongW(cachedIconList,-16)&0x10000000)!=0?1:0;
 }
 public static bool ToggleDesktopIcons(){
  uint pid=Owner(GetShellWindow());
  IntPtr view=FindIconView(pid);
  // WM_COMMAND, Explorer's View > Show desktop icons. Post once, never retry a toggle.
  return view!=IntPtr.Zero && Owner(view)==pid && PostMessageW(view,0x111,new IntPtr(0x7402),IntPtr.Zero);
 }
 public static bool CloseWindow(IntPtr window,uint pid){
  return pid!=0 && Owner(window)==pid && PostMessageW(window,0x10,IntPtr.Zero,IntPtr.Zero);
 }
 public static IntPtr RegisterPreview(IntPtr dest,IntPtr src){
  IntPtr id;
  return DwmRegisterThumbnail(dest,src,out id)==0 ? id : IntPtr.Zero;
 }
 public static bool LookBounds(IntPtr source,IntPtr thumb,int l,int t,int r,int b,out int x,out int y,out int width,out int height){
  x=y=width=height=0;
  Size size;
  if(thumb==IntPtr.Zero||DwmQueryThumbnailSourceSize(thumb,out size)!=0||size.w<1||size.h<1)return false;
  double scale=Math.Min(1,Math.Min((double)(r-l)/size.w,(double)(b-t)/size.h));
  width=(int)Math.Round(size.w*scale);height=(int)Math.Round(size.h*scale);
  Rect original;
  if(!IsIconic(source)&&GetWindowRect(source,out original)&&original.r>l&&original.l<r&&original.b>t&&original.t<b){
   x=Fit(original.l,width,l,r);y=Fit(original.t,height,t,b);
  }else{x=l+(r-l-width)/2;y=t+(b-t-height)/2;}
  return width>0&&height>0;
 }
 public static double PreviewRatio(IntPtr id){
  Size s;
  if(id!=IntPtr.Zero && DwmQueryThumbnailSourceSize(id,out s)==0 && s.w>0 && s.h>0)
   return (double)s.w/s.h;
  return 16.0/9;
 }
 public static bool ShowPreview(IntPtr id,int x,int y,int w,int h){
  if(id==IntPtr.Zero||w<1||h<1)return false;
  Size s;
  if(DwmQueryThumbnailSourceSize(id,out s)==0 && s.w>0 && s.h>0){
   double scale=Math.Min((double)w/s.w,(double)h/s.h);
   int a=Math.Max(1,(int)Math.Round(s.w*scale)),b=Math.Max(1,(int)Math.Round(s.h*scale));
   x+=(w-a)/2;y+=(h-b)/2;
   Props p=new Props{flags=13,visible=true,opacity=255,destination=new Rect{l=x,t=y,r=x+a,b=y+b}};
   return DwmUpdateThumbnailProperties(id,ref p)==0;
  }
  return false;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int length);
 [StructLayout(LayoutKind.Sequential)] struct ClientPoint { public int x,y; }
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rect bounds);
 [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref ClientPoint point);
 [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
 // Soft bottom edge. Only observe location changes for the thread being dragged.
 delegate void EdgeEvent(IntPtr hook,uint ev,IntPtr h,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint lo,uint hi,IntPtr dll,EdgeEvent cb,uint pid,uint tid,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out ClientPoint point);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
 [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect frame,int bytes);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 static readonly EdgeEvent edgeCallback=OnEdgeEvent;
 static IntPtr edgeHook,locationHook,moving,dragMonitor;
 static Rect initial;
 static int cursorOrigin,frameBottom,edgeY,edgeScale;
 static bool correcting;
 static readonly Dictionary<IntPtr,int[]> edges=new Dictionary<IntPtr,int[]>();
 public static void ClearEdges(){edges.Clear();}
 public static void AddEdge(IntPtr panel,int top,int dpi){
  IntPtr monitor=MonitorFromWindow(panel,0);
  if(monitor!=IntPtr.Zero)edges[monitor]=new int[]{top,dpi};
 }
 public static bool EnableEdges(bool enabled){
  if(!enabled){
   EndEdgeDrag();
   if(edgeHook!=IntPtr.Zero)UnhookWinEvent(edgeHook);
   edgeHook=IntPtr.Zero;edges.Clear();return true;
  }
  if(edgeHook==IntPtr.Zero)edgeHook=SetWinEventHook(10,11,IntPtr.Zero,edgeCallback,0,0,2);
  return edgeHook!=IntPtr.Zero;
 }
 static void EndEdgeDrag(){
  moving=IntPtr.Zero;dragMonitor=IntPtr.Zero;
  if(locationHook!=IntPtr.Zero)UnhookWinEvent(locationHook);
  locationHook=IntPtr.Zero;
 }
 public static int EdgeDecision(int delta,int dpi){
  if(delta*96 > 18*dpi)return 2; // passed through, do not catch again on this drag
  return delta*96 >= -8*dpi ? 1 : 0;
 }
 static void BeginEdgeRegion(IntPtr mon,Rect r,ClientPoint pt){
  dragMonitor=mon;initial=r;cursorOrigin=pt.y;
  Rect visible;
  frameBottom=(DwmGetWindowAttribute(moving,9,out visible,16)==0 && visible.b>visible.t &&
    Math.Abs(visible.b-r.b)<64) ? visible.b : r.b;
  int[] edge;
  if(!edges.TryGetValue(mon,out edge)){edgeScale=0;return;}
  edgeY=edge[0];edgeScale=edge[1];
  if(frameBottom>edgeY+1)edgeScale=0;
 }
 static void OnEdgeEvent(IntPtr hook,uint ev,IntPtr h,int obj,int child,uint thread,uint time){
  if(correcting || h==IntPtr.Zero || obj!=0 || child!=0)return;
  try{
   bool start=ev==10,finish=ev==11;
   if(start){
    EndEdgeDrag();
    if(edges.Count>0 && (GetWindowLongW(h,-20)&0x80)==0 && IsWindowVisible(h) &&
       (GetWindowLongW(h,-16)&0x00C00000)!=0 && GetAsyncKeyState(GetSystemMetrics(23)!=0?2:1)<0){
     moving=h;
    }else return;
   }else if(h!=moving || (ev==0x800B && hook!=locationHook))return;
   Rect r;ClientPoint pt;
   if(IsZoomed(h) || IsIconic(h) || !GetWindowRect(h,out r) || !GetCursorPos(out pt)){EndEdgeDrag();return;}
   IntPtr mon=MonitorFromWindow(h,2);
   if(start || mon!=dragMonitor){
    BeginEdgeRegion(mon,r,pt);
    if(start){
     uint pid;uint tid=GetWindowThreadProcessId(h,out pid);
     if(tid!=0)locationHook=SetWinEventHook(0x800B,0x800B,IntPtr.Zero,edgeCallback,pid,tid,2);
    }
    return;
   }
   // A resize produces the same start event. Leave all sizing operations alone.
   if(r.r-r.l!=initial.r-initial.l || r.b-r.t!=initial.b-initial.t){EndEdgeDrag();return;}
   int[] edge;
   if(edgeScale==0 || !edges.TryGetValue(mon,out edge) || edge[0]!=edgeY || edge[1]!=edgeScale)return;
   int intended=frameBottom+pt.y-cursorOrigin;
   int action=EdgeDecision(intended-edgeY,edgeScale);
   if(action==2){
    // Release on the same gesture even if Windows kept the last snapped position.
    int actual=r.b-(initial.b-frameBottom);
    if(actual==edgeY && intended-actual<=edgeScale)
     SetWindowPos(h,IntPtr.Zero,r.l,r.t+intended-actual,0,0,0x4015);
    EndEdgeDrag();return;
   }
   int bottom=r.b-(initial.b-frameBottom);
   if(action!=1 || bottom==edgeY || Math.Abs(bottom-edgeY)>Math.Max(40,edgeScale/2))return;
   if(finish && GetAsyncKeyState(27)<0)return;
   if(bottom==frameBottom && r.l==initial.l && r.t==initial.t)return;
   correcting=true;
   try{SetWindowPos(h,IntPtr.Zero,r.l,r.t+edgeY-bottom,0,0,0x4015);}
   finally{correcting=false;}
  }catch{EndEdgeDrag();}
  finally{if(ev==11 && h==moving)EndEdgeDrag();}
 }
 public static bool CoversMonitor(int left,int top,int width,int height,int x,int y,int w,int h){
  return w>0 && h>0 && Math.Abs(left-x)<=1 && Math.Abs(top-y)<=1 && Math.Abs(left+width-x-w)<=1 && Math.Abs(top+height-y-h)<=1;
 }
 delegate bool ScreenWindowProc(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(ScreenWindowProc callback,IntPtr data);
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int ReadCloaked(IntPtr h,int attr,out int value,int bytes);
 // Return -1 for another monitor, 0 for a normal window and 1 for full coverage.
 // Use visible frame edges to ignore the invisible resize border of maximized apps.
 public static int MonitorCoverage(int left,int top,int right,int bottom,int x,int y,int width,int height){
  if(width<=0 || height<=0 || right<=left || bottom<=top)return -1;
  int endX=x+width,endY=y+height;
  int overlapX=Math.Min(right,endX)-Math.Max(left,x);
  int overlapY=Math.Min(bottom,endY)-Math.Max(top,y);
  if(overlapX<Math.Min(64,right-left) || overlapY<Math.Min(48,bottom-top) ||
     2*overlapX<right-left || 2*overlapY<bottom-top)return -1;
  const int gap=3,overscan=16;
  return left>=x-overscan && left<=x+gap && top>=y-overscan && top<=y+gap &&
   right>=endX-gap && right<=endX+overscan && bottom>=endY-gap && bottom<=endY+overscan ? 1 : 0;
 }
 public static IntPtr SecondaryCover(int x,int y,int width,int height,uint auraPid,IntPtr foreground){
  IntPtr cover=IntPtr.Zero;
  var name=new System.Text.StringBuilder(256);
  // Walk in Z order. An ordinary window above a fullscreen app restores the panel.
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   if(!IsWindowVisible(h) || IsIconic(h) || Owner(h)==auraPid)return true;
   int ex=GetWindowLongW(h,-20);
   if((ex & 0x080000A0)!=0 && h!=foreground)return true;
   Rect r,frame;
   if(!GetWindowRect(h,out r) || r.r<=x || r.l>=x+width || r.b<=y || r.t>=y+height)return true;
   name.Length=0;
   if(GetClassName(h,name,name.Capacity)==0)return true;
   switch(name.ToString()){
    case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
    case "Windows.UI.Core.CoreWindow":case "tooltips_class32":case "#32768":
    case "Windows.UI.Composition.DesktopWindowContentBridge":return true;
   }
   int cloaked;
   if(ReadCloaked(h,14,out cloaked,4)==0 && cloaked!=0)return true;
   if(DwmGetWindowAttribute(h,9,out frame,16)==0 && frame.r>frame.l && frame.b>frame.t)r=frame;
   int coverage=MonitorCoverage(r.l,r.t,r.r,r.b,x,y,width,height);
   if(coverage<0)return true;
   if(coverage==0 && h!=foreground && ((ex & 8)!=0 || r.r-r.l<160 || r.b-r.t<100))return true;
   // A maximized window can end only two pixels above an auto-hide strip.
   if(coverage==1&&IsZoomed(h)&&(GetWindowLongW(h,-16)&0x00C00000)==0x00C00000)return false;
   if(coverage==1)cover=h;
   return false;
  },IntPtr.Zero);
  return cover;
 }
 // Fast path for the known covering window. Re-evaluate Z order only on change.
 public static bool StillCovered(IntPtr window,int x,int y,int w,int h,bool frameBased){
  if(!IsWindowVisible(window) || IsIconic(window))return false;
  int cloaked;
  if(ReadCloaked(window,14,out cloaked,4)==0&&cloaked!=0)return false;
  if(!frameBased)return Full(window,x,y,w,h);
  Rect r;
  if((DwmGetWindowAttribute(window,9,out r,16)!=0 || r.r<=r.l || r.b<=r.t) &&
     !GetWindowRect(window,out r))return false;
  return MonitorCoverage(r.l,r.t,r.r,r.b,x,y,w,h)==1;
 }
 public static bool Full(IntPtr window,int x,int y,int w,int h){
  return FullscreenOffset(window,x,y,w,h)==0;
 }
 // 0 = full, positive = a monitor-sized client shifted upwards, -1 = neither.
 // A shifted client still needs an app/owner check before treating it as fullscreen.
 public static int FullscreenOffset(IntPtr window,int x,int y,int w,int h){
  var name=new System.Text.StringBuilder(100);GetClassName(window,name,100);
  switch(name.ToString()){
   case "WorkerW":case "Progman":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":
   case "Windows.UI.Core.CoreWindow":case "Windows.UI.Composition.DesktopWindowContentBridge":return -1;
  }
  if(window==IntPtr.Zero || window==GetShellWindow() || window==GetDesktopWindow() || IsIconic(window)||!IsWindowVisible(window))return -1;
  int cloaked;
  if(ReadCloaked(window,14,out cloaked,4)==0&&cloaked!=0)return -1;
  int caption=GetWindowLongW(window,-16)&0x00C00000;
  if(IsZoomed(window)&&caption==0x00C00000)return -1;
  Rect r;var origin=new ClientPoint();
  if(!GetClientRect(window,out r)||!ClientToScreen(window,ref origin))return -1;
  int width=r.r-r.l,height=r.b-r.t;
  if(CoversMonitor(origin.x,origin.y,width,height,x,y,w,h))return 0;
  // Only borderless clients get the same rounding tolerance as secondary displays.
  if(caption!=0)return -1;
  if(MonitorCoverage(origin.x,origin.y,origin.x+width,origin.y+height,x,y,w,h)==1)return 0;
  if(IsZoomed(window)||(GetWindowLongW(window,-20)&0x08000080)!=0)return -1;
  return ShiftedClient(origin.x,origin.y,width,height,x,y,w,h);
 }
 internal static int ShiftedClient(int left,int top,int width,int height,int x,int y,int w,int h){
  int delta=y-top;
  if(delta<=3||delta>Math.Min(256,h/5)||width!=w||height!=h||left!=x)return -1;
  return delta;
 }
 internal static bool AlignShiftedClient(IntPtr window,uint owner,Display d,int delta,IntPtr foreground){
  // Recheck the live monitor and window after Explorer has recalculated the work area.
  Rect box;var info=new MonitorInfo();info.size=Marshal.SizeOf(typeof(MonitorInfo));
  if(window!=foreground||owner==0||delta<=3||!GetMonitorInfo(MonitorFromWindow(window,0),ref info)||
     info.bounds.l!=d.Left||info.bounds.t!=d.Top||info.bounds.r!=d.Right||info.bounds.b!=d.Bottom||
     FullscreenOffset(window,d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top)!=delta||
     !GetWindowRect(window,out box)||box.l!=d.Left||box.t!=d.Top-delta||
     box.r!=d.Right||box.b!=d.Bottom-delta||Owner(window)!=owner)return false;
  // SWP_ASYNCWINDOWPOS | NOOWNERZORDER | NOACTIVATE | NOZORDER | NOSIZE
  return SetWindowPos(window,IntPtr.Zero,box.l,d.Top,0,0,0x4215);
 }
 [StructLayout(LayoutKind.Sequential)] class Memory {
  public uint size=64,load; public ulong total,free,page,available,virt,unused,extended;
 }
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In,Out] Memory data);
 [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 static long prevIdle,prevTime;
 static int previousSample;
 static readonly Stopwatch clock=Stopwatch.StartNew();
 internal struct Traffic {
  internal long received,sent;
 }
 static Dictionary<string,Traffic> previousTraffic;
 // New adapters already have lifetime counters. Only compare readings from
 // the same adapter across consecutive samples. A reset is not a transfer.
 internal static Traffic NetworkDelta(Dictionary<string,Traffic> previous,Dictionary<string,Traffic> now){
  Traffic result=new Traffic();
  foreach(var pair in now){
   Traffic before;
   if(!previous.TryGetValue(pair.Key,out before))continue;
   result.received+=Math.Max(0,pair.Value.received-before.received);
   result.sent+=Math.Max(0,pair.Value.sent-before.sent);
  }
  return result;
 }
 static volatile string gpu="…";
 static int running;
 static void UpdateGpu(object state){
  try{
   var category=new PerformanceCounterCategory("GPU Engine");
   var counters=new List<PerformanceCounter>();
   try{
    foreach(string name in category.GetInstanceNames()){
     if(!name.EndsWith("engtype_3D",StringComparison.OrdinalIgnoreCase))continue;
     try{var c=new PerformanceCounter("GPU Engine","Utilization Percentage",name,true);c.NextValue();counters.Add(c);}catch{}
    }
    Thread.Sleep(650);double sum=0;
    foreach(var c in counters)try{sum+=c.NextValue();}catch{}
    gpu=counters.Count==0?"—":Math.Min(100,Math.Round(sum))+"%";
   }finally{foreach(var c in counters)c.Dispose();}
  }catch{gpu="—";}finally{Interlocked.Exchange(ref running,0);}
 }
 static string Rate(double n){return n>=1048576?(n/1048576).ToString("0.0")+" МБ/с":(n/1024).ToString("0")+" КБ/с";}
 static volatile string[] latestRates=new string[]{"…","…"};
 static int readingRates;
 static void ReadRates(object state){
  try{
   var current=new Dictionary<string,Traffic>();
   foreach(var n in NetworkInterface.GetAllNetworkInterfaces())try{
    if(n.OperationalStatus!=OperationalStatus.Up || n.NetworkInterfaceType==NetworkInterfaceType.Loopback || n.NetworkInterfaceType==NetworkInterfaceType.Tunnel)continue;
    var d=n.GetIPStatistics();
    current[n.Id]=new Traffic{received=d.BytesReceived,sent=d.BytesSent};
   }catch{}
   double dt=Math.Max(0.01,clock.Elapsed.TotalSeconds);clock.Restart();
   if(previousTraffic==null||dt>5)latestRates=new string[]{"…","…"};
   else{
    var delta=NetworkDelta(previousTraffic,current);
    latestRates=new string[]{Rate(delta.received/dt),Rate(delta.sent/dt)};
   }
   previousTraffic=current;
  }catch{previousTraffic=null;latestRates=new string[]{"—","—"};}
  finally{Interlocked.Exchange(ref readingRates,0);}
 }
 public static string[] Sample(bool measureGpu){
  long idle,k,u;
  int now=Environment.TickCount;
  bool fresh=prevTime!=0&&unchecked((uint)(now-previousSample))<=5000;
  bool valid=GetSystemTimes(out idle,out k,out u);
  long total=k+u;
  string cpu=!valid?"—":!fresh||total<=prevTime?"…":Math.Round(Math.Min(100,Math.Max(0,100.0*(1.0-(double)(idle-prevIdle)/(total-prevTime)))))+"%";
  prevIdle=idle;prevTime=valid?total:0;previousSample=now;
  var m=new Memory();string ram=GlobalMemoryStatusEx(m)?m.load+"%":"—";
  if(Interlocked.CompareExchange(ref readingRates,1,0)==0)ThreadPool.QueueUserWorkItem(ReadRates);
  var rates=latestRates;
  if(measureGpu && Interlocked.CompareExchange(ref running,1,0)==0)ThreadPool.QueueUserWorkItem(UpdateGpu);
  return new string[]{cpu,ram,fresh?gpu:"…",fresh?rates[0]:"…",fresh?rates[1]:"…"};
 }
}

// Each open statistics card has its own sampling interval.
public sealed class AuraUsage {
 readonly Dictionary<int,long> members=new Dictionary<int,long>();
 Dictionary<int,TimeSpan> last=new Dictionary<int,TimeSpan>();
 readonly Stopwatch elapsed=Stopwatch.StartNew();
 readonly int main;
 public int Count {get;private set;}
 // PROCESS_MEMORY_COUNTERS_EX2, Windows 11. Never mix private and total working sets.
 [StructLayout(LayoutKind.Sequential)]
 struct Counters {
  public uint Size,Faults;
  public UIntPtr PeakWorking,Working,PeakPaged,Paged,PeakNonPaged,NonPaged,
                 Pagefile,PeakPagefile,PrivateUsage,PrivateWorking;
  public ulong SharedCommit;
 }
 [DllImport("kernel32.dll",EntryPoint="K32GetProcessMemoryInfo")]
 static extern bool GetProcessMemoryInfo(IntPtr process,ref Counters counters,uint size);
 static long PrivateResident(Process p,out long working){
  working=-1;
  try{
   var c=new Counters{Size=(uint)Marshal.SizeOf(typeof(Counters))};
   if(GetProcessMemoryInfo(p.Handle,ref c,c.Size)){
    working=(long)c.Working.ToUInt64();
    long value=(long)c.PrivateWorking.ToUInt64();
    if(value>0 && value<=(long)c.Working.ToUInt64())return value;
   }
  }catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
  return -1;
 }
 public long PrivateBytes {get;private set;}
 public long MainPrivateBytes {get;private set;}
 public long MainBytes {get;private set;}
 public long TotalBytes {get;private set;}
 public double Cpu {get;private set;}
 public AuraUsage(){
  using(var p=Process.GetCurrentProcess()){main=p.Id;Include(main,p.StartTime.ToUniversalTime().Ticks);}
  Cpu=-1;
 }
 public void Include(int id,long startTicks){
  if(id>0 && startTicks>0)members[id]=startTicks;
 }
 public AuraUsage NewInterval(){
  var tracker=new AuraUsage();
  foreach(var pair in members)tracker.Include(pair.Key,pair.Value);
  return tracker;
 }
 public bool Complete{get{return Count==members.Count;}}
 public static bool UsePrivate(long total,long mainPrivate,int count,int expected){
  return count==expected&&count>0&&mainPrivate>0&&total>=mainPrivate;
 }
 public bool IsPrivate{get{return UsePrivate(PrivateBytes,MainPrivateBytes,Count,members.Count);}}
 public long DisplayTotal{get{return IsPrivate?PrivateBytes:TotalBytes;}}
 public long DisplayMain{get{return IsPrivate?MainPrivateBytes:MainBytes;}}
 public string Metric{get{return !Complete?"Неполный замер":IsPrivate?"Частная физическая память":"Рабочий набор с общими страницами";}}
 public string Breakdown(){
  if(!Complete)return "Доступны процессы "+Count+" из "+members.Count;
  return String.Format("Панель   {0:F1} МБ",DisplayMain/1048576d)+
   (Count>1?String.Format("   ·   Защита   {0:F1} МБ",(DisplayTotal-DisplayMain)/1048576d):"");
 }
 public static double CpuPercent(double seconds,double duration,int cores){
  return duration<=0||cores<1||seconds<0?-1:Math.Min(100,100*seconds/(duration*cores));
 }
 public bool Sample(){
  var now=new Dictionary<int,TimeSpan>();
  double used=0;long sum=0,ownSum=0;bool complete=true;
  MainBytes=MainPrivateBytes=-1;
  foreach(var pair in members){
   try{
    using(var p=Process.GetProcessById(pair.Key)){
     if(p.StartTime.ToUniversalTime().Ticks!=pair.Value || p.HasExited)continue;
     TimeSpan t=p.TotalProcessorTime,prior;
     long bytes;
     long resident=PrivateResident(p,out bytes);
     if(bytes<=0)bytes=p.WorkingSet64;
     if(last.TryGetValue(pair.Key,out prior))used+=Math.Max(0,(t-prior).TotalSeconds);
     if(resident<0)complete=false;else ownSum+=resident;
     if(pair.Key==main){MainBytes=bytes;MainPrivateBytes=resident;}
     now[pair.Key]=t;sum+=bytes;
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  Count=now.Count;
  TotalBytes=Complete?sum:-1;PrivateBytes=Complete&&complete?ownSum:-1;
  double dt=elapsed.Elapsed.TotalSeconds;
  if(!Complete||last.Count!=members.Count||dt>=0.25){
   Cpu=Complete&&last.Count==members.Count?CpuPercent(used,dt,Environment.ProcessorCount):-1;
   elapsed.Restart();last=now;
  }
  return Complete;
 }
}
