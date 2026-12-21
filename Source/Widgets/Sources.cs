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
 sealed class Device {public string Name,Key;public int Value;public bool Charging;public DateTime Updated;}
 readonly Dictionary<string,Device> devices=new Dictionary<string,Device>();
 readonly HashSet<string> alerts=new HashSet<string>(),workers=new HashSet<string>();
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
  scanButton.Content=scanning?"Поиск…":"Найти устройства";
  scanStatus.Text=scanning?"Проверяю подключённые устройства…":scanFailed?"Часть устройств не ответила. Повтори поиск.":"Проверено в "+lastScan.ToLocalTime().ToLongTimeString();
 }
 void CompleteScan(){
  if(workers.Count!=0||ending)return;
  scanning=false;lastScan=DateTime.UtcNow;ScanStatus();
 }
 void ForgetBattery(string id){
  devices.Remove(id);alerts.Remove(id);
  if(toast!=null&&toastKey==id)toast.Close();
 }
 bool HasHidReading(ControllerBattery.Pad pad){
  if(hidPads.Any(x=>x.Source=="GameSir"&&pad.Matches(x.Id)))return true;
  return hidPads.Count(x=>pad.Matches(x.Id))==1&&controllers.Count(x=>x.Hardware==pad.Hardware)==1&&
   hidPads.Any(x=>pad.Matches(x.Id)&&x.Percent.HasValue);
 }
 void ApplyControllers(List<ControllerBattery.Pad> found){
  controllers=found;
  var measured=found.Where(x=>x.Percent.HasValue&&!HasHidReading(x)).ToList();
  foreach(var id in devices.Keys.Where(k=>k.StartsWith("pad:")&&!measured.Any(x=>x.Key==k)).ToArray())ForgetBattery(id);
  foreach(var pad in measured)Reading(pad.Key,pad.Name,pad.Percent,pad.Charging);
 }
 void ApplyHidPads(List<AuraBatteryHid.Reading> found){
  foreach(var old in hidPads)if(!found.Any(x=>x.Id==old.Id&&x.Percent.HasValue))ForgetBattery(old.Id);
  if(found.Any(x=>x.Source=="GameSir"))
   found.RemoveAll(x=>x.Source!="GameSir"&&x.Id.StartsWith(@"hid\vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase));
  hidPads=found;
  foreach(var r in found)Reading(r.Id,r.Name,r.Percent,r.Charging);
  ApplyControllers(controllers);
 }

 Window toast;
 void BatteryCard(FrameworkElement target){
  var box=Card(target,"Заряд устройств");if(box==null)return;
  var actions=Child(box,new DockPanel{Margin=new Thickness(0,0,0,3)});
  var bluetooth=ActionButton(actions,"Bluetooth",()=>Open("ms-settings:bluetooth"));
  DockPanel.SetDock(bluetooth,Dock.Right);
  scanButton=ActionButton(actions,"Найти устройства",ScanDevices);
  scanButton.Background=Paint(Accent,.24);
  scanStatus=Label(box,"",12);scanStatus.Opacity=.8;
  deviceList=Child(box,new StackPanel());
  card.Closed+=delegate{deviceList=null;scanButton=null;scanStatus=null;};
  ScanDevices();
 }
 void DrawDevices(){
  if(deviceList==null)return;
  deviceList.Children.Clear();
  foreach(var device in devices.Values.OrderBy(x=>x.Key!="computer").ThenBy(x=>x.Name)){
   var row=Child(deviceList,new DockPanel());
   var n=Label(row,device.Value+"%"+(device.Charging?(device.Key=="computer"?" · от сети":" ↑"):""),15,true);DockPanel.SetDock(n,Dock.Right);
   n.Foreground=AuraSystemBattery.Low(device.Value,Profile.Threshold(C.studio,device.Key),device.Charging)?Brushes.LightCoral:Paint(Accent);
   Label(row,device.Name);
   var bar=Child(deviceList,new ProgressBar{Maximum=100,Value=device.Value,Height=4,Foreground=n.Foreground,Background=Paint("#19FFFFFF"),BorderThickness=new Thickness(0),Margin=new Thickness(5,2,5,12)});
   if((DateTime.UtcNow-device.Updated).TotalMinutes>2)bar.ToolTip="Последние данные · "+device.Updated.ToLocalTime().ToShortTimeString();
  }
  foreach(var receiver in hidPads.Where(x=>x.Source=="GameSir"&&!x.Percent.HasValue)){
   var receiverRow=Child(deviceList,new DockPanel());
   var state=Label(receiverRow,receiver.Charging?"Заряжается":"Нет ответа",13,true);
   DockPanel.SetDock(state,Dock.Right);state.Foreground=Paint(Accent);
   Label(receiverRow,receiver.Name,14,true);
   if(!receiver.Charging)Label(deviceList,receiver.Status,12).Opacity=.78;
  }
  var pads=controllers;
  if(controllers.Count==0){
   pads=hidPads.Where(x=>x.Source!="GameSir"&&!x.Percent.HasValue).Select(x=>new ControllerBattery.Pad{Name=x.Name,Details="HID · "+x.Id.Split('\\').Skip(1).FirstOrDefault()}).ToList();
  }
  foreach(var pad in pads){
   if(HasHidReading(pad))continue;
   if(pad.Percent.HasValue||devices.Values.Any(d=>String.Equals(d.Name,pad.Name,StringComparison.OrdinalIgnoreCase)))continue;
   var line=Child(deviceList,new DockPanel());
   var level=Label(line,pad.Level??"Нет данных",13,true);
   DockPanel.SetDock(level,Dock.Right);level.Foreground=Paint(Accent);
   Label(line,pad.Name,14,true);
   var info=Label(deviceList,pad.Level!=null?"XInput передаёт только уровень заряда.":
    pad.Wired?"Windows видит проводное подключение. Заряд недоступен.":
    pad.Xbox360?"В режиме Xbox 360 точный заряд не подтверждён.":"Геймпад обнаружен. В этом режиме Windows не сообщает заряд.",12);
   info.Opacity=.78;
   var detail=Label(deviceList,pad.Details,11);detail.Opacity=.7;
  }
  if(devices.Count==0&&pads.Count==0&&hidPads.Count==0&&!scanning)Label(deviceList,"Нет данных о заряде. Включи устройство и повтори поиск.");
 }
 void Reading(string id,string name,int? value,bool charging){
  if(ending||string.IsNullOrEmpty(id)||!value.HasValue||value<0||value>100)return;
  devices[id]=new Device{Key=id,Name=String.IsNullOrWhiteSpace(name)?"Устройство":name.Trim(),Value=value.Value,Charging=charging,Updated=DateTime.UtcNow};
  int limit=Profile.Threshold(p.studio,id);
  if(AuraSystemBattery.Rearm(value.Value,limit,charging))alerts.Remove(id);
  if(toast!=null&&toastKey==id&&!AuraSystemBattery.Low(value.Value,limit,charging))toast.Close();
  if(AuraSystemBattery.Low(value.Value,limit,charging)&&!alerts.Contains(id))
   Defer("Предупреждение о заряде",250,ShowLowBattery);
 }
 string toastKey;
 void ShowLowBattery(){
  if(ending||demo||checking||game||!p.On("LowAlerts")||toast!=null)return;
  var item=devices.Values.Where(x=>!alerts.Contains(x.Key)&&
   AuraSystemBattery.Low(x.Value,Profile.Threshold(p.studio,x.Key),x.Charging)&&
   (DateTime.UtcNow-x.Updated).TotalMinutes<3).OrderBy(x=>x.Value).FirstOrDefault();
  if(item==null||AuraDesk.QuietMode())return;
  var bar=bars.FirstOrDefault(x=>x.primary&&!x.closed&&x.w.IsLoaded);
  if(bar==null)return;
  var d=bar.d;
  double dpi=PresentationSource.FromVisual(bar.w).CompositionTarget.TransformToDevice.M11;
  int bottom=Math.Min(d.Bottom,d.WorkBottom);
  if(!bar.hidden)bottom=Math.Min(bottom,(int)bar.w.PointToScreen(new Point(0,20)).Y);
  double width=Math.Min(344,(d.WorkRight-d.WorkLeft)/dpi-32);
  const int height=102;
  if(width<252||bottom-d.WorkTop<(height+20)*dpi)return;
  var w=Frame("Низкий заряд",width);
  w.SizeToContent=SizeToContent.Manual;w.Height=height;
  w.ShowActivated=false;w.AllowsTransparency=true;w.Background=Brushes.Transparent;
  w.SourceInitialized+=delegate{AuraDesk.PanelStyle(new WindowInteropHelper(w).Handle);};
  var ink=Paint(item.Value<=5?"#FF8893":"#FFC477");
  var shell=new Border{Background=Paint(Surface),CornerRadius=new CornerRadius(18),BorderThickness=new Thickness(1),BorderBrush=Paint("#FFFFFF",.15)};
  w.Content=shell;
  var layout=new DockPanel{Margin=new Thickness(15,12,12,12)};shell.Child=layout;
  var close=Mini(layout,"\uE711","Закрыть уведомление",()=>w.Close());
  close.Width=27;close.VerticalAlignment=VerticalAlignment.Top;close.Background=Brushes.Transparent;close.Focusable=false;DockPanel.SetDock(close,Dock.Right);
  var badge=Child(layout,new Border{Width=40,Height=40,Margin=new Thickness(0,3,12,0),VerticalAlignment=VerticalAlignment.Top,CornerRadius=new CornerRadius(13),Background=Paint(item.Value<=5?"#FF8893":"#FFC477",.13)});
  DockPanel.SetDock(badge,Dock.Left);
  badge.Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 1,3 L 18,3 Q 20,3 20,5 L 20,13 Q 20,15 18,15 L 2,15 Q 0,15 0,13 L 0,5 Q 0,3 1,3 Z M 23,7 L 23,11 M 4,7 L 4,11"),Stroke=ink,StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var body=Child(layout,new StackPanel{Margin=new Thickness(0,2,7,0)});
  Child(body,new TextBlock{Text="Низкий заряд",Foreground=ink,FontSize=13,FontWeight=FontWeights.SemiBold});
  var line=Child(body,new DockPanel{Margin=new Thickness(0,5,0,10)});
  var level=Child(line,new TextBlock{Text=item.Value+"%",FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(8,0,0,0)});DockPanel.SetDock(level,Dock.Right);
  Child(line,new TextBlock{Text=item.Name,ToolTip=item.Name,FontSize=15,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
  var track=Child(body,new Border{Height=5,CornerRadius=new CornerRadius(3),Background=Paint("#FFFFFF",.14)});
  var fill=new Border{Background=ink,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left};
  track.Child=fill;track.SizeChanged+=delegate{fill.Width=track.ActualWidth*item.Value/100d;};
  double right=Math.Min(d.Right,d.WorkRight);
  w.Left=right/dpi-width-16;w.Top=bottom/dpi-height-14;
  bool animate=Effects&&SystemParameters.ClientAreaAnimation;
  shell.Opacity=0;
  w.ContentRendered+=delegate{
   if(toast!=w)return;
   int ww=(int)Math.Ceiling(width*dpi),hh=(int)Math.Ceiling(height*dpi);
   AuraDesk.Place(new WindowInteropHelper(w).Handle,(int)(right-16*dpi)-ww,bottom-(int)(14*dpi)-hh,ww,hh);
   if(animate)RevealStart(shell,9,195);else shell.Opacity=1;
  };
  w.Closed+=delegate{
   if(toast!=w)return;
   toast=null;toastKey=null;
   Defer("Следующее уведомление",320,ShowLowBattery,true);
  };
  toast=w;toastKey=item.Key;
  try{w.Show();alerts.Add(item.Key);}
  catch(Exception ex){Log(ex);toast=null;toastKey=null;return;}
  Defer("Уведомление",6000,()=>{if(toast==w)w.Close();},true);
 }
 async void Sensor(string key,Func<Task> read){
  if(!workers.Add(key))return;
  try{await read();}catch(Exception e){scanFailed=true;Log(e);}finally{
   workers.Remove(key);if(!ending){CompleteScan();DrawDevices();SetBadges();}
  }
 }
 void ScanDevices(){
  if(ending)return;
  bool plugged;
  int? percent=AuraSystemBattery.Laptop(out plugged);
  if(percent.HasValue)Reading("computer","Ноутбук",percent,plugged);
  else{
   devices.Remove("computer");
   if(toast!=null&&toastKey=="computer")toast.Close();
  }
  if(toast!=null&&(game||!p.On("LowAlerts")))toast.Close();
  foreach(var bar in bars)if(!bar.closed)bar.Battery();
  if(deviceList!=null||(!game&&(C.On("LowAlerts")||C.On("SeeDevices")||C.On("ExtDevices")||C.Rule("Info")))){
   scanning=true;scanFailed=false;ScanStatus();
   Defer("Ожидание устройств",8000,()=>{
    if(!scanning)return;
    scanning=false;scanFailed=true;ScanStatus();DrawDevices();
   },true);
   Sensor("Gamepad",async ()=>{
    var pads=await Task.Run(()=>ControllerBattery.Scan());
    if(!ending)ApplyControllers(pads);
   });
   foreach(bool special in new[]{true,false}){
    Sensor(special?"VXE":"HID",async ()=>{
     var results=await AuraBatteryHid.ScanAsync(special);
     if(!special){
      ApplyHidPads(results.Where(r=>r.Source=="Gamepad HID"||r.Source=="GameSir").ToList());
     }
     foreach(var r in results){
      if(r.Source=="Gamepad HID"||r.Source=="GameSir")continue;
      Reading(r.Id,r.Name,r.Percent,r.Charging);
     }
    });
   }
   Sensor("Windows",async ()=>{
    foreach(var r in await AuraSystemBattery.ScanAsync(true)){
     if(ControllerBattery.Is360(r.Name,r.Id)&&r.Percent==100||r.Id.IndexOf("vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase)>=0)continue;
     Reading(r.Id,r.Name,r.Percent,r.Charging);
    }
   });
   foreach(string id in devices.Keys.Where(k=>(DateTime.UtcNow-devices[k].Updated).TotalMinutes>7).ToArray())devices.Remove(id);
  }
  if(workers.Count>0){scanning=true;ScanStatus();}else CompleteScan();
  SetBadges();DrawDevices();
  Defer("Заряд",deviceList!=null?20000:game?120000:C.On("Economy",false)?120000:60000,ScanDevices,true);
 }
 void SetBadges(){
  var badge=devices.Values.OrderBy(x=>x.Key=="computer"?1:0).ThenBy(x=>x.Value).FirstOrDefault();
  charge=badge==null?"—":badge.Value+"%";
  foreach(var b in bars){
   b.Txt("Temperature").Text=temperature;
   b.Btn("Weather").ToolTip=WeatherLabel()+(temperature=="—"?"":"   ·   "+temperature)+(weatherStatus==""?"":"\r\n"+weatherStatus);
   bool duplicate=badge!=null&&badge.Key=="computer"&&(b.Find<Grid>("PowerBox").Visibility==Visibility.Visible||windowsPanel);
   b.Txt("DeviceChargeText").Visibility=V(!duplicate&&badge!=null);
   b.Txt("DeviceChargeText").Text=charge;
   double desired=duplicate||badge==null?36:72;
   if(b.Btn("Devices").Width!=desired){b.Btn("Devices").Width=desired;b.Fit();}
   b.Btn("Devices").ToolTip=badge==null?"Заряд устройств":badge.Name+"   ·   "+charge;
   var host=b.Find<Viewbox>("DevicePictureHost");if(host.Child==null)host.Child=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text="\uE962",Foreground=Brushes.White};
  }
  ClockInfo();
 }
}
