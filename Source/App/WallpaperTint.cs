using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Controls;

internal sealed partial class Aura {
 sealed class WallTone {
  internal string source;
  internal Color color;
  internal bool Bright{get{return color.R*.299+color.G*.587+color.B*.114>145;}}
 }
 sealed partial class Bar {
  internal WallTone tone;
  internal string wallStatus;
 }
 TextBlock wallInfo;
 bool samplingWall,repeatWall;
 void WallStatus(){
  if(wallInfo==null||settings==null||page!=0)return;
  var b=bars.Find(x=>x.key==screen);
  wallInfo.Text=!C.Rule("Adaptive")?"Для каждого монитора используется свой оттенок.":samplingWall?"Определяю цвет обоев…":
   b==null||b.wallStatus==null?"Ожидание обоев":b.wallStatus;
 }
 async void UpdateWall(){
  if(ending||checking)return;
  if(!C.Rule("Adaptive")){
   foreach(var b in bars){b.tone=null;b.wallStatus=null;b.PaintBackground();}
   WallStatus();return;
  }
  if(samplingWall){repeatWall=true;return;}
  if(bars.Count==0)return;
  samplingWall=true;WallStatus();
  var screens=bars.Select(b=>b.d).ToArray();
  try{
   var result=await Task.Run(()=>WallpaperSampler.Read(screens));
   if(ending||!C.Rule("Adaptive"))return;
   foreach(var b in bars){
    WallTone tone;
    if(!result.TryGetValue(b.d.Name,out tone))continue;
    if(tone!=null){
     b.tone=tone;b.wallStatus=tone.source+"  ·  "+ColorTranslator.ToHtml(tone.color);
    }else b.wallStatus="Кадр недоступен. Открой рабочий стол и обнови цвет.";
    b.PaintBackground();
   }
  }catch(Exception e){Log(e);}
  finally{
   samplingWall=false;WallStatus();
   if(!ending&&C.Rule("Adaptive")){
    bool retry=repeatWall;repeatWall=false;
    Defer("Оттенок обоев",retry?250:C.On("Economy",false)?60000:20000,RefreshWall,true);
   }
  }
 }
 void RefreshWall(){
  if(!C.Rule("Adaptive"))return;
  if((game||idleSavings)&&!SettingsVisible){Defer("Оттенок обоев",20000,RefreshWall,true);return;}
  UpdateWall();
 }
 static class WallpaperSampler {
  delegate bool Visit(IntPtr hwnd,IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumWindows(Visit cb,IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr root,Visit cb,IntPtr data);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
  [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int type);
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
  [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
  [StructLayout(LayoutKind.Sequential)] struct Bounds{public int left,top,right,bottom;}
  static bool Desktop(IntPtr h){
   string c=AuraNative.WindowClass(h);return c=="WorkerW"||c=="Progman";
  }
  static string Engine(IntPtr h){
   var name=Path.GetFileNameWithoutExtension(AuraNative.ProcessPath(h)).ToLowerInvariant();
   if(name=="wallpaper32"||name=="wallpaper64"||name=="wallpaper_engine")return "Wallpaper Engine";
   if(name.StartsWith("lively."))return "Lively Wallpaper";
   return null;
  }
  // Sample only points belonging to the desktop, never a foreground app.
  static WallTone Visible(Rectangle area,IntPtr live,string name){
   var dc=GetDC(IntPtr.Zero);if(dc==IntPtr.Zero)return null;
   try{
    var pixels=new List<Color>();
    for(int y=0;y<8;y++)for(int x=0;x<12;x++){
     var p=new Point(area.Left+(2*x+1)*area.Width/24,area.Top+(2*y+1)*area.Height/16);
     var h=WindowFromPoint(p);
     if(h==IntPtr.Zero||h!=live&&!Desktop(GetAncestor(h,2)))continue;
     uint v=GetPixel(dc,p.X,p.Y);
     if(v!=uint.MaxValue)pixels.Add(Color.FromArgb((int)(v&255),(int)((v>>8)&255),(int)((v>>16)&255)));
    }
    return pixels.Count<24?null:Average(pixels,name);
   }finally{ReleaseDC(IntPtr.Zero,dc);}
  }
  static WallTone Average(List<Color> pixels,string name){
   int r=0,g=0,b=0,total=0;
   foreach(var c in pixels){
    int w=1+(Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B)))/32;
    r+=w*c.R;g+=w*c.G;b+=w*c.B;total+=w;
   }
   return new WallTone{source=name,color=Color.FromArgb(r/total,g/total,b/total)};
  }
  internal static WallTone Sample(Bitmap bitmap,Rectangle area,string name){
   var colors=new List<Color>();
   for(int y=0;y<12;y++)for(int x=0;x<20;x++)
    colors.Add(bitmap.GetPixel(area.Left+(2*x+1)*area.Width/40,area.Top+(2*y+1)*area.Height/24));
   return Average(colors,name);
  }
  static WallTone ReadScreen(Rectangle area,List<IntPtr> windows){
   foreach(var h in windows){
    Bounds r;
    if(!IsWindowVisible(h)||!GetWindowRect(h,out r))continue;
    var bounds=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
    var crop=Rectangle.Intersect(bounds,area);
    if(crop.Width<area.Width*.9||crop.Height<area.Height*.9)continue;
    string name=Engine(h);if(name==null)continue;
    var visible=Visible(area,h,name);
    if(visible!=null)return visible;
    // GPU wallpaper windows may reject PrintWindow. Never substitute the static file then.
    if(IsHungAppWindow(h)||(long)bounds.Width*bounds.Height>12000000)return null;
    using(var bitmap=new Bitmap(bounds.Width,bounds.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
     using(var g=Graphics.FromImage(bitmap)){
      var dc=g.GetHdc();
      try{if(!PrintWindow(h,dc,2))return null;}finally{g.ReleaseHdc(dc);}
     }
     crop.Offset(-bounds.X,-bounds.Y);
     var tone=Sample(bitmap,crop,name);
     return tone.color.R+tone.color.G+tone.color.B<4?null:tone;
    }
   }
   var desktop=Visible(area,IntPtr.Zero,"Рабочий стол");
   if(desktop!=null)return desktop;
   // An engine may be starting or temporarily suspend its render window.
   foreach(var exe in new[]{"wallpaper32","wallpaper64","wallpaper_engine"}){
    var processes=System.Diagnostics.Process.GetProcessesByName(exe);
    foreach(var proc in processes)proc.Dispose();
    if(processes.Length!=0)return null;
   }
   string file=Wallpaper;
   if(!File.Exists(file))return null;
   using(var stream=File.OpenRead(file)){
    var pic=new System.Windows.Media.Imaging.BitmapImage();
    pic.BeginInit();pic.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
    pic.DecodePixelWidth=32;pic.StreamSource=stream;pic.EndInit();
    var rgb=new System.Windows.Media.Imaging.FormatConvertedBitmap(pic,System.Windows.Media.PixelFormats.Bgr32,null,0);
    var bytes=new byte[rgb.PixelWidth*rgb.PixelHeight*4];rgb.CopyPixels(bytes,rgb.PixelWidth*4,0);
    var colors=new List<Color>();
    for(int n=0;n<bytes.Length;n+=4)colors.Add(Color.FromArgb(bytes[n+2],bytes[n+1],bytes[n]));
    return Average(colors,"Обои Windows");
   }
  }
  internal static Dictionary<string,WallTone> Read(AuraDesk.Display[] screens){
   var windows=new List<IntPtr>();
   EnumWindows((root,data)=>{
    if(Desktop(root))EnumChildWindows(root,(h,unused)=>{windows.Add(h);return true;},IntPtr.Zero);
    else if(IsWindowVisible(root))windows.Add(root);
    return true;
   },IntPtr.Zero);
   var result=new Dictionary<string,WallTone>();
   foreach(var d in screens){
    try{result[d.Name]=ReadScreen(Rectangle.FromLTRB(d.Left,d.Top,d.Right,d.Bottom),windows);}
    catch{result[d.Name]=null;}
   }
   return result;
  }
 }
}
