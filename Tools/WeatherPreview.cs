using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;
internal sealed partial class Aura {
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out System.Drawing.Rectangle r);
 static void SaveWindow(Window w,string name){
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
 }
 internal static void CaptureWeather(){
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var a=new Aura{checking=true,p=new Profile("{}")};
  var panel=new Bar(a,AuraDesk.Displays().First(m=>(m.Flags&1)!=0));a.bars.Add(panel);panel.Style();
  a.Settings(0);a.CheckSettings();a.Navigate(0);a.settings.Width=900;a.settings.Height=620;
  SaveWindow(a.settings,"settings");
  System.Drawing.Rectangle bounds;
  if(!GetWindowRect(new System.Windows.Interop.WindowInteropHelper(a.settings).Handle,out bounds))throw new Exception("No bounds");
  double inset=((FrameworkElement)a.settings.Content).PointToScreen(new Point()).Y-bounds.Y;
  File.AppendAllText("update.txt","Top non-client height: "+inset+" px\n");
  if(inset!=0)throw new Exception("Unexpected title inset");
  a.Forecast(a.search);a.card.Show();SaveWindow(a.card,"empty");
  a.locationKey="latitude=59.9&longitude=30.3";
  a.p.data["location"]=new Map{{"label","Санкт-Петербург, Россия"}};
  a.weatherStatus="Open-Meteo · ошибка DNS\r\nMET Norway · недоступен прокси\r\nПовтор через 3 мин.";
  a.weatherCard();SaveWindow(a.card,"offline");
  a.fetching=true;a.weatherCard();SaveWindow(a.card,"loading");
  a.weatherStatus="";a.fetching=false;
  a.weatherTime=DateTime.UtcNow;a.weatherSource="Open-Meteo";
  a.forecast=WeatherData.Parse(new Profile(@"{""current"":{""temperature_2m"":22,""weather_code"":2,""apparent_temperature"":21,""relative_humidity_2m"":64,""wind_speed_10m"":12},""daily"":{""time"":[""2026-07-12"",""2026-07-13"",""2026-07-14"",""2026-07-15""],""weather_code"":[2,0,63,95],""temperature_2m_min"":[15,17,14,13],""temperature_2m_max"":[23,26,21,19]}}").data);
  for(int n=0;n<50;n++)a.forecast.Hours.Add(new WeatherData.Period{Time=new DateTime(2026,7,12,17,0,0).AddHours(n),Low=22-n%8,Condition=WeatherData.Sky.Partly,Night=n%24>3&&n%24<13});
  a.weatherCard();SaveWindow(a.card,"day");
  var next=Inspect<System.Windows.Controls.Button>(a.card).First(b=>(b.ToolTip as string)=="Следующие часы");
  var prev=Inspect<System.Windows.Controls.Button>(a.card).First(b=>(b.ToolTip as string)=="Предыдущие часы");
  Action<System.Windows.Controls.Button> click=b=>b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  click(next);SaveWindow(a.card,"next");
  if(!prev.IsEnabled||!Inspect<System.Windows.Controls.TextBlock>(a.card).Any(t=>t.Text=="00:00"))throw new Exception("Midnight");
  for(int i=0;i<11&&next.IsEnabled;i++)click(next);
  if(next.IsEnabled)throw new Exception("End");
  for(int i=0;i<11&&prev.IsEnabled;i++)click(prev);
  if(prev.IsEnabled)throw new Exception("Start");
  if(a.card.ActualHeight>635)throw new Exception("Card too tall");
  a.forecast.Night=true;a.forecast.Condition=WeatherData.Sky.Clear;
  a.weatherCard();SaveWindow(a.card,"night");
  a.forecast.Temperature="-32°C";a.forecast.Feels="-43,1°";a.forecast.Condition=WeatherData.Sky.Snow;
  a.weatherStatus="Open-Meteo · ошибка DNS\r\nПовтор через 3 мин.";
  a.weatherCard();SaveWindow(a.card,"cached");
  a.weatherStatus="";
  a.forecast=new WeatherData{Temperature="7°C",Wind="12,3 км/ч",Source="MET Norway",Condition=WeatherData.Sky.Rain};
  a.weatherSource=a.forecast.Source;
  foreach(int i in new[]{1,3,6,12})a.forecast.Hours.Add(new WeatherData.Period{Time=DateTime.UtcNow.AddHours(i),Low=i,High=i,Condition=(WeatherData.Sky)(i%8+1)});
  a.weatherCard();SaveWindow(a.card,"hourly");
  a.forecast=new WeatherData{Temperature="0°C"};
  a.weatherCard();SaveWindow(a.card,"partial");
  a.CloseCard();if(a.weatherCard!=null)throw new Exception("Weather cleanup");
  File.AppendAllText("update.txt","Weather and settings OK");
 }
}
class PreviewEntry {
 [STAThread] static int Main(){
  try{
   File.WriteAllText("update.txt","Testing WPF\n");
   LogicTests.Run();
   Aura.CaptureWeather();return 0;
  }catch(Exception e){File.WriteAllText("failure.txt",e.ToString());return 1;}
 }
}
