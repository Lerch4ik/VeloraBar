using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;

class Perf {
 [STAThread] static int Main(){
  try{LogicTests.Run();Aura.PerfCheck();return 0;}
  catch(Exception e){File.AppendAllText("perf.txt",e.ToString());return 1;}
 }
}
internal sealed partial class Aura {
 static void LogPerf(string s){File.AppendAllText("perf.txt",UpdatePackage.CurrentVersion+" "+s+"\n");}
 static void Measure(string name,int count,Action run){
  run();var samples=new long[5];
  for(int n=0;n<5;n++){
   var sw=Stopwatch.StartNew();
   for(int i=0;i<count;i++)run();
   samples[n]=sw.ElapsedMilliseconds;
  }
  LogPerf(name+" x"+count+" median "+samples.OrderBy(v=>v).ElementAt(2)+" ms");
 }
 static void Pump(int ms){
  var frame=new System.Windows.Threading.DispatcherFrame();
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
  timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();
  System.Windows.Threading.Dispatcher.PushFrame(frame);
 }
 internal static void PerfCheck(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var a=new Aura{checking=true,demo=true,p=new Profile("{}")};
  var d=AuraDesk.Displays().First(m=>(m.Flags&1)!=0);
  var b=new Bar(a,d);a.bars.Add(b);b.Style();b.Position();b.w.Show();b.w.UpdateLayout();
  a.DropCheck(b);
  LogPerf(a.TestUI(b));
  a.ending=true;a.settings.Close();b.Dispose();app.Shutdown();
 }
}
internal sealed partial class Aura {
 void DropCheck(Bar bar){
  var row=bar.Find<StackPanel>("Apps");
  var pin=new System.Collections.Generic.Dictionary<string,object>();
  var first=new Item{id="aura:first",pin=pin,folder="",name="First"};
  var last=new Item{id="aura:last",pin=pin,folder="",name="Last"};
  var member=new Item{id="aura:member",pin=pin,folder="Игры",name="Game"};
  var sep=new Item{id="sep:1",folder="",name=""};
  Action redraw=()=>{
   items.Clear();items.AddRange(new[]{first,member,sep,last});
   ArrangeFolders(Profile.Order(Profile.List(p.data,"layoutOrder").OfType<string>(),new System.Collections.Generic.Dictionary<string,string>()).ToList());
   pending.Add(first.id);pending.Add(last.id);bar.Apps();bar.w.UpdateLayout();
  };
  redraw();
  Action<int,int,bool,string> move=(from,target,right,expected)=>{
   var cell=(FrameworkElement)row.Children[target];
   var slot=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(cell);
   if(!cell.AllowDrop||slot.Width==0)throw new Exception("Target "+cell+" "+cell.AllowDrop+" "+slot);
   drag=(Item)((FrameworkElement)row.Children[from]).Tag;
   double x=slot.Left+slot.Width*(right?.75:.25);
   var data=new DataObject("VeloraBar.Item",drag.id);
   Action<RoutedEvent> send=ev=>{
    var ctor=typeof(DragEventArgs).GetConstructors(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).First(c=>c.GetParameters().Length==5);
    var args=(DragEventArgs)ctor.Invoke(new object[]{data,DragDropKeyStates.LeftMouseButton,DragDropEffects.Move,row,new Point(x,12)});
    args.RoutedEvent=ev;cell.RaiseEvent(args);bar.w.UpdateLayout();
   };
   send(DragDrop.DragOverEvent);
   if(!bar.E("DropLine").IsVisible||Math.Abs(Canvas.GetLeft(bar.E("DropLine"))+1.5-(right?slot.Right:slot.Left))>2.1)throw new Exception("Marker");
   send(DragDrop.DragLeaveEvent);
   if(bar.E("DropLine").IsVisible)throw new Exception("Leave");
   send(DragDrop.DragEnterEvent);send(DragDrop.DropEvent);
   if(bar.E("DropLine").IsVisible)throw new Exception("Drop");
   drag=null;redraw();
   var order=String.Join("",row.Children.Cast<FrameworkElement>().Select(v=>(Item)v.Tag).Select(t=>t.group?"F":t==first?"A":t==last?"B":"|"));
   LogPerf("order "+order);
   if(order!=expected)throw new Exception("Expected "+expected);
  };
  move(2,1,false,"A|FB");move(2,3,true,"A|BF");move(0,2,true,"|BAF");move(3,0,false,"F|BA");move(3,1,false,"FA|B");
  ((Button)row.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(card==null)throw new Exception("Folder click");CloseCard();
  LogPerf("PASS marker, leave, drop, separators, folder, reload and click");
  var slot1=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot((FrameworkElement)row.Children[1]);
  bar.MenuCheck(new Point(slot1.Left,10),1);
  redraw();
  bar.MenuCheck(new Point(-40,10),items.Count);
  Hub(bar.E("Start"));card.Show();card.UpdateLayout();
  var names=new[]{"Звук","Сеть","Bluetooth","Экран","Редактор панели","Диспетчер задач","Показать рабочий стол"};
  foreach(var name in names){
   var btn=Inspect<Button>(card).Single(t=>Equals(t.ToolTip,name));
   if(!btn.IsVisible||btn.ActualHeight<44)throw new Exception("Unavailable "+name);
   foreach(var label in Inspect<TextBlock>(btn).Where(t=>t.Text.Length>1)){
    var width=label.ActualWidth;
    label.Measure(new Size(1000,100));
    if(label.DesiredSize.Width>width+1)throw new Exception("Clipped "+label.Text+" "+width+" "+label.DesiredSize.Width);
   }
  }
  LogPerf("PASS hub "+card.ActualWidth+" x "+card.ActualHeight+" 7 buttons");
  CloseCard();
  p.data.Remove("layoutOrder");items.Clear();bar.Apps();
 }
}
internal sealed partial class Aura {
 sealed partial class Bar {
  internal void MenuCheck(Point point,int expected){
   var menu=PanelMenu(point);
   ShowMenu(menu,w);menu.UpdateLayout();
   var commands=menu.Items.OfType<MenuItem>().ToArray();
   if(commands.Length!=10||commands.Any(t=>t.Icon==null)||menu.Items.OfType<Separator>().Count()!=3)throw new Exception("Menu groups");
   var add=commands.Single(t=>Equals(t.Header,"Добавить разделитель"));
   if(!add.IsVisible||add.ActualHeight<30)throw new Exception("Menu not visible");
   int count=a.items.Count;
   add.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));menu.IsOpen=false;
   var result=Profile.List(a.p.data,"layoutOrder").OfType<string>().ToArray();
   if(result.Length!=count+1||!result[expected].StartsWith("sep:"))throw new Exception("Insertion "+expected);
   LogPerf("PASS menu index "+expected+" commands "+commands.Length);
  }
 }
}
