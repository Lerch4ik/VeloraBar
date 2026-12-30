using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 static BitmapSource ReadArtwork(AuraNative.IconResult result,BitmapSizeOptions size){
  if(result.Bitmap!=IntPtr.Zero)return Imaging.CreateBitmapSourceFromHBitmap(result.Bitmap,IntPtr.Zero,Int32Rect.Empty,size);
  if(result.Icon!=IntPtr.Zero)return Imaging.CreateBitmapSourceFromHIcon(result.Icon,Int32Rect.Empty,size);
  return null;
 }

 // The shell can center a legacy icon in a much larger transparent bitmap.
 // Measure before shrinking it, or the useful pixels have already been lost.
 static Int32Rect IconBounds(BitmapSource image){
  int w=image.PixelWidth,h=image.PixelHeight;
  var full=new Int32Rect(0,0,w,h);
  if(w<16||h<16||w>512||h>512)return full;
  if(image.Format!=PixelFormats.Bgra32&&image.Format!=PixelFormats.Pbgra32)
   image=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
  var pixels=new byte[w*h*4];
  image.CopyPixels(pixels,w*4,0);
  int left=w,top=h,right=-1,bottom=-1,count=0;
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   // Ignore faint shadows and the translucent rim of a shell thumbnail.
   if(pixels[(y*w+x)*4+3]<48)continue;
   left=Math.Min(left,x);top=Math.Min(top,y);
   right=Math.Max(right,x);bottom=Math.Max(bottom,y);count++;
  }
  int extent=Math.Max(right-left+1,bottom-top+1);
  // Preserve ordinary icon spacing, full-width logos, empty or noisy bitmaps.
  if(count<16||extent<6||extent*4>Math.Max(w,h)*3)return full;
  int pad=Math.Max(1,extent/24);
  left=Math.Max(0,left-pad);top=Math.Max(0,top-pad);
  right=Math.Min(w-1,right+pad);bottom=Math.Min(h-1,bottom+pad);
  return new Int32Rect(left,top,right-left+1,bottom-top+1);
 }

 // Called once per cache miss on the shell worker. WPF centers the result
 // with Stretch.Uniform at the chosen taskbar size on each monitor.
 internal static BitmapSource TaskbarArtwork(AuraNative.IconResult result){
  return FitTaskbarIcon(ReadArtwork(result,BitmapSizeOptions.FromEmptyOptions()));
 }
 static BitmapSource FitTaskbarIcon(BitmapSource source){
  if(source==null)return null;
  var bounds=IconBounds(source);
  if(bounds.Width!=source.PixelWidth||bounds.Height!=source.PixelHeight)
   source=new CroppedBitmap(source,bounds);
  int edge=Math.Max(source.PixelWidth,source.PixelHeight);
  if(edge>64){
   double scale=64.0/edge;
   var scaled=new TransformedBitmap(source,new ScaleTransform(scale,scale));
   // Detach the cached image from the full-size shell bitmap.
   var compact=new FormatConvertedBitmap(scaled,PixelFormats.Pbgra32,null,0);
   int stride=compact.PixelWidth*4;
   var bytes=new byte[stride*compact.PixelHeight];
   compact.CopyPixels(bytes,stride,0);
   source=BitmapSource.Create(compact.PixelWidth,compact.PixelHeight,96,96,PixelFormats.Pbgra32,null,bytes,stride);
  }
  source.Freeze();
  return source;
 }
}
