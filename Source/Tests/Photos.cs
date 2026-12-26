using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
internal sealed partial class Aura {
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
}
