using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckTileStyles(Bar bar){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Панель · "+name);};
  var previous=draft;
  var focus=active;
  var display=bar.d;
  var app=new Item{id="check:app",name="Проверка",folder=""};
  var folder=new Item{id="check:folder",name="Папка",folder="",group=true};
  try{
   draft=new Profile("{}");
   active=new IntPtr(1);
   app.windows.Add(active);app.windows.Add(new IntPtr(2));
   items.Add(app);items.Add(folder);
   icons[app.id]=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[4],4);
   var row=bar.Find<StackPanel>("Apps");
   Button tile=null;
   foreach(int size in new[]{20,30}){
    C.data["iconSize"]=size;
    C.options["Gap"]=size-20;C.options["TileRadius"]=size-15;
    C.options["TileOutline"]=true;C.options["Badges"]=true;
    C.options["MarkWidth"]=size;C.options["MarkHeight"]=4;
    C.options["AccentHex"]="#27CB92";
    bar.Style();bar.Apps();
    var button=row.Children.OfType<Button>().Single(b=>b.Tag==app);
    var group=row.Children.OfType<Button>().Single(b=>b.Tag==folder);
    check(tile==null||tile==button,"обновление без замены кнопки приложения");tile=button;
    check(((Image)tile.Content).Width==size&&group.FontSize==size-4,"размер приложения и папки");
    foreach(var item in new[]{tile,group}){
     var face=(Border)item.Template.FindName("Tile",item);
     check(face.CornerRadius.TopLeft==size-15&&item.Margin.Left==size-20,"скругление и интервал");
    }
    var running=(Border)tile.Template.FindName("RunningMark",tile);
    var count=(TextBlock)tile.Template.FindName("WindowCount",tile);
    check(running.Width==size&&running.Height==4&&running.Visibility==Visibility.Visible&&
     ((SolidColorBrush)running.Background).Color==Color.FromRgb(39,203,146)&&tile.BorderThickness.Left==1&&
     count.Visibility==Visibility.Visible&&count.Text=="2","рамка, счётчик и активная полоска");
   }
   active=IntPtr.Zero;
   C.options["MarkMode"]=2;C.options["Badges"]=false;
   bar.Mark();
   check(tile.BorderThickness.Left==0&&((Border)tile.Template.FindName("RunningMark",tile)).Visibility==Visibility.Collapsed&&
    ((TextBlock)tile.Template.FindName("WindowCount",tile)).Visibility==Visibility.Collapsed,"скрытие индикаторов");
   AuraIconMotion.Launch(tile,200);
   var light=(Border)tile.Template.FindName("ActiveLight",tile);
   check(light.HasAnimatedProperties&&!tile.HasAnimatedProperties,"подсветка без затемнения значка");
   AuraIconMotion.Animate(tile,true,false,0,120,0,0,true,false);
   var content=(ContentPresenter)tile.Template.FindName("MotionContent",tile);
   var motion=(TransformGroup)content.RenderTransform;
   check(!motion.Children[0].HasAnimatedProperties&&!motion.Children[1].HasAnimatedProperties,"нулевое движение соседей в доке");

   C.options["SeeMedia"]=false;bar.Music();
   check(!NeedsMedia&&bar.E("PlayerCapsule").Visibility==Visibility.Collapsed,"плеер отключён");
   C.options["SeeMedia"]=true;C.options["SmartMedia"]=false;
   foreach(int target in new[]{1350,980}){
    bar.d.Right=display.Left+(int)Math.Round(target*PresentationSource.FromVisual(bar.w).CompositionTarget.TransformToDevice.M11);bar.Music();
    check(NeedsMedia&&bar.E("PlayerCapsule").Visibility==Visibility.Visible&&
     bar.E("BarDetails").Width==(target<1150?99:128),"включение плеера и ширина после смены экрана "+target+" / "+bar.E("BarDetails").Width+" / "+NeedsMedia+" / "+bar.E("PlayerCapsule").Visibility);
   }
  }finally{
   active=focus;draft=previous;bar.d=display;
   items.Remove(app);items.Remove(folder);icons.Remove(app.id);
   bar.Style();bar.Apps();bar.Music();
  }
  Console.WriteLine("PASS: tile and folder styles, running marks, launch highlight, dock motion, media visibility and sizing");
 }
}
