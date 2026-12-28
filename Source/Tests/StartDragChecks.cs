using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

internal sealed partial class Aura {
 void CheckSearchDrag(TextBox input,Grid layers,ScrollViewer scroll,Func<List<KeyValuePair<Button,Entry>>> tiles,
                      Func<FrameworkElement,Rect> bounds,Action<Point> begin,Action<Point> drop){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · перенос из поиска · "+name);};
  const string query="Проверка переноса";
  var results=Enumerable.Range(10,24).Select(i=>new Entry{title=query+" "+i,path=@"C:\VeloraSearchTest"+i+".lnk"}).ToList();
  var app=results.Last();
  catalog.AddRange(results);
  double offset=0;
  Action drag=()=>{
   input.Text=query;launcher.UpdateLayout();
   scroll.ScrollToBottom();launcher.UpdateLayout();offset=scroll.VerticalOffset;
   check(offset>0,"прокрутка результатов");
   var result=tiles().Single(x=>x.Value.path==app.path).Key;
   result.Focus();
   check(result.CaptureMouse(),"захват результата");
   result.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
    RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent});
   var start=Mouse.GetPosition(launcher);
   begin(start);
   check(result.IsMouseCaptured&&result.IsVisible&&input.Text==query,"короткий клик");
   begin(new Point(start.X+SystemParameters.MinimumHorizontalDragDistance+1,start.Y));
   refreshLaunch(); // An unrelated refresh must wait for the drag to finish.
   launcher.UpdateLayout();
   check(layers.IsMouseCaptured&&input.IsKeyboardFocused&&scroll.VerticalOffset==0&&!result.IsDescendantOf(layers)&&
    tiles().Any(x=>x.Value.path==null)&&tiles().Any(x=>x.Value.target==ExplorerTarget),"захват после смены страницы");
  };
  Action cancelCheck=()=>{
   launcher.UpdateLayout();
   check(!layers.IsMouseCaptured&&input.Text==query&&tiles().Last().Value.path==app.path&&scroll.VerticalOffset==offset&&
    SavedStart(p.Copy()).All(x=>x.path!=app.path),"восстановление поиска без закрепления");
  };
  drag();
  input.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(launcher),Environment.TickCount,Key.Escape){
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

  drag();
  explorer=bounds(tiles().Single(x=>x.Value.target==ExplorerTarget).Key);
  drop(new Point(explorer.Left+explorer.Width/2,explorer.Top+explorer.Height/2));launcher.UpdateLayout();
  var pins=SavedStart(p.Copy());
  var group=pins.Single(x=>x.path==app.path).folder;
  check(input.Text==""&&group=="Новая папка"&&pins.Single(x=>x.target==ExplorerTarget).folder==group&&
   tiles().All(x=>x.Value.path==null),"создание папки из двух значков");
  catalog.RemoveAll(results.Contains);
  Console.WriteLine("PASS: Start search drag, capture transfer, Escape, scroll restoration, outside drop, capture loss, insertion, folder move and creation");
 }
}
