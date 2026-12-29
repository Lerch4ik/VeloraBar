using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckMouseLevel(Bar panel,Action<bool,string> check){
  var frame=new byte[]{8,4,0,0,0,2,95,0,16,0,0,0,0,0,0,0,216};
  int mv;
  check(AuraBatteryHid.Decode(frame,out mv)==95&&mv==4096,"данные VXE");
  frame[6]=94;frame[16]++;
  check(AuraBatteryHid.Decode(frame,out mv)==94&&mv==4096,"процент без округления");
  frame[8]++;
  bool rejected=false;
  try{AuraBatteryHid.Decode(frame);}catch(FormatException){rejected=true;}
  check(rejected,"искажённое напряжение");
  var gauge=new VxeGauge();
  var time=DateTime.UtcNow;
  Func<int,int,bool,int?> sample=(value,voltage,powered)=>{
   time=time.AddSeconds(15);return gauge.Update(value,voltage,powered,time,false);
  };
  for(int i=0;i<3;i++)check(sample(70,3800,true)==null,"начало зарядки");
  check(sample(70,3900,true)==null&&sample(70,3800,true)==null,"одиночный скачок напряжения");
  for(int i=1;i<=4;i++){
   sample(70,3800+i*9,true);
   check(sample(70,3800+i*9,true)==70+i,"шаг оценки при зарядке");
  }
  check(sample(70,3860,true)==74&&sample(70,3860,true)==74&&sample(75,3860,true)==null,"граница отчёта VXE");
  check(sample(75,3790,false)==null,"смена питания");
  for(int i=0;i<3;i++)sample(75,3790,false);
  sample(75,3772,false);check(sample(75,3772,false)==73,"разряд");
  time=time.AddMinutes(6);check(sample(75,3760,false)==null,"долгий сон");
  sample(74,3750,false);
  for(int i=0;i<8;i++)check(sample(70,3700-8*i,false)==null,"точные показания прошивки имеют приоритет");

  var model=new Aura{demo=true,checking=true,p=new Profile("{}")};
  model.bars.Add(panel);
  var mouse=new AuraBatteryHid.Reading{Id=@"hid\vid_3554&pid_f58a\sample",Name="VXE R1",Percent=75};
  Action<int> measure=voltage=>{
   mouse.Millivolts=voltage;model.ApplyHidReadings(true,new[]{mouse});model.SetBadges();
  };
  measure(3900);measure(3900);measure(3900);measure(3882);measure(3882);
  var record=model.BatteryInfo(mouse.Id);
  check(model.charge=="≈73%"&&record.Points.All(x=>x.Level==75)&&model.devices[mouse.Id].Value==75&&
   panel.Btn("Devices").ToolTip.ToString().Contains("75%"),"исходное значение и оценка на панели");
  model.BatteryCard(panel.Btn("Devices"));
  var host=model.card;
  try{
   host.Show();host.UpdateLayout();
   var button=Inspect<Button>(host).Single(x=>Equals(x.ToolTip,"VXE R1 · История и настройки"));
   button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
   check(Inspect<TextBlock>(host).Any(x=>x.Text.Contains("75%")&&x.Text.Contains("3882 мВ")),"показание и напряжение в карточке");
   var toggle=Inspect<CheckBox>(host).Single(x=>Equals(x.Content,"Оценка заряда с шагом 1%"));
   toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   check(model.charge=="75%"&&ReadBatteryRecords(Profile.Json.Serialize(model.BatteryRecords),
    BatteryRecord.Minute(DateTime.UtcNow))[BatteryId(mouse.Id)].ExactOnly,"отключение и сохранение режима");
   toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   check(model.charge=="≈73%","возврат оценки");
   model.ApplyHidReadings(true,new AuraBatteryHid.Reading[0]);measure(3864);
   check(model.charge=="75%","повторное подключение");
  }finally{model.CloseCard();model.ending=true;SetBadges();}
  Console.WriteLine("PASS: VXE voltage, one-percent estimates, raw history, switch, reconnect, native precision");
 }
 void CheckBatteryHistory(Bar panel){
  Action<bool,string> check=(ok,message)=>{if(!ok)throw new InvalidDataException("История заряда · "+message);};
  CheckMouseLevel(panel,check);
  var test=new BatteryRecord();
  int now=BatteryRecord.Minute(DateTime.UtcNow);
  for(int n=0;n<=4;n++)test.Observe(now-20+n*5,80-n,false);
  check(test.Remaining(now)==380&&test.Remaining(now+11)==0,"скорость разряда и устаревшие данные");
  test.Observe(now+1,77,false);check(test.Remaining(now+1)==0,"рост показания");
  test.Observe(now+3,75,true);test.Observe(now+8,74,false);
  check(test.Remaining(now+8)==0,"сброс при смене питания");
  test.Observe(now+20,72,false);check(test.Points.Last().Break,"пропуск на графике");
  test.Observe(now+25,66,false);test.Observe(now+35,66,false);test.Observe(now+40,66,false);
  check(test.Remaining(now+40)==0,"единственный скачок");
  test.Observe(now+40,65,false);check(test.Points.Count(x=>x.Minute==now+40)==1,"два сканирования за минуту");
  test.Trim(now+40+BatteryRecord.Day+1);check(test.Points.Count==0,"устаревшие измерения");

  var model=new Aura{demo=true,checking=true,p=new Profile("{}")};
  model.bars.Add(panel);
  const string mac="aa0011223344",windows=@"BTHLE\DEV_AA0011223344";
  var bt=new Accessory{Id="le",Address=mac,Name="Studio Buds",Ble=true};
  model.accessories[bt.Id]=bt;
  var record=model.BatteryInfo(bt.Key);
  for(int i=0;i<=36;i++)record.Observe(now-180+i*5,97-i/2-i/3,false);
  model.Reading(bt.Key,bt.Name,67,false);
  model.Reading(windows,bt.Name,67,false);
  check(model.BatteryInfo(model.devices[windows])==record&&record.Remaining(now)>0,"общая запись для BLE и Windows");
  model.BatteryCard(panel.Btn("Devices"));
  var host=model.card;
  try{
   host.Show();host.UpdateLayout();
   Action<string> click=caption=>{
    var button=Inspect<Button>(host).SingleOrDefault(b=>Equals(b.ToolTip,caption)||Equals(b.Content,caption));
    check(button!=null,"кнопка "+caption);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
   };
   click(bt.Name+" · История и настройки");
   check(Inspect<TextBlock>(host).Any(t=>t.Text.Contains("Осталось")),"прогноз в окне");
   var input=Inspect<TextBox>(host).Single();input.Text="Наушники";
   model.DrawDevices();host.UpdateLayout();
   check(Inspect<TextBox>(host).Single().Text=="Наушники","сканирование во время ввода");
   click("Наушники");
   if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
    var image=new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth),(int)Math.Ceiling(host.ActualHeight),96,96,PixelFormats.Pbgra32);
    var back=new DrawingVisual();
    using(var dc=back.RenderOpen())dc.DrawRectangle(host.Background,null,new Rect(0,0,host.ActualWidth,host.ActualHeight));
    image.Render(back);image.Render((FrameworkElement)host.Content);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var output=File.Create(Path.Combine(Dir,"battery.png")))png.Save(output);
   }
   click("Сохранить");
   check(record.Icon=="audio"&&record.Alias=="Наушники"&&panel.Btn("Devices").ToolTip.ToString().Contains("Наушники"),"значок и имя");
   click("Наушники · История и настройки");click("Скрыть");
   check(record.Hidden&&model.charge=="—"&&model.deviceList.Children.OfType<Border>().Count()==0,"скрыть устройство и значок");
   var json=Profile.Json.Serialize(model.BatteryRecords);
   var loaded=ReadBatteryRecords(json,now)[BatteryId(bt.Key)];
   check(!json.Contains(mac)&&loaded.Hidden&&loaded.Alias=="Наушники"&&loaded.Icon=="audio"&&loaded.Points.Count==record.Points.Count,"локальное сохранение");
   model.EndpointChanged(bt.Id,null);model.EndpointChanged(bt.Id,bt);
   model.Reading(bt.Key,bt.Name,52,false);model.DrawDevices();model.SetBadges();host.UpdateLayout();
   check(model.charge=="—"&&record.Points.Last().Level==67,"скрыто после переподключения");
   model.HiddenDevices();host.UpdateLayout();click("Показать · Наушники");
   check(!record.Hidden&&model.charge=="52%"&&record.Remaining(now)==0,"показать заново без ложного прогноза");
  }finally{model.CloseCard();model.ending=true;SetBadges();}
  Console.WriteLine("PASS: battery history, estimates, custom device icon and alias, hide and restore across reconnect");
 }
}
