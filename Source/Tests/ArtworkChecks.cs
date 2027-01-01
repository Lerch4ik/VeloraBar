using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices.ComTypes;

internal sealed partial class Aura {
 void CheckTaskbarArtwork(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Значки панели · "+name);};
  Func<int,int,int,int,BitmapSource> sample=(x,y,w,h)=>{
   var bytes=new byte[128*128*4];
   for(int j=0;j<128;j++)for(int i=0;i<128;i++){
    int k=(j*128+i)*4;
    if(i>=x&&i<x+w&&j>=y&&j<y+h){bytes[k+2]=230;bytes[k+3]=255;}
    else if(i==0||j==0||i==127||j==127)bytes[k+3]=25;
   }
   return BitmapSource.Create(128,128,96,96,PixelFormats.Bgra32,null,bytes,512);
  };
  var padded=sample(40,32,48,64);
  check(IconBounds(padded)==new Int32Rect(38,30,52,68),"поля и полупрозрачная рамка");
  var full=new Int32Rect(0,0,128,128);
  check(IconBounds(sample(6,6,116,116))==full&&IconBounds(sample(0,48,128,32))==full&&
   IconBounds(sample(0,0,0,0))==full,"обычный, широкий и пустой значки");
  var offset=FitTaskbarIcon(sample(8,41,32,24));
  check(offset.IsFrozen&&offset.PixelWidth==34&&offset.PixelHeight==26,"центрирование до уменьшения");
  var fit=FitTaskbarIcon(padded);
  check(fit.PixelHeight==64&&Math.Abs((double)fit.PixelWidth/fit.PixelHeight-52.0/68)<.02,"пропорции после уменьшения");
  Console.WriteLine("PASS: taskbar icon padding, faint frame, off-center artwork, transparency and aspect ratio");

  // Test actual shell handles and the worker-to-UI handoff. No programs are launched.
  var sources=new List<string>{Exe};
  string sevenZip=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"7-Zip","7zFM.exe");
  if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"&&File.Exists(sevenZip))sources.Add(sevenZip);
  var preview=new StackPanel{Background=Paint("#191C26")};
  foreach(string path in sources){
   var key="test:"+path;
   AuraNative.QueueIcon(key,path,IntPtr.Zero);
   var timeout=System.Diagnostics.Stopwatch.StartNew();
   AuraNative.IconResult job;
   while((job=AuraNative.NextIcon())==null&&timeout.ElapsedMilliseconds<8000)System.Threading.Thread.Sleep(10);
   using(job)
   using(var old=new AuraNative.IconResult()){
    check(job!=null&&job.Key==key&&job.TaskbarImage!=null&&job.TaskbarImage.IsFrozen,"фоновая загрузка "+path);
    LoadArtwork(old,path,128);
    var before=ReadArtwork(old,BitmapSizeOptions.FromWidthAndHeight(48,48));
    var after=job.TaskbarImage;
    check(before!=null&&after.PixelWidth<=64&&after.PixelHeight<=64,"размер в кэше "+path);
    Console.WriteLine("PASS: "+Path.GetFileName(path)+" taskbar shell icon, bounds "+IconBounds(before)+" -> "+IconBounds(after));
    var row=Child(preview,new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10,4,10,4)});
    Child(row,new TextBlock{Text=Path.GetFileName(path),Width=110,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
    foreach(var item in new[]{before,after}){
     Child(row,new TextBlock{Text=item==before?"1.3.1":"1.3.2",Foreground=Brushes.LightGray,VerticalAlignment=VerticalAlignment.Center});
     var image=Child(row,new Image{Source=item,Stretch=Stretch.Uniform,Width=25,Height=25,Margin=new Thickness(12,10,20,10)});
     if(item==after)RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
    }
   }
  }
  if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
   preview.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
   preview.Arrange(new Rect(preview.DesiredSize));preview.UpdateLayout();
   var picture=new RenderTargetBitmap((int)Math.Ceiling(preview.ActualWidth*3),(int)Math.Ceiling(preview.ActualHeight*3),288,288,PixelFormats.Pbgra32);
   picture.Render(preview);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(picture));
   using(var output=File.Create(Path.Combine(Dir,"task-icons.png")))png.Save(output);
  }
 }
 void CheckArtwork(){
  CheckTaskbarArtwork();
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"velora-art-"+Guid.NewGuid().ToString("N")));
  var probe=new Aura{demo=true,p=new Profile("{}")};
  try{
   var ico=Path.Combine(dir.FullName,"Картинка игры.ico");
   using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(Exe))
   using(var stream=File.Create(ico))icon.Save(stream);
   string url=Path.Combine(dir.FullName,"Игра.url");
   File.WriteAllText(url,"[InternetShortcut]\r\nURL=steam://rungameid/100\r\nIconFile="+ico+"\r\nIconIndex=0\r\n");
   var paths=new List<string>{Exe,url};
   for(int i=0;i<16;i++){
    string path=Path.Combine(dir.FullName,"Ярлык "+i+".lnk");
    var link=(IStartLink)(object)new ShellLinkObject();
    try{
     link.SetPath(Exe);
     if(i%2==0)link.SetIconLocation(ico,0);
     ((IPersistFile)link).Save(path,true);
    }finally{ReleaseStartObject(link);}
    paths.Add(path);
   }
   foreach(string path in new[]{url,paths[2]}){
    string target;
    var handle=ShortcutIcon(path,out target);
    if(handle==IntPtr.Zero)throw new InvalidDataException("Missing explicit artwork "+path);
    AuraNative.DestroyIcon(handle);
   }
   paths.Add(paths[2]);
   foreach(string file in new[]{"devmgmt.msc","ncpa.cpl"}){
    string systemPath=Path.Combine(Environment.SystemDirectory,file);
    if(File.Exists(systemPath))paths.Add(systemPath);
   }
   var boxes=new List<Grid>();
   foreach(string path in paths){
    var grid=new Grid{Width=36,Height=36};boxes.Add(grid);
    probe.LaunchImage(grid,new Entry{path=path,title="Тест"});
   }
   var timer=System.Diagnostics.Stopwatch.StartNew();
   while(probe.pending.Count>0&&timer.ElapsedMilliseconds<12000){
    System.Threading.Thread.Sleep(10);probe.CollectIcons();
   }
   for(int i=0;i<boxes.Count;i++){
    if(((Image)boxes[i].Children[1]).Source==null||boxes[i].Children[0].Visibility==Visibility.Visible)
     throw new InvalidDataException("Empty tile "+i+" / "+paths[i]+" pending "+probe.pending.Count);
   }
   var cached=new Grid{Width=36,Height=36};
   probe.LaunchImage(cached,new Entry{path=paths[2],title="Повтор"});
   if(cached.Children.Count!=1||((Image)cached.Children[0]).Source==null||probe.pending.Count!=0)
    throw new InvalidDataException("Повторная загрузка значка");
   string delayed=Path.Combine(dir.FullName,"Поздний ярлык.lnk");
   var late=new Grid{Width=36,Height=36};
   probe.LaunchImage(late,new Entry{path=delayed,title="Позже"});
   timer.Restart();
   while(probe.failedArtwork.Count==0&&timer.ElapsedMilliseconds<4000){
    System.Threading.Thread.Sleep(10);probe.CollectIcons();
   }
   if(probe.failedArtwork.Count!=1)throw new InvalidDataException("No retry scheduled");
   File.Copy(paths[2],delayed);
   while(((Image)late.Children[1]).Source==null&&timer.ElapsedMilliseconds<6000){
    System.Threading.Thread.Sleep(20);
    ui.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
    probe.CollectIcons();
   }
   if(((Image)late.Children[1]).Source==null||probe.failedArtwork.Count!=0)
    throw new InvalidDataException("Delayed artwork missing");
   Console.WriteLine("PASS: automatically recovered artwork after shortcut became available");
   Console.WriteLine("PASS: "+boxes.Count+" launcher images through native workers, WPF bindings, game icon and Unicode shortcuts");
  }finally{dir.Delete(true);}
 }
}
