using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

internal sealed partial class Aura {
 // The main WPF window is layered and spans the whole monitor. Give DWM
 // a non-layered surface per visible block so the gaps stay transparent.
 sealed class Backdrop : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Margins { public int Left,Right,Top,Bottom; }
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w,int key,ref int value,int bytes);
  [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr w,ref Margins margins);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
  [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr w,IntPtr region,bool redraw);
  [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int w,int h);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
  HwndSource surface;
  Int32Rect last;
  int material,curve;
  internal bool Failed{get;private set;}
  static IntPtr PassThrough(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
   if(message==0x84){handled=true;return new IntPtr(-1);} // HTTRANSPARENT
   if(message==0x21){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
   return IntPtr.Zero;
  }
  internal void Display(IntPtr panel,Int32Rect bounds,int radius,int mode){
   if(Failed)return;
   try{
    if(surface==null){
     var args=new HwndSourceParameters("VeloraBar backdrop",bounds.Width,bounds.Height){
      WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x080000A8,
      PositionX=bounds.X,PositionY=bounds.Y,HwndSourceHook=PassThrough
     };
     surface=new HwndSource(args);
     surface.CompositionTarget.BackgroundColor=Colors.Transparent;
     int dark=1,none=-2,off=1;
     DwmSetWindowAttribute(surface.Handle,20,ref dark,4);
     DwmSetWindowAttribute(surface.Handle,34,ref none,4);
     DwmSetWindowAttribute(surface.Handle,3,ref off,4);
     var margins=new Margins{Left=-1,Right=-1,Top=-1,Bottom=-1};
     if(DwmExtendFrameIntoClientArea(surface.Handle,ref margins)!=0){Fail();return;}
    }
    if(material!=mode){
     int type=mode==1?3:2; // DWMSBT_TRANSIENTWINDOW / DWMSBT_MAINWINDOW
     if(DwmSetWindowAttribute(surface.Handle,38,ref type,4)!=0){Fail();return;}
     material=mode;
    }
    if(last==bounds&&curve==radius)return;
    if(last.Width!=bounds.Width||last.Height!=bounds.Height||curve!=radius){
     var r=CreateRoundRectRgn(0,0,bounds.Width+1,bounds.Height+1,radius*2,radius*2);
     if(r==IntPtr.Zero||SetWindowRgn(surface.Handle,r,false)==0){
      if(r!=IntPtr.Zero)DeleteObject(r);
      Fail();return;
     }
    }
    if(!SetWindowPos(surface.Handle,panel,bounds.X,bounds.Y,bounds.Width,bounds.Height,0x50)){Fail();return;}
    last=bounds;curve=radius;
   }catch(Exception e){Log(e);Fail();}
  }
  void Fail(){Failed=true;Dispose();}
  public void Dispose(){
   if(surface!=null){surface.Dispose();surface=null;}
   last=Int32Rect.Empty;material=0;
  }
 }
 sealed partial class Bar {
  Backdrop[] surfaces;
  static readonly string[] surfaceNames={"Shell","QuickPlate","CenterPlate","TrayPlate"};
  bool layoutWatch,unavailable;
  internal void ResetMaterial(){unavailable=false;ClearBackdrops();}
  bool CanDrawMaterial{get{return look.Material!=0&&!a.checking&&!unavailable&&a.transparencyEnabled&&
   !SystemParameters.HighContrast&&look.N("Strength",65,0,100)>0;}}
  void ClearBackdrops(){
   if(layoutWatch){w.IsVisibleChanged-=BackdropVisibility;w.LayoutUpdated-=BackdropLayout;w.LocationChanged-=BackdropLayout;layoutWatch=false;}
   if(surfaces==null)return;
   foreach(var layer in surfaces)layer.Dispose();
   surfaces=null;
  }
  internal void UpdateBackdrops(){
   if(closed||hidden||tucked||!CanDrawMaterial){
    ClearBackdrops();return;
   }
   if(surfaces==null)surfaces=new[]{new Backdrop(),new Backdrop(),new Backdrop(),new Backdrop()};
   if(!layoutWatch){w.IsVisibleChanged+=BackdropVisibility;w.LayoutUpdated+=BackdropLayout;w.LocationChanged+=BackdropLayout;layoutWatch=true;}
   BackdropLayout(null,null);
  }
  void BackdropVisibility(object sender,DependencyPropertyChangedEventArgs args){
   if(surfaces==null)return;
   if(!w.IsVisible){foreach(var layer in surfaces)layer.Dispose();}
   else BackdropLayout(null,null);
  }
  void BackdropLayout(object sender,EventArgs args){
   if(surfaces==null||closed||!w.IsVisible||!w.IsLoaded)return;
   for(int i=0;i<surfaces.Length;i++){
    var plate=Find<Border>(surfaceNames[i]);
    if((i==0&&Separate)||!plate.IsVisible||plate.Background==null||plate.Background.Opacity<=.004||
       (i==1&&E("QuickWrap").Opacity==0)||(i==3&&E("TrayWrap").Opacity==0)||
       plate.ActualWidth<2||plate.ActualHeight<2){surfaces[i].Dispose();continue;}
    var tl=plate.PointToScreen(new Point());var br=plate.PointToScreen(new Point(plate.ActualWidth,plate.ActualHeight));
    if(i==2){
     var viewport=E("AppScroll");
     tl.X=Math.Max(tl.X,viewport.PointToScreen(new Point()).X);
     br.X=Math.Min(br.X,viewport.PointToScreen(new Point(viewport.ActualWidth,0)).X);
    }
    if(br.X<=tl.X||br.Y<=tl.Y){surfaces[i].Dispose();continue;}
    var bounds=new Int32Rect((int)Math.Round(tl.X),(int)Math.Round(tl.Y),(int)Math.Round(br.X)-(int)Math.Round(tl.X),(int)Math.Round(br.Y)-(int)Math.Round(tl.Y));
    int r=(int)Math.Round(plate.CornerRadius.TopLeft*bounds.Height/plate.ActualHeight);
    surfaces[i].Display(h,bounds,r,look.Material);
    if(surfaces[i].Failed){
     unavailable=true;ClearBackdrops();
     // A rejected DWM attribute must not change the user's opacity setting.
     PaintBackground();return;
    }
   }
  }
  int lastBackdropScene;
  int CurrentBackdropScene(){
   if(!look.On("Dynamic"))return 0;
   if(skin==5)return solidByWindow?2:a.scene=="Desktop"?1:0;
   if(a.scene=="Desktop")return 1;
   return AuraDesk.Maximized(a.active)&&AuraShell.SameScreen(h,a.active)?2:0;
  }
  internal void DynamicChanged(){
   if(CurrentBackdropScene()!=lastBackdropScene)PaintBackground();
  }
  double FillDensity(string id,bool bright){
   double value=c.Density(key,id,a.scene,bright);
   if(CanDrawMaterial)value-=look.N("Strength",65,0,100)*.01*value*(1-value);
   return AutoDensity(value,lastBackdropScene);
  }
 }
 bool transparencyEnabled=SystemTransparency();
 static bool SystemTransparency(){
  try{return !Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1),0);}
  catch{return false;}
 }
 internal static double AutoDensity(double value,int state){
  return state==1?value*(.38+.62*value*value*value):state==2?value+.84*value*(1-value):value;
 }
}
