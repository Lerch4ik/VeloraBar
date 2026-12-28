using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckControlCenter(Bar panel){
  Action<bool,string> check=(ok,message)=>{if(!ok)throw new InvalidDataException("Быстрые настройки · "+message);};
  check(new QuickLayout("rate,+rate,+brightness,bogus").Save()=="rate,+brightness"&&
   new QuickLayout("bad").Save()==QuickLayout.Default,"восстановление порядка");
  var current=new QuickDisplay.Mode{Width=1920,Height=1080,Bits=32,Rate=60};
  var candidate=current;candidate.Rate=120;
  check(QuickDisplay.Compatible(current,candidate),"поддерживаемая частота");
  candidate.Width=1280;
  check(!QuickDisplay.Compatible(current,candidate),"исключение другой геометрии");
  candidate=current;candidate.Flags=2;
  check(!QuickDisplay.Compatible(current,candidate),"исключение чересстрочной развёртки");
  check(QuickDisplay.InstanceName(@"\\?\DISPLAY#ABC123#4&567#{guid}")==@"DISPLAY\ABC123\4&567"&&
   QuickDisplay.ClosestLevel(new byte[]{0,30,60,90},56)==60,"идентификатор и градации яркости");
  int hz=60,kept=60;
  var trial=new RateTrial(hz,(from,to,save)=>{
   if(hz!=from||to==165)return false;
   hz=to;if(save)kept=to;return true;
  });
  check(trial.Try(120)&&hz==120&&kept==60&&!trial.Try(144)&&trial.Cancel()&&hz==60,"возврат частоты");
  check(trial.Try(144)&&trial.Confirm()&&kept==144&&!trial.Active&&!trial.Try(165)&&hz==144,"подтверждение и отказ драйвера");
  int attempts=0;
  var recovery=new RateTrial(hz,(from,to,save)=>{
   if(hz!=from||save)return false;
   if(to==144&&++attempts<=2)return false;
   hz=to;return true;
  },()=>hz);
  check(recovery.Try(120)&&!recovery.Cancel()&&recovery.Active&&attempts==2&&hz==120,"память о неудачном возврате");
  check(recovery.Cancel()&&!recovery.Active&&hz==144,"повтор возврата при закрытии");
  attempts=1;
  check(recovery.Try(120)&&!recovery.Confirm()&&!recovery.Active&&hz==144&&attempts==3,"повтор возврата после отказа драйвера");
  hz=60;
  check(!recovery.Try(120)&&!recovery.Active&&hz==60,"сохранение внешнего изменения частоты");
  var changes=new BrightnessChanges();
  check(changes.Begin(30)&&!changes.Begin(31)&&!changes.Begin(49)&&changes.More(30)&&changes.Desired==49&&
   !changes.More(49)&&changes.Begin(66),"очередь яркости сохраняет последнее значение");
  var original=p;var previous=draft;
  try{
   p=p.Copy();p.data.Remove("quickTiles");draft=p.Copy();
   QuickControls(panel.Btn("Network"));
   var host=card;host.Show();host.UpdateLayout();
   Action<string> click=text=>{
    var button=Inspect<Button>(host).SingleOrDefault(b=>b.IsVisible&&(Equals(b.ToolTip,text)||Equals(b.Content,text)));
    check(button!=null&&button.IsEnabled,text);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
   };
   bool preview=Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1";
   var samples=new StackPanel{Orientation=Orientation.Horizontal,Background=Paint(Surface)};
   Action capture=()=>{
    if(!preview)return;
    var content=(FrameworkElement)host.Content;
    var render=new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth*2),(int)Math.Ceiling(host.ActualHeight*2),192,192,PixelFormats.Pbgra32);
    render.Render(content);
    Child(samples,new Border{Background=Paint("#08FFFFFF"),Child=new Image{Source=render},Margin=new Thickness(10),VerticalAlignment=VerticalAlignment.Top,CornerRadius=new CornerRadius(14)});
   };
   click("Изменить плитки");click("Скрыть · Режим полёта");click("Назад");
   check(Profile.Get(p.data,"quickTiles")=="","отмена правок");
   click("Изменить плитки");click("Выше · Bluetooth");click("Во весь ряд · Bluetooth");
   click("Скрыть · Энергосбережение");click("＋  Яркость");click("＋  Частота экрана");
   capture();click("Применить");
   check(Profile.Get(p.data,"quickTiles")=="+bluetooth,wifi,flight,brightness,rate"&&
    Profile.Get(draft.data,"quickTiles")==Profile.Get(p.data,"quickTiles"),"сохранение плиток");
   var bt=(Grid)Inspect<Button>(host).Single(b=>Equals(b.ToolTip,"Устройства Bluetooth")).Parent;
   check(Grid.GetRow(bt)==0&&Grid.GetColumnSpan(bt)==2,"широкая плитка");
   capture();click("Частота экрана");click("120 Гц");click("Вернуть");click("144 Гц");click("Сохранить");
   check(Inspect<TextBlock>(host).Any(t=>t.Text=="Частота сохранена"),"регулировка частоты");
   click("Назад");click("Управление экраном");
   var light=Inspect<Slider>(host).Single(s=>s.IsVisible);
   light.Value=83;
   check(Inspect<TextBlock>(host).Any(t=>t.IsVisible&&t.Text=="83%"),"яркость");
   capture();click("Назад");click("Изменить плитки");click("По умолчанию");click("Применить");
   check(Profile.Get(p.data,"quickTiles")==QuickLayout.Default,"сброс плиток");
   if(preview){
    samples.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
    samples.Arrange(new Rect(new Point(),samples.DesiredSize));samples.UpdateLayout();
    var image=new RenderTargetBitmap((int)Math.Ceiling(samples.ActualWidth*2),(int)Math.Ceiling(samples.ActualHeight*2),192,192,PixelFormats.Pbgra32);
    image.Render(samples);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var file=File.Create(Path.Combine(Dir,"controls.png")))png.Save(file);
   }
  }finally{CloseCard();p=original;draft=previous;}
  Console.WriteLine("PASS: quick tile layout, display controls, brightness and refresh rate rollback");
 }
}
