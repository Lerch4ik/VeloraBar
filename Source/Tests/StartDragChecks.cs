using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal sealed partial class Aura {
 void CheckSearchDrag(TextBox input,Grid layers,Func<List<KeyValuePair<Button,Entry>>> tiles,
                      Func<FrameworkElement,Rect> bounds,Action<Point> begin,Action<Point> drop){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · перенос из поиска · "+name);};
  var app=new Entry{title="Проверка переноса",path=@"C:\VeloraSearchTest.lnk"};
  catalog.Add(app);
  Action drag=()=>{
   input.Text=app.title;launcher.UpdateLayout();
   var result=tiles().Single(x=>x.Value.path==app.path).Key;
   result.Focus();
   check(result.CaptureMouse(),"захват результата");
   result.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
    RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});
   var start=Mouse.GetPosition(launcher);
   begin(start);
   check(result.IsMouseCaptured&&result.IsVisible&&input.Text==app.title,"короткий клик");
   begin(new Point(start.X+SystemParameters.MinimumHorizontalDragDistance+1,start.Y));
   refreshLaunch(); // An unrelated refresh must wait for the drag to finish.
   launcher.UpdateLayout();
   check(layers.IsMouseCaptured&&!result.IsDescendantOf(layers)&&
    tiles().Any(x=>x.Value.path==null)&&tiles().Any(x=>x.Value.target==ExplorerTarget),"захват после смены страницы");
  };
  Action cancelCheck=()=>{
   launcher.UpdateLayout();
   check(!layers.IsMouseCaptured&&input.Text==app.title&&tiles().Single().Value.path==app.path&&
    SavedStart(p.Copy()).All(x=>x.path!=app.path),"восстановление поиска без закрепления");
  };
  drag();
  launcher.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(launcher),Environment.TickCount,Key.Escape){
   RoutedEvent=Keyboard.PreviewKeyDownEvent});
  cancelCheck();
  drag();drop(new Point(-20,-20));cancelCheck();
  drag();layers.ReleaseMouseCapture();cancelCheck();

  drag();
  var explorer=bounds(tiles().Single(x=>x.Value.target==ExplorerTarget).Key);
  drop(new Point(explorer.Left+4,explorer.Top+explorer.Height/2));launcher.UpdateLayout();
  var grid=tiles().Select(x=>x.Value).ToList();
  check(input.Text==""&&!layers.IsMouseCaptured&&grid.Count==3&&grid[0].path==null&&
   grid[1].path==app.path&&grid[2].target==ExplorerTarget,"вставка между папкой и Проводником");

  drag();
  var folder=bounds(tiles().Single(x=>x.Value.path==null).Key);
  drop(new Point(folder.Left+folder.Width/2,folder.Top+folder.Height/2));launcher.UpdateLayout();
  check(input.Text==""&&!layers.IsMouseCaptured&&tiles().Count==2&&
   SavedStart(p.Copy()).Single(x=>x.path==app.path).folder=="Проверка","перемещение в папку без дубля");
  catalog.Remove(app);
  Console.WriteLine("PASS: Start search drag, capture transfer, Escape, outside drop, capture loss, insertion and folder move");
 }
}
