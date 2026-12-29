using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Net.Http;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;
internal sealed partial class Aura {
 static readonly Lazy<HttpClient> http=new Lazy<HttpClient>(()=>new HttpClient{Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=2097152});
 static async Task<Map> JsonGet(string url){
  string json=await http.Value.GetStringAsync(url).ConfigureAwait(false);
  return new JavaScriptSerializer().DeserializeObject(json) as Map;
 }
 static async Task<byte[]> FindArt(string song,string artist){
  var q=Uri.EscapeDataString(artist+" "+song);
  if(q.Length>530)return null;
  foreach(string provider in new[]{"https://itunes.apple.com/search?entity=song&limit=3&term=","https://api.deezer.com/search?limit=3&q="}){
   try{
    bool apple=provider.Contains("itunes");
    var results=await JsonGet(provider+q);
    foreach(var item in Profile.List(results,apple?"results":"data").OfType<Map>()){
     var title=Profile.Get(item,apple?"trackName":"title");
     if(!title.Equals(song,StringComparison.OrdinalIgnoreCase))continue;
     var url=apple?Profile.Get(item,"artworkUrl100"):Profile.Get(Profile.Sub(item,"album"),"cover_medium");
     Uri uri;if(!Uri.TryCreate(url,UriKind.Absolute,out uri)||uri.Scheme!="https")continue;
     if(uri.Host.EndsWith(".mzstatic.com")||uri.Host.EndsWith(".dzcdn.net"))return await http.Value.GetByteArrayAsync(uri);
    }
   }catch{}
  }
  return null;
 }
 static readonly Lazy<HttpClient> weatherHttp=new Lazy<HttpClient>(()=>{
  var handler=new HttpClientHandler{AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate,
   UseCookies=false,AllowAutoRedirect=false};
  var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(7),MaxResponseContentBufferSize=1048576};
  client.DefaultRequestHeaders.UserAgent.ParseAdd("VeloraBar/"+UpdatePackage.CurrentVersion+" (Windows 11; desktop weather widget)");
  client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
  return client;
 });
 static async Task<Map> WeatherGet(string url){
  using(var response=await weatherHttp.Value.GetAsync(url).ConfigureAwait(false)){
   if(!response.IsSuccessStatusCode)throw new WeatherHttpError((int)response.StatusCode);
   var json=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
   return new JavaScriptSerializer().DeserializeObject(json) as Map;
  }
 }
 WeatherData forecast;
 string temperature="—",charge="—",locationKey="",weatherStatus="",weatherSource="";
 int weatherMode=-1;
 static int WeatherMode(Profile profile){return Profile.Number(profile.data,"WeatherProvider",0,0,2);}
 DateTime weatherTime;
 bool fetching;
 Action weatherCard;
 string WeatherLabel(){
  var city=Profile.Sub(p.data,"location");
  string name=Profile.Get(city,"label");
  return String.IsNullOrWhiteSpace(name)?Profile.Get(city,"name","Погода"):name;
 }
 void NetworkForWeather(object sender,System.Net.NetworkInformation.NetworkAvailabilityEventArgs e){
  if(e.IsAvailable)Post(()=>Defer("Сеть и погода",1800,Weather,true));
 }
 void Weather(){RefreshWeather(false);}
 void WeatherChanged(){
  SetBadges();
  if(weatherCard!=null)weatherCard();
 }
 async void RefreshWeather(bool manual){
  if(ending||checking)return;
  var city=Profile.Sub(p.data,"location");
  string coords=WeatherData.Coordinates(city);
  int mode=WeatherMode(p);
  Func<bool> valid=()=>!ending&&mode==WeatherMode(p)&&coords==WeatherData.Coordinates(Profile.Sub(p.data,"location"));
  if(locationKey!=coords||weatherMode!=mode){
   locationKey=coords;weatherMode=mode;temperature="—";forecast=null;weatherStatus=weatherSource="";weatherTime=DateTime.MinValue;
   WeatherChanged();
  }
  if(coords==""){
   weatherStatus=city.Count==0?"Выбери город и нажми «Готово».":"Не удалось прочитать координаты. Выбери город заново.";
   WeatherChanged();return;
  }
  if(fetching)return;
  // A full-screen app can hide just one panel. Keep visible monitors up to date.
  if(!manual&&!bars.Any(b=>!b.closed&&(!game||!b.hidden)&&(p.Widget(b.primary,"Weather")||p.Rule("Info")))){
   Defer("Погода",300000,Weather,true);return;
  }
  var age=DateTime.UtcNow-weatherTime;
  if(!manual&&weatherStatus==""&&age.TotalMinutes>=0&&age.TotalMinutes<19){
   Defer("Погода",1200000-age.TotalMilliseconds,Weather,true);return;
  }
  fetching=true;weatherStatus="Обновляю прогноз…";WeatherChanged();
  bool success=false;
  try{
   var data=await WeatherData.Fetch(coords,mode,WeatherGet,valid);
   if(!valid()||data==null)return;
   success=data.Error==null;
   if(success){
    temperature=data.Temperature;forecast=data;weatherTime=DateTime.UtcNow;
    weatherStatus="";weatherSource=data.Source;
   }else{
    if((DateTime.UtcNow-weatherTime).TotalHours>=3){temperature="—";forecast=null;weatherTime=DateTime.MinValue;}
    weatherStatus=data.Error+"\r\nПовтор через 3 мин.";
   }
  }finally{
   fetching=false;
   if(!ending){
    bool changed=!valid();
    if(changed)Defer("Смена города",1,Weather,true);
    else{
     WeatherChanged();
     Defer("Погода",success?1200000:180000,Weather,true);
    }
   }
  }
 }
 void City(Panel parent){
  var currentCity=Label(parent,"Погода   ·   "+Profile.Get(Profile.Sub(C.data,"location"),"label","город не выбран"),16,true);
  Choice(new[]{"Авто","Open-Meteo","MET Norway"},WeatherMode(C),n=>{C.data["WeatherProvider"]=n;RefreshPage();});
  int mode=WeatherMode(C);
  Hint(mode==0?"Сначала Open-Meteo. При сбое прогноз запрашивается у MET Norway, поиск города — у Photon.":
    mode==1?"Поиск города и прогноз через Open-Meteo.":"Прогноз от MET Norway. Поиск города через Photon.");
  Hint("Введи город или координаты через точку с запятой, например 52.52; 13.41. Выбери результат и нажми «Готово».");
  var query=Child(parent,new TextBox{MaxLength=88,ToolTip="Город или широта и долгота"});
  var results=new StackPanel();
  Action<Map> offer=item=>{
   string label=Profile.Get(item,"label");
   var button=ActionButton(results,label,()=>{
    C.data["location"]=item;currentCity.Text="Погода   ·   "+label;results.Children.Clear();
    Label(results,"Нажми «Готово», чтобы применить выбор.");
   });
   button.Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap};
  };
  var search=ActionButton(parent,"Найти город",()=>{});
  search.Click+=async delegate{
   string term=query.Text.Trim();
   results.Children.Clear();
   if(term.Length<2){Label(results,"Введи хотя бы две буквы.");return;}
   if(term.Contains(";")){
    var pair=term.Split(';');
    if(pair.Length==2){
     var manual=new Map{{"latitude",pair[0].Trim()},{"longitude",pair[1].Trim()},{"label",term}};
     if(WeatherData.Coordinates(manual)!=""){offer(manual);return;}
    }
    Label(results,"Проверь координаты. Пример 52.52; 13.41");return;
   }
   var old=draft;search.IsEnabled=false;
   try{
    var errors=new List<string>();
    foreach(bool photon in new[]{false,true}){
     if(photon&&mode==1||!photon&&mode==2)continue;
     string service=photon?"Photon":"Open-Meteo";
     string url=photon?"https://photon.komoot.io/api/?limit=5&q=":"https://geocoding-api.open-meteo.com/v1/search?count=5&language=ru&name=";
     Map response;
     try{response=await WeatherGet(url+Uri.EscapeDataString(term));}
     catch(Exception error){response=null;errors.Add(service+" · "+WeatherData.Failure(error));}
     if(old!=draft||!search.IsLoaded||query.Text.Trim()!=term||mode!=WeatherMode(C))return;
     if(response==null)continue;
     foreach(var item in WeatherData.Cities(response,photon).Take(5))offer(item);
     if(results.Children.Count>0){
      Label(results,photon?"Photon · © OpenStreetMap contributors":"Open-Meteo · GeoNames",12);return;
     }
    }
    Label(results,errors.Count==0?"Город не найден":String.Join("\r\n",errors)+"\r\nМожно ввести координаты вручную.");
   }finally{search.IsEnabled=true;}
  };
  query.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&search.IsEnabled){e.Handled=true;search.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  parent.Children.Add(results);
 }
 enum BatteryProvider { Direct,Windows,Hid,Vxe,Usb }
 sealed class Device {internal BatteryRecord Record;public BatteryProvider Provider;public string Name,Key,Source,Kind,Endpoint;public int Value,Millivolts;public bool Charging,ChargingNow,UsbPower;public DateTime Updated;
  internal int? Estimated;
  internal bool Approximate{get{return Estimated.HasValue&&Record!=null&&!Record.ExactOnly&&(DateTime.UtcNow-Updated).TotalMinutes<=2.5;}}
  internal string LevelText{get{return Approximate?"≈"+Estimated.Value+"%":Value+"%";}}
  internal string MouseReport{get{return "Мышь передаёт "+Value+"%  ·  "+Millivolts+" мВ";}}
 }
 readonly Dictionary<string,Device> devices=new Dictionary<string,Device>(StringComparer.OrdinalIgnoreCase);
 // A charging flag alone must never become a zero in the graph or trigger a low-battery alert.
 readonly Dictionary<string,Device> chargingOnly=new Dictionary<string,Device>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> workers=new HashSet<string>();
 Device waitingMouse;
 StackPanel deviceList;
 Button scanButton;
 TextBlock scanStatus;
 List<AuraBatteryHid.Reading> hidPads=new List<AuraBatteryHid.Reading>();
 List<ControllerBattery.Pad> controllers=new List<ControllerBattery.Pad>();
 bool scanning,scanFailed;
 DateTime lastScan;
 void ScanStatus(){
  if(scanButton==null)return;
  scanButton.IsEnabled=!scanning;
  scanButton.Opacity=scanning?.55:1;
  scanStatus.Text=scanning?"Ищу устройства…":scanFailed?"Не все устройства ответили":lastScan==default(DateTime)?"Ожидание данных":"Обновлено в "+lastScan.ToLocalTime().ToLongTimeString();
 }
 void CompleteScan(){
  if(workers.Count!=0||ending)return;
  scanning=false;lastScan=DateTime.UtcNow;ScanStatus();
  if(pendingScan){pendingScan=false;Defer("Отложенный поиск",150,ScanDevices,true);}
 }
 void ForgetBattery(string id,bool disconnect=true){
  Device old;
  if(disconnect&&devices.TryGetValue(id,out old))BatteryInfo(old).Interrupted=true;
  devices.Remove(id);
  if(toast!=null&&toastKey==id)toast.Close();
 }
 bool HasHidReading(ControllerBattery.Pad pad){
  if(String.Equals(pad.Hardware,"vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase))return true;
  if(controllers.Count(x=>x.Hardware==pad.Hardware)!=1)return false;
  if(devices.Values.Count(x=>x.Provider==BatteryProvider.Usb&&pad.Matches(x.Key))==1)return true;
  return hidPads.Count(x=>pad.Matches(x.Id))==1&&hidPads.Any(x=>pad.Matches(x.Id)&&x.Percent.HasValue);
 }
 Device UsbPadStatus(ControllerBattery.Pad pad){
  if(controllers.Count(x=>x.Hardware==pad.Hardware)!=1)return null;
  var candidates=chargingOnly.Values.Where(x=>x.Provider==BatteryProvider.Usb&&pad.Matches(x.Key)).ToArray();
  return candidates.Length==1?candidates[0]:null;
 }
 void ApplyControllers(List<ControllerBattery.Pad> found){
  controllers=found;
  var measured=found.Where(x=>x.Percent.HasValue&&!HasHidReading(x)&&
   !(AuraBatteryHid.NovaCable(x.Hardware)&&devices.Values.Any(d=>d.Provider==BatteryProvider.Windows&&AuraBatteryHid.NovaCable(d.Key)))).ToList();
  foreach(var id in devices.Keys.Where(k=>k.StartsWith("pad:")&&!measured.Any(x=>x.Key==k)).ToArray())ForgetBattery(id);
  foreach(var pad in measured)Reading(pad.Key,pad.Name,pad.Percent,pad.Charging||UsbPadStatus(pad)!=null,pad.Wired?"USB":"Геймпад","pad",usbPower:AuraBatteryHid.NovaCable(pad.Hardware));
 }
 readonly Dictionary<string,string> padKeys=new Dictionary<string,string>();
 string PadKey(AuraBatteryHid.Reading r){
  if(String.IsNullOrEmpty(r.PadToken))return r.Id;
  string key;
  if(!padKeys.TryGetValue(r.PadToken,out key))padKeys[r.PadToken]=key=r.Id;
  return key;
 }
 void ApplyHidPads(List<AuraBatteryHid.Reading> found){
  // Prefer a live cable reply over the same controller's frozen receiver.
  var wired=new HashSet<string>(found.Where(x=>x.Source=="GameSir"&&AuraBatteryHid.NovaCable(x.Id)&&x.PadToken!=null)
   .Select(x=>x.PadToken));
  found.RemoveAll(x=>x.Source=="GameSir"?!AuraBatteryHid.NovaCable(x.Id)&&wired.Contains(x.PadToken):
   AuraBatteryHid.NovaCable(x.Id)||x.Id.StartsWith(@"hid\vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase));
  // Remove previously displayed generic HID rows after discarding duplicate
  // interfaces, including when a receiver starts answering on the next scan.
  foreach(var old in hidPads){
   chargingOnly.Remove(PadKey(old));
   if(!found.Any(x=>PadKey(x)==PadKey(old)&&x.Percent.HasValue))ForgetBattery(PadKey(old));
  }
  hidPads=found;
  foreach(var r in found){
   if(GenericUsb(r.UsbId))continue;
   bool cable=AuraBatteryHid.NovaCable(r.Id);
   Reading(PadKey(r),r.Name,r.Percent,r.Charging,r.Source=="GameSir"&&!cable?"2,4 ГГц":"USB","pad",r.Link,usbPower:cable);
  }
  if(found.Any(r=>AuraBatteryHid.NovaCable(r.Id)&&r.Percent.HasValue))
   foreach(var old in devices.Values.Where(x=>x.Provider==BatteryProvider.Windows&&AuraBatteryHid.NovaCable(x.Key)).ToArray())ForgetBattery(old.Key);
  ApplyControllers(controllers);
 }

 // Each provider owns only its own previous results. A successful empty scan
 // removes them. Exceptions skip this step and leave other providers alone.
 void ReplaceReadings(BatteryProvider provider,Action publish){
  var previous=devices.Values.Where(x=>x.Provider==provider).ToArray();
  foreach(var key in chargingOnly.Values.Where(x=>x.Provider==provider).Select(x=>x.Key).ToArray())chargingOnly.Remove(key);
  publish();
  foreach(var old in previous){
   Device current;
   if(devices.TryGetValue(old.Key,out current)&&ReferenceEquals(current,old))ForgetBattery(old.Key);
  }
 }
 void ApplyHidReadings(bool special,AuraBatteryHid.Reading[] results){
  if(!special)ApplyHidPads(results.Where(r=>r.Source=="Gamepad HID"||r.Source=="GameSir").ToList());
  var provider=special?BatteryProvider.Vxe:BatteryProvider.Hid;
  // Keep the receiver's identity when the mouse sleeps, never publish a
  // stale percentage or retain the receiver after a successful empty scan.
  if(special){
   waitingMouse=null;
   var idle=results.FirstOrDefault(r=>!r.Percent.HasValue&&!String.IsNullOrEmpty(r.Id)&&AuraBatteryHid.IsVxe(r.Id));
   if(idle!=null)waitingMouse=new Device{Key=idle.Id,Kind="mouse",Name=idle.Name??"Мышь"};
  }
  ReplaceReadings(provider,()=>{
   foreach(var r in results){
    if(r.Source=="Gamepad HID"||r.Source=="GameSir"||GenericUsb(r.UsbId))continue;
    Reading(r.Id,r.Name,r.Percent,r.Charging,special?"USB":"HID",special?"mouse":r.Kind,r.Link,provider,millivolts:r.Millivolts);
   }
  });
 }
 void ApplyWindowsReadings(AuraSystemBattery.Reading[] results){
  ReplaceReadings(BatteryProvider.Windows,()=>{
   foreach(var r in results){
    if(!r.Percent.HasValue||String.IsNullOrEmpty(r.Id)||GenericUsb(r.UsbId))continue;
    if(ControllerBattery.Is360(r.Name,r.Id)&&r.Percent==100||r.Id.IndexOf("vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase)>=0)continue;
    // A plugged-in receiver can outlive the wireless mouse.
    if(AuraBatteryHid.IsVxe(r.Id))continue;
    if(AuraBatteryHid.NovaCable(r.Id)){
     if(r.Percent==100||hidPads.Any(x=>AuraBatteryHid.NovaCable(x.Id)&&x.Percent.HasValue))continue;
     Reading(r.Id,"GameSir · USB",r.Percent,r.Charging,"USB","pad",r.Link,BatteryProvider.Windows,true);
     continue;
    }
    Reading(r.Id,r.Name,r.Percent,r.Charging,"Windows",r.Kind,r.Link,BatteryProvider.Windows);
   }
  });
  if(controllers.Any(x=>AuraBatteryHid.NovaCable(x.Hardware)))ApplyControllers(controllers);
 }
 Window toast;
 void Reading(string id,string name,int? value,bool charging,string source=null,string kind=null,AuraSystemBattery.BluetoothLink link=null,BatteryProvider provider=BatteryProvider.Direct,bool usbPower=false,int millivolts=0){
  if(ending||string.IsNullOrEmpty(id)||(!value.HasValue&&!charging)||value<0||value>100)return;
  bool wireless=link!=null||id.StartsWith("BTH",StringComparison.OrdinalIgnoreCase)||id.StartsWith("bt:",StringComparison.OrdinalIgnoreCase);
  var bt=wireless?Wireless(id,link):null;
  // Check again on the UI thread. The endpoint may have disconnected after
  // Windows returned the cached reading but before the task completed.
  if(wireless&&bt==null)return;
  if(!value.HasValue){
   var lastKind=BatteryInfo(bt==null?id:bt.Key).LastKind;
   if(BatteryKind(kind,name)=="battery"&&lastKind!=null)kind=lastKind;
   chargingOnly[id]=new Device{Key=id,Provider=provider,Endpoint=bt==null?null:bt.Key,Source=source,Kind=kind,
    Name=bt!=null?bt.Name:String.IsNullOrWhiteSpace(name)?"Устройство":name.Trim(),Charging=true,ChargingNow=true,Updated=DateTime.UtcNow};
   return;
  }
  chargingOnly.Remove(id);
  if(bt!=null){
   string native=NativeBatteryKey(bt);
   if(id.StartsWith("bt:",StringComparison.OrdinalIgnoreCase)){
    if(native!=null)return;
   }else{
    ForgetBattery(bt.Key,false);
    if(native!=null)id=native;
   }
   if(!String.IsNullOrWhiteSpace(bt.Name))name=bt.Name;
   source=bt.Ble?"Bluetooth LE":"Bluetooth";
  }
  devices[id]=new Device{Key=id,Provider=provider,Endpoint=bt==null?null:bt.Key,Source=source,Kind=kind,Name=String.IsNullOrWhiteSpace(name)?"Устройство":name.Trim(),Value=value.Value,Millivolts=millivolts,Charging=charging||usbPower,ChargingNow=charging,UsbPower=usbPower,Updated=DateTime.UtcNow};
  charging=IsCharging(devices[id]);
  RecordBattery(devices[id]);
  if(BatteryInfo(devices[id]).Hidden)return;
  int limit=Profile.Threshold(p.studio,id);
  if(toast!=null&&toastKey==id&&!AuraSystemBattery.Low(value.Value,limit,charging))toast.Close();
  if(AuraSystemBattery.Low(value.Value,limit,charging)&&!BatteryInfo(devices[id]).Alerted)
   Defer("Предупреждение о заряде",250,DispatchNotices);
 }
 string toastKey;
 async void Sensor(string key,Func<Task> read){
  if(!workers.Add(key))return;
  try{await read();}catch(Exception e){scanFailed=true;Log(e);}finally{
   workers.Remove(key);if(!ending){if(scanning||pendingScan)CompleteScan();DrawDevices();SetBadges();}
  }
 }
 bool FastMousePoll(){
  return !ending&&!checking&&!demo&&deviceList==null&&!game&&!idleSavings&&!C.On("Economy",false)&&
   bars.Any(b=>!b.closed&&C.Widget(b.primary,"Devices"))&&
   devices.Values.Any(d=>d.Provider==BatteryProvider.Vxe&&d.ChargingNow&&d.Value<100&&!BatteryInfo(d).Hidden);
 }
 async Task ReadMouse(int revision){
  string receiver=devices.Values.Where(x=>x.Provider==BatteryProvider.Vxe).Select(x=>x.Key).FirstOrDefault();
  if(receiver==null&&waitingMouse!=null)receiver=waitingMouse.Key;
  var results=await AuraBatteryHid.ScanAsync(true,receiver);
  if(ending||revision!=batteryRevision)return;
  ApplyHidReadings(true,results);
  // Only the mouse needs the shorter charging interval. Leave the USB,
  // Bluetooth, controller and full device scan schedules alone.
  if(FastMousePoll())Defer("Заряд мыши",15000,()=>{
   if(!scanning&&FastMousePoll())Sensor("VXE",()=>ReadMouse(batteryRevision));
  },true);
 }
 void ScanDevices(){
  if(ending)return;
  if(scanning&&workers.Count>0){pendingScan=true;return;}
  bool plugged,charging;
  int? percent=AuraSystemBattery.Laptop(out plugged,out charging);
  if(percent.HasValue){
   Reading("computer","Ноутбук",percent,plugged);
   devices["computer"].ChargingNow=charging;
  }
  else{
   ForgetBattery("computer");
  }
  if(toast!=null&&(game||toastKey!=null&&toastKey!=AgendaToastKey&&!p.On("LowAlerts")))toast.Close();
  foreach(var bar in bars)if(!bar.closed)bar.Battery();
  bool badgeVisible=bars.Any(b=>!b.closed&&C.Widget(b.primary,"Devices"));
  if(deviceList!=null||deviceEvent||badgeVisible||(!game&&(C.On("LowAlerts")||C.Rule("Info")))){
   bool verifyConnections=deviceEvent||deviceList!=null||accessories.Count>0||batteryWatchers.Count<2;
   deviceEvent=false;scanning=true;scanFailed=false;ScanStatus();
   Defer("Ожидание устройств",8000,()=>{
    if(!scanning)return;
    scanning=false;scanFailed=true;ScanStatus();DrawDevices();
    if(pendingScan){pendingScan=false;Defer("Отложенный поиск",150,ScanDevices,true);}
   },true);
   if(!demo&&verifyConnections)Sensor("Bluetooth",RefreshConnections);
   int revision=batteryRevision;
   // Publish a single snapshot after all three USB sources finish. A slow
   // driver can still contribute after the other two have been shown.
   var usb=new UsbScan();
   Action publishUsb=()=>{
    if(ending||revision!=batteryRevision||usb!=currentUsbScan)return;
    ApplyUsb(usb);
   };
   currentUsbScan=usb;
   Defer("Ожидание USB",3000,()=>{
    if(usb.Pending>0&&usb.Pending<3){publishUsb();DrawDevices();SetBadges();}
   },true);
   Sensor("USB",async ()=>{
    try{usb.Power=await Task.Run(new Func<Task<AuraSystemBattery.Reading[]>>(UsbBatteries));}
    finally{if(--usb.Pending==0)publishUsb();}
   });
   Sensor("Gamepad",async ()=>{
    var pads=await Task.Run(()=>ControllerBattery.Scan());
    if(!ending&&revision==batteryRevision)ApplyControllers(pads);
   });
   Sensor("VXE",()=>ReadMouse(revision));
   Sensor("HID",async ()=>{
    try{
     usb.Hid=await AuraBatteryHid.ScanAsync(false);
     if(!ending&&revision==batteryRevision)ApplyHidReadings(false,usb.Hid);
    }finally{if(--usb.Pending==0)publishUsb();}
   });
   Sensor("Windows",async ()=>{
    try{
     usb.Pnp=await AuraSystemBattery.ScanAsync(true);
     if(!ending&&revision==batteryRevision)ApplyWindowsReadings(usb.Pnp);
    }finally{if(--usb.Pending==0)publishUsb();}
   });
   foreach(var bt in accessories.Values.Where(x=>x.Ble&&x.ReadAfter<=DateTime.UtcNow).ToArray())
    Sensor(bt.Key,()=>ReadBluetooth(bt));
   foreach(string id in devices.Keys.Where(k=>(DateTime.UtcNow-devices[k].Updated).TotalMinutes>7).ToArray())ForgetBattery(id);
   foreach(string id in chargingOnly.Keys.Where(k=>(DateTime.UtcNow-chargingOnly[k].Updated).TotalMinutes>7).ToArray())chargingOnly.Remove(id);
  }
  if(workers.Count>0){scanning=true;ScanStatus();}else CompleteScan();
  SetBadges();DrawDevices();
  Defer("Заряд",deviceList!=null?10000:idleSavings?180000:game?120000:C.On("Economy",false)?120000:60000,ScanDevices,true);
 }
 bool IsCharging(Device item){
  return item.Charging||item.Endpoint!=null&&chargingOnly.Values.Any(x=>x.Endpoint==item.Endpoint);
 }
 IEnumerable<Device> ChargingWithoutLevel(){
  return chargingOnly.Values.Where(x=>!devices.ContainsKey(x.Key)&&
   !(x.Provider==BatteryProvider.Usb&&controllers.Any(pad=>devices.ContainsKey(pad.Key)&&UsbPadStatus(pad)==x))&&(x.Endpoint==null||
   !devices.Values.Any(d=>d.Endpoint==x.Endpoint))).GroupBy(x=>x.Endpoint??x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First());
 }
 Device WaitingMouse(){
  if(waitingMouse!=null&&!BatteryInfo(waitingMouse).Hidden)return waitingMouse;
  foreach(var bt in accessories.Values){
   var record=BatteryInfo(bt.Key);
   if(!record.Hidden&&(record.LastKind=="mouse"||BatteryKind(null,bt.Name)=="mouse"))
    return new Device{Key=bt.Key,Name=bt.Name,Kind="mouse",Record=record};
  }
  return null;
 }
 void SetBadges(){
  var badge=devices.Values.Where(x=>!BatteryInfo(x).Hidden).OrderBy(x=>x.Key=="computer"?1:0).ThenBy(x=>x.Value).FirstOrDefault();
  var standby=badge==null?(ChargingWithoutLevel().FirstOrDefault(x=>!BatteryInfo(x).Hidden)??WaitingMouse()):null;
  if(badge==null&&standby==null){
   var pad=hidPads.FirstOrDefault(x=>x.Source=="GameSir"&&(x.Charging||AuraBatteryHid.NovaCable(x.Id))&&!BatteryInfo(PadKey(x)).Hidden);
   if(pad!=null)standby=new Device{Key=PadKey(pad),Name=pad.Name,Kind="pad",Charging=pad.Charging};
  }
  charge=badge==null?"—":badge.LevelText;
  foreach(var b in bars){
   if(b.closed)continue;
   b.Txt("Temperature").Text=temperature;
   b.Btn("Weather").ToolTip=WeatherLabel()+(temperature=="—"?"":"   ·   "+temperature)+(weatherStatus==""?"":"\r\n"+weatherStatus);
   bool duplicate=badge!=null&&badge.Key=="computer"&&(b.Find<Grid>("PowerBox").Visibility==Visibility.Visible||windowsPanel);
   b.Txt("DeviceChargeText").Visibility=V(!duplicate&&badge!=null);
   b.Txt("DeviceChargeText").Text=charge;
   double desired=duplicate||badge==null?36:72;
   if(b.Btn("Devices").Width!=desired){b.Btn("Devices").Width=desired;b.Fit();}
   b.Btn("Devices").ToolTip=badge!=null?DeviceName(badge)+"   ·   "+charge+
    (badge.Millivolts>0?"\n"+badge.MouseReport:""):
    standby!=null?DeviceName(standby)+(standby.Charging?" · Заряжается":" · Жду данные о заряде"):"Заряд устройств";
   var host=b.Find<Viewbox>("DevicePictureHost");
   string kind=badge!=null?DeviceIcon(badge):standby!=null?DeviceIcon(standby):"battery";
   if(!Equals(host.Tag,kind)){
    host.Tag=kind;
    host.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse(BatteryShape(kind)),Width=24,Height=24,Stroke=Brushes.White,StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round};
   }
  }
  ClockInfo();
 }
}
