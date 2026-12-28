using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckPrivacy(Bar bar){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Микрофон и камера · "+name);};
  check(PrivacyUsage.InUse(150L,0L,100,200)&&!PrivacyUsage.InUse(150L,180L,100,200)&&
   !PrivacyUsage.InUse(99L,0L,100,200)&&!PrivacyUsage.InUse(201L,0L,100,200)&&
   !PrivacyUsage.InUse(0L,0L,0,200)&&!PrivacyUsage.InUse(null,0L,100,200)&&
   !PrivacyUsage.InUse(150L,null,100,200)&&!PrivacyUsage.InUse("150",0L,100,200),"фильтр активности Windows");
  check(PrivacyUsage.AppName("C:#Users#Test#Apps#Zoom.exe",true)=="Zoom"&&
   PrivacyUsage.AppName("C:#Apps#chrome.EXE",true)=="Google Chrome"&&
   PrivacyUsage.AppName("MSTeams_8wekyb3d8bbwe",false)=="Microsoft Teams"&&
   PrivacyUsage.AppName("Example.Meeting_1234!App",false)=="Example.Meeting"&&
   PrivacyUsage.AppName("C:#Test#Te\u202Est.exe",true)=="Test","названия без путей и служебных символов");
  var original=draft;bool before=editing;
  var button=bar.Btn("Privacy");
  Action click=()=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  try{
   draft=new Profile("{}");editing=false;
   var idle=new string[0];var teams=new[]{"Microsoft Teams"};
   ApplyPrivacy(new PrivacyUsage{Microphone=idle,Camera=idle});
   check(button.Visibility==Visibility.Collapsed&&!PrivacyNeeded,"скрыт в простое и без фонового опроса в проверке");
   editing=true;bar.Style();
   check(button.Visibility==Visibility.Visible&&bar.E("PrivacyIdle").Visibility==Visibility.Visible,"редактирование в простое");
   editing=false;
   ApplyPrivacy(new PrivacyUsage{Microphone=teams,Camera=idle});
   check(button.Visibility==Visibility.Visible&&bar.E("PrivacyMic").Visibility==Visibility.Visible&&
    bar.E("PrivacyCamera").Visibility==Visibility.Collapsed&&AutomationProperties.GetName(button).Contains("Teams"),"только микрофон");
   C.options["SeePrivacy"]=false;bar.Style();
   check(button.Visibility==Visibility.Collapsed&&!AutomationProperties.GetName(button).Contains("Teams"),"отключение виджета");
   C.options["SeePrivacy"]=true;bar.Style();
   click();var host=card;host.Show();host.UpdateLayout();
   Func<string,bool> text=name=>Inspect<TextBlock>(host).Any(t=>t.Text==name);
   check(text("Microsoft Teams")&&text("Нет активности"),"открытие с панели");
   foreach(string uri in new[]{"ms-settings:privacy-microphone","ms-settings:privacy-webcam"})
    check(Inspect<Button>(host).Count(b=>Equals(b.Tag,uri)&&b.IsEnabled)==1,"переход к параметрам Windows");
   ApplyPrivacy(new PrivacyUsage{Microphone=new[]{"Google Chrome","Microsoft Teams"},Camera=teams});
   host.UpdateLayout();bar.w.UpdateLayout();
   check(card==host&&text("Google Chrome")&&bar.E("PrivacyCamera").Visibility==Visibility.Visible&&
    bar.E("PrivacyMic").Visibility==Visibility.Visible,"два устройства и несколько приложений");
   if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
    double width=host.ActualWidth,height=host.ActualHeight;
    var image=new RenderTargetBitmap((int)Math.Ceiling(width*2),(int)Math.Ceiling((height+52)*2),192,192,PixelFormats.Pbgra32);
    var backdrop=new DrawingVisual();
    using(var draw=backdrop.RenderOpen()){
     draw.DrawRoundedRectangle(host.Background,null,new Rect(0,0,width,height),12,12);
     draw.DrawRoundedRectangle(host.Background,null,new Rect(width/2-39,height+8,78,44),15,15);
     draw.DrawRectangle(new VisualBrush(button),null,new Rect((width-button.ActualWidth)/2,height+12,button.ActualWidth,36));
    }
    image.Render(backdrop);image.Render((FrameworkElement)host.Content);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var output=File.Create(Path.Combine(Dir,"privacy.png")))png.Save(output);
   }
   ApplyPrivacy(new PrivacyUsage{Microphone=null,Camera=teams});host.UpdateLayout();
   check(card==host&&text("Нет данных")&&!text("Google Chrome")&&bar.E("PrivacyMic").Visibility==Visibility.Collapsed&&
    bar.E("PrivacyCamera").Visibility==Visibility.Visible,"когда один источник недоступен");
   ApplyPrivacy(new PrivacyUsage{Microphone=idle,Camera=idle});host.UpdateLayout();
   check(card==host&&text("Нет активности")&&!text("Microsoft Teams")&&button.Visibility==Visibility.Visible,"окончание сеанса");
   click();
   check(card==null&&drawPrivacy==null&&button.Visibility==Visibility.Collapsed,"закрытие после окончания сеанса");
   PrivacyCard(bar.Btn("Hub"));card.Show();card.UpdateLayout();
   check(button.Visibility==Visibility.Collapsed&&Inspect<TextBlock>(card).Count(t=>t.Text=="Нет активности")==2,"проверка через центр управления");
  }finally{
   CloseCard();StopPrivacy();editing=before;draft=original;bar.Style();
  }
  Console.WriteLine("PASS: microphone and camera usage, inactive and unavailable states, app names, live details and settings links");
 }
}
