using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
internal sealed partial class Aura {
 static void TrayPhoto(Bar bar,string name){
  bar.w.Opacity=1;bar.w.UpdateLayout();
  var el=bar.E("TrayWrap");
  var pt=el.TranslatePoint(new Point(),bar.w);
  var bmp=new RenderTargetBitmap(2*(int)bar.w.ActualWidth,2*(int)bar.w.ActualHeight,192,192,PixelFormats.Pbgra32);
  bmp.Render(bar.w);
  var rect=new Int32Rect((int)(2*pt.X),Math.Max(0,(int)(2*pt.Y)),(int)(el.ActualWidth*2),(int)(el.ActualHeight*2));
  rect.Height=Math.Min(rect.Height,bmp.PixelHeight-rect.Y);rect.Width=Math.Min(rect.Width,bmp.PixelWidth-rect.X);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,rect)));
  Directory.CreateDirectory("shots");
  using(var output=File.Create("shots/"+name+".png"))enc.Save(output);
  Shot(el,name+"-relative");
  Shot(bar.E("Network"),name+"-button");
 }
 static void Shot(FrameworkElement el,string name){
  el.UpdateLayout();
  int w=(int)Math.Ceiling(el.ActualWidth),h=(int)Math.Ceiling(el.ActualHeight);
  if(w<1||h<1)return;
  var vis=new DrawingVisual();
  using(var dc=vis.RenderOpen()){
   var r=new Rect(0,0,w,h);
   dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(37,44,66)),null,r);
   var brush=new VisualBrush(el){Stretch=Stretch.Fill};
   dc.DrawRectangle(brush,null,r);
  }
  var bmp=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
  bmp.Render(vis);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  Directory.CreateDirectory("shots");
  using(var output=File.Create("shots/"+name+".png"))enc.Save(output);
 }
 void SampleApps(){
  foreach(var pair in new[]{"Блокнот|notepad","Проводник|explorer","Диспетчер задач|taskmgr","Командная строка|cmd","Калькулятор|calc","Ножницы|SnippingTool","Редактор реестра|regedit","Таблица символов|charmap","Панель управления|control","Экранная клавиатура|osk","Подключение к удалённому рабочему столу|mstsc","Терминал PowerShell|WindowsPowerShell\\v1.0\\powershell","Сведения о системе|msinfo32","Монитор ресурсов|resmon","VeloraBar|VeloraBar"}){
   var p=pair.Split('|');var path=Path.Combine(Environment.SystemDirectory,p[1]+".exe");
   if(!File.Exists(path))path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),p[1]+".exe");
   if(p[1]=="VeloraBar")path=Exe;
   if(!File.Exists(path))continue;
   using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(path)){
    if(ico==null)continue;
    launchIcons["launch:"+path]=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   }
   catalog.Add(new Entry{path=path,title=p[0]});
  }
 }
}
