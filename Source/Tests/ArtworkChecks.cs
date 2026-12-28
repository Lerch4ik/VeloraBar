using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices.ComTypes;

internal sealed partial class Aura {
 void CheckArtwork(){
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
