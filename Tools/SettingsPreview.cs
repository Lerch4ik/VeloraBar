using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Linq;

internal sealed partial class Aura {
 internal static void CaptureSettings(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var a=new Aura{checking=true,p=new Profile("{}")};
  var panel=new Bar(a,AuraDesk.Displays().First(m=>(m.Flags&1)!=0));a.bars.Add(panel);panel.Style();
  a.Settings(0);
  var w=a.settings;
  a.CheckSettings();
  a.Navigate(0);
  a.TestChoice("Стекло",()=>a.C.N("Skin",1,0,5)==2);
  a.TestChoice("Плавающий",()=>a.C.N("Skin",1,0,5)==1);
  a.Navigate(1,1);a.TestChoice("Пульс",()=>a.C.N("IconEffect",0,0,5)==2);
  if(a.p.options.ContainsKey("Skin"))throw new Exception("Draft isolation failed");
  File.AppendAllText("update.txt","\nSettings checks passed: "+a.controlsChecked.Count);

  Action<string> save=name=>{
   w.UpdateLayout();
   var root=(FrameworkElement)w.Content;
   var image=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
   var frame=new DrawingVisual();
   using(var dc=frame.RenderOpen()){
    dc.DrawRectangle(w.Background,null,new Rect(0,0,w.ActualWidth,w.ActualHeight));
    dc.DrawRectangle(new VisualBrush(root),null,new Rect(root.Margin.Left,root.Margin.Top,root.ActualWidth,root.ActualHeight));
   }
   image.Render(frame);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
   using(var f=File.Create(name+".png"))png.Save(f);
  };
  for(int n=0;n<pages.Length;n++){a.Navigate(n);save("page"+n);for(int k=1;k<parts[n].Length;k++){a.Navigate(n,k);save("tab"+n+k);}}
  a.search.Text="миниатюры";save("search");
  if(a.page!=1)throw new Exception("Search failed");
  a.search.Clear();w.Width=800;w.Height=580;a.Navigate(0);save("small");a.Navigate(0,2);save("widgets");
  var rail=(System.Windows.Controls.Primitives.ScrollBar)a.view.Template.FindName("PART_VerticalScrollBar",a.view);
  File.AppendAllText("update.txt","\nRail width "+rail.ActualWidth+" / "+rail.Width+" min "+rail.MinWidth+" range "+a.view.ScrollableHeight);
  a.view.ScrollToBottom();w.UpdateLayout();
  if(a.view.VerticalOffset<1)throw new InvalidOperationException("Scroll failed");
 }
}
class PreviewEntry {
 [STAThread] static int Main(){
  try{
   UpdatePackage.ConfigureHttps();
   var pkg=UpdatePackage.Latest(false).GetAwaiter().GetResult();
   File.WriteAllText("update.txt",pkg==null?"Current":"Available "+pkg.Version);
   var data=UpdatePackage.FetchOnce("https://api.github.com/repos/"+UpdatePackage.Repo+"/releases/latest",1024*1024,true).GetAwaiter().GetResult();
   UpdatePackage.Select(System.Text.Encoding.UTF8.GetString(data));
   File.AppendAllText("update.txt","\nTLS 1.2 request OK");
  }
  catch(Exception e){File.WriteAllText("update.txt",e.ToString());}
  try{Aura.CaptureSettings();return 0;}
  catch(Exception e){File.WriteAllText("failure.txt",e.ToString());return 1;}
 }
}
