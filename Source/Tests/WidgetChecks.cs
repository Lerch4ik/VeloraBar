using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Windows.Networking.Connectivity;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 void CheckWidgets(Bar bar){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Виджеты · "+name);};
  check(WifiIdentity("Guest",NetworkAuthenticationType.Open80211)!=WifiIdentity("Guest",NetworkAuthenticationType.RsnaPsk)&&
   WifiIdentity("",NetworkAuthenticationType.Open80211)==null,"разные способы защиты одноимённых сетей");
  QuickControls(bar.Btn("Network"));
  var host=card;
  host.Show();host.UpdateLayout();
  var wifiTile=Inspect<Button>(host).Single(b=>(b.ToolTip as string??"").StartsWith("Wi-Fi · "));
  recentWifi[Guid.Empty]=new WifiSnapshot();
  wifiTile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(recentWifi.Count==0,"выключение Wi-Fi в главном окне сбрасывает кэш");
  wifiTile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  foreach(string label in new[]{"Сети Wi-Fi","Устройства Bluetooth"}){
   Inspect<Button>(host).Single(b=>Equals(b.ToolTip,label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   host.UpdateLayout();
   var toggle=Inspect<Button>(host).Single(b=>Equals(b.Tag,"RadioSwitch"));
   check(toggle.IsVisible,"вход в "+label);
   host.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(host),Environment.TickCount,Key.Escape){
    RoutedEvent=Keyboard.PreviewKeyDownEvent});
   host.UpdateLayout();
   check(card==host&&!toggle.IsVisible&&wifiTile.IsVisible,"возврат по Escape из "+label);
  }
  CloseCard();

  var model=new Aura{demo=true,checking=true,p=new Profile("{}"),deviceList=new StackPanel()};
  const string addr="00abcd010203";
  var classic=new Accessory{Id="classic",Address=addr,Name="Headset"};
  var le=new Accessory{Id="low-energy",Ble=true,Address=addr,Name="Headset LE"};
  model.accessories[classic.Id]=classic;model.accessories[le.Id]=le;
  model.DrawDevices();
  check(model.deviceList.Children.Count==1,"двойной Bluetooth-адрес");
  model.Reading(@"BTH\DEV_00ABCD010203","Headset",73,false);
  model.Reading(le.Key,le.Name,57,false);
  model.Reading(@"BTHLE\DEV_00ABCD010203","Headset LE",72,false);
  model.DrawDevices();
  check(model.NativeBatteryKey(le)!=null&&model.devices.Count==1&&model.deviceList.Children.Count==1&&
   model.devices.Values.Single().Value==72,"приоритет текущего показания Windows над запоздалым BLE");
  model.accessories["other"]=new Accessory{Id="other",Address="00abcd010204",Name="Headset"};
  model.DrawDevices();
  check(model.deviceList.Children.Count==2,"одноимённые устройства с разными адресами");
  model.devices.Clear();model.accessories.Clear();
  var generic=new AuraBatteryHid.Reading{Id=@"hid\vid_3537&pid_1098&mi_01",Source="Gamepad HID",Name="HID",Percent=100};
  var gameSir=new AuraBatteryHid.Reading{Id=@"hid\vid_3537&pid_1098&mi_02",Source="GameSir",Name="GameSir",Percent=62};
  model.ApplyHidPads(new List<AuraBatteryHid.Reading>{generic});
  model.ApplyHidPads(new List<AuraBatteryHid.Reading>{generic,gameSir});
  check(model.devices.Count==1&&model.devices.ContainsKey(gameSir.Id),"убрать устаревшие данные HID после ответа GameSir");
  var list=new ListBox();
  list.Items.Add("Фон");list.Items.Add("Цвет");list.SelectedIndex=1;
  int selected=-1;
  AuraDepth.KeepChoice(list,()=>selected=list.SelectedIndex);
  list.SelectedIndex=-1;
  check(list.SelectedIndex==1,"отмена выбора в редакторе часов");
  list.SelectedIndex=0;
  check(selected==0,"повторный выбор в редакторе часов");
  check(WeatherHourStart(5,13,5)==8&&WeatherHourStart(8,13,-5)==5&&WeatherHourStart(5,13,-5)==0&&
   WeatherHourStart(5,13,-1)==4&&WeatherHourStart(0,3,5)==0,"последняя страница почасового прогноза");
  var day=DateTime.UtcNow;
  Func<int,Map> hour=i=>new Map{{"time",day.AddHours(i).ToString("o")},{"data",new Map{{"instant",new Map{{"details",new Map{{"air_temperature",4+i}}}}}}}};
  var met=new Map{{"properties",new Map{{"timeseries",new object[]{hour(0),hour(1),hour(2)}}}}};
  var current=new Map{{"current",new Map{{"temperature_2m",10}}}};
  int requests=0;
  Func<int,Map,WeatherData> fetch=(provider,backup)=>WeatherData.Fetch("latitude=0&longitude=0",provider,url=>{
   requests++;return System.Threading.Tasks.Task.FromResult(url.Contains("api.met.no")?backup:current);
  },()=>true).GetAwaiter().GetResult();
  check(fetch(0,met).Hours.Count==2&&requests==2,"резервный почасовой прогноз");
  check(fetch(0,null).Temperature=="10°C"&&requests==4,"температура при недоступном резервном прогнозе");
  check(fetch(1,met).Temperature=="10°C"&&requests==5,"явный выбор источника погоды");
  Console.WriteLine("PASS: clock editor selection, forecast navigation, missing hourly fallback and provider preference");
  Console.WriteLine("PASS: quick settings back navigation, Wi-Fi security and cache, dual Bluetooth endpoints and GameSir takeover");
 }
}
