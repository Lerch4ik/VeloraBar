using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckStartActions(ContextMenu menu,Func<Entry,bool> prepare,Button anchorTile,List<string> folders){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Меню «Пуска» · "+name);};
  var app=new Entry{path=typeof(Aura).Assembly.Location,title="VeloraBar"};
  var names=new[]{"Игры","Общение","Браузеры","Office","Windows","Adobe","Soft"};
  folders.AddRange(names);
  check(prepare(app),"доступность команд");
  var root=menu.Items.Cast<MenuItem>().ToArray();
  var group=root.Single(x=>Equals(x.Header,"В папку"));
  check(root.Count(x=>Equals(x.Header,"Запуск от имени администратора"))==1&&root.Length<=6&&
   root.Count(x=>x.HasItems)==1&&group.Items.Count==folders.Count+1,"компактный список");
  var dest=group.Items.Cast<MenuItem>().Single(x=>Equals(x.Header,"Игры"));
  menu.PlacementTarget=anchorTile;
  try{
   menu.IsOpen=true;menu.UpdateLayout();
   group.IsSubmenuOpen=true;menu.UpdateLayout();
   var popup=(Popup)group.Template.FindName("PART_Popup",group);
   check(popup!=null&&popup.IsOpen&&popup.Child!=null,"вложенное меню открыто");
   var child=(FrameworkElement)popup.Child;child.UpdateLayout();
   check(dest.IsVisible&&dest.ActualWidth>100&&child.ActualHeight<=348&&child.ActualHeight>90,"вложенное меню и прокрутка");
   var scroller=(ScrollViewer)((Border)child).Child;
   check(scroller.ScrollableHeight>0,"прокрутка длинного списка");
   scroller.ScrollToBottom();child.UpdateLayout();
   check(scroller.VerticalOffset>0,"доступна последняя папка");
   scroller.ScrollToTop();child.UpdateLayout();
   if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
    double width=menu.ActualWidth+child.ActualWidth+8;
    var image=new RenderTargetBitmap((int)Math.Ceiling(width*2),(int)Math.Ceiling(Math.Max(child.ActualHeight,menu.ActualHeight)*2),192,192,PixelFormats.Pbgra32);
    var view=new DrawingVisual();
    using(var draw=view.RenderOpen()){
     draw.DrawRectangle(new VisualBrush(menu),null,new Rect(menu.RenderSize));
     draw.DrawRectangle(new VisualBrush(child),null,new Rect(new Point(menu.ActualWidth+8,0),child.RenderSize));
    }
    image.Render(view);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var file=File.Create(Path.Combine(Dir,"start-actions.png")))png.Save(file);
   }
  }finally{group.IsSubmenuOpen=false;menu.IsOpen=false;menu.PlacementTarget=null;}
  dest.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
  Func<string> assigned=()=>SavedStart(p.Copy()).Single(x=>x.path==app.path).folder;
  check(assigned()=="Игры"&&prepare(app),"перенос в существующую папку");
  var moves=menu.Items.Cast<MenuItem>().Single(x=>x.HasItems).Items.Cast<MenuItem>().ToList();
  check(moves.All(x=>!Equals(x.Header,"Игры")),"текущая папка исключена");
  moves.Single(x=>Equals(x.Header,"Вернуть в «Закреплено»")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
  check(assigned()=="","возврат в закреплённые");
  check(prepare(new Entry{path=@"C:\Notes.txt",title="Notes.txt"})&&
   !menu.Items.Cast<MenuItem>().Any(x=>Equals(x.Header,"Запуск от имени администратора")),"права не предлагаются для документов");
  Console.WriteLine("PASS: runas command construction, folder submenu, scrolling, moving and returning pins");
 }
}
