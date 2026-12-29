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
 void CheckStartLayout(TextBox input,ScrollViewer home,Func<List<KeyValuePair<Button,Entry>>> tiles,
                       Action<string[],string> pin,Action dismiss){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · сетка · "+name);};
  check(StartColumns(360,8)==4&&StartColumns(640,8)==8&&StartColumns(640,3)==4,"узкий экран и границы");
  string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"velora-grid-"+Guid.NewGuid().ToString("N"))).FullName;
  object old;
  bool existed=p.options.TryGetValue("StartColumns",out old);
  try{
   var files=new[]{"План.pdf","Смета.xlsx","Notes.txt","Море.jpg","Задачи.docx","Слайды.pptx"}.Select(n=>Path.Combine(dir,n)).ToArray();
   foreach(string path in files)File.WriteAllText(path,"");
   check(PinEffect(DragDropEffects.All,files)!=DragDropEffects.Move&&PinEffect(DragDropEffects.Move,files)==DragDropEffects.None&&
    PinEffect(DragDropEffects.Link|DragDropEffects.Copy,files)==DragDropEffects.Link&&PinEffect(DragDropEffects.Copy,new[]{@"C:\Never.cmd"})==DragDropEffects.None,"без переноса оригинала");
   pin(files.Take(3).ToArray(),"");pin(files.Skip(3).ToArray(),"Новая папка");
   check(SavedStart(p.Copy()).Count(x=>StartDocument(x.path))==6&&files.All(File.Exists),"сохранение и расположение");
   Func<Button,Border> checkHighlight=button=>{
    var face=button.Template.FindName("Face",button) as Border;
    check(face!=null&&face.CornerRadius==new CornerRadius(6),"радиус подсветки");
    var rect=face.TransformToVisual(button).TransformBounds(new Rect(face.RenderSize));
    check(Math.Abs(rect.Width-rect.Height)<.5&&rect.Width<=82.5&&rect.Width>50&&
     Math.Abs(rect.Left*2+rect.Width-button.ActualWidth)<2&&Math.Abs(rect.Top*2+rect.Height-button.ActualHeight)<2,
     "квадратная подсветка в центре плитки");
    var content=(DockPanel)button.Content;
    var icon=(FrameworkElement)content.Children[0];
    var title=(TextBlock)content.Children[1];
    var start=icon.TranslatePoint(new Point(),face);
    var end=title.TranslatePoint(new Point(0,title.ActualHeight),face);
    check(Math.Abs(start.X*2+icon.ActualWidth-face.ActualWidth)<2&&end.Y<=face.ActualHeight,
     "значок по центру и подпись внутри подсветки");
    if(title.ActualHeight<=17)check(Math.Abs(start.Y-(face.ActualHeight-end.Y))<=3,"отступы над значком и под подписью");
    return face;
   };
   foreach(int count in new[]{4,8,6}){
    p.options["StartColumns"]=count;refreshLaunch();launcher.UpdateLayout();
    var grid=(UniformGrid)tiles().First().Key.Parent;
    foreach(var item in tiles())checkHighlight(item.Key);
    check(grid.Columns==StartColumns(launcher.Width,count)&&tiles().Count==5,"применение размера "+count);
   }
   input.Text="тщеуы";launcher.UpdateLayout();
   check(tiles().First().Value.path==files[2],"имя документа в другой раскладке");
   input.Clear();launcher.UpdateLayout();
   var first=tiles().First();
   var before=StartPositions(home,tiles());
   Point at=before[LaunchKey(first.Value)];
   before[LaunchKey(first.Value)]=new Point(at.X+80,at.Y);
   AnimateStartOrder(before,home,tiles());
   check(((TranslateTransform)((Panel)first.Key.Content).RenderTransform).HasAnimatedProperties&&
     StartPositions(home,tiles())[LaunchKey(first.Value)]==at,"анимация без сдвига зоны нажатия");
   refreshLaunch();launcher.UpdateLayout();
   Action<string> picture=name=>{
    if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")!="1")return;
    var content=(FrameworkElement)launcher.Content;
    var bmp=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth*2),(int)Math.Ceiling(content.ActualHeight*2),192,192,PixelFormats.Pbgra32);
    bmp.Render(content);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var file=File.Create(Path.Combine(Dir,name+".png")))png.Save(file);
   };
   picture("start");
   var folder=tiles().Single(x=>x.Value.path==null&&x.Value.title=="Новая папка");
   folder.Key.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));launcher.UpdateLayout();
   check(tiles().Count(x=>StartDocument(x.Value.path))==3&&tiles().Count==5,"файлы в папке");
   var tops=tiles().Select(pair=>((DockPanel)pair.Key.Content).Children[0].TranslatePoint(new Point(),pair.Key).Y).ToList();
   // Short names and wrapped captions must share the same baseline in their row.
   check(tops.Max()-tops.Min()<1,"выравнивание значков");
   var topRow=tiles().First().Key;
   var sheet=System.Windows.Media.VisualTreeHelper.GetParent(topRow);
   while(sheet!=null&&!(System.Windows.Media.VisualTreeHelper.GetParent(sheet) is Canvas))
    sheet=System.Windows.Media.VisualTreeHelper.GetParent(sheet);
   check(sheet!=null&&topRow.TranslatePoint(new Point(),(UIElement)sheet).Y>=64,"отступ под заголовком папки");
   foreach(var item in tiles())checkHighlight(item.Key);
   // Show one hover state in the CI preview without moving the system cursor.
   var example=tiles()[1].Key;
   var hover=example.Template.Triggers.OfType<Trigger>().Single(x=>x.Property==UIElement.IsMouseOverProperty);
   example.Background=(Brush)((Setter)hover.Setters[0]).Value;
   launcher.UpdateLayout();picture("start-folder");dismiss();
   Console.WriteLine("PASS: centered square Start highlights, caption insets and corner radius at 4/6/8 columns");
   Console.WriteLine("PASS: Start document picker integration, layout, folder, search, drop effects and animated hit zones");
  }finally{
   if(existed)p.options["StartColumns"]=old;else p.options.Remove("StartColumns");
   Directory.Delete(dir,true);
  }
 }
}
