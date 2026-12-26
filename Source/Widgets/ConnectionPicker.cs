using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
using Windows.Security.Credentials;

internal sealed partial class Aura {
 sealed class WifiSnapshot {
  internal WiFiAdapter adapter;
  internal WiFiAvailableNetwork[] networks;
  internal DateTimeOffset time;
  internal string connected;
 }
 // Different authentication modes can advertise exactly the same SSID.
 static string WifiIdentity(string name,NetworkAuthenticationType auth){
  return String.IsNullOrWhiteSpace(name)?null:name+"|"+auth;
 }
 static string ProfileNetwork(ConnectionProfile profile){
  if(profile==null||!profile.IsWlanConnectionProfile)return null;
  return WifiIdentity(profile.WlanConnectionProfileDetails.GetConnectedSsid(),profile.NetworkSecuritySettings.NetworkAuthenticationType);
 }
 readonly Dictionary<Guid,WifiSnapshot> recentWifi=new Dictionary<Guid,WifiSnapshot>();
 readonly Dictionary<Guid,Task<WifiSnapshot>> wifiJobs=new Dictionary<Guid,Task<WifiSnapshot>>();
 internal static bool RecentWifi(TimeSpan age){return age>=TimeSpan.Zero&&age.TotalSeconds<=30;}
 sealed class ConnectionPicker {
  readonly Aura app;
  readonly Window host;
  readonly StackPanel page;
  readonly List<DeviceWatcher> watchers=new List<DeviceWatcher>();
  readonly Dictionary<string,DeviceInformation> found=new Dictionary<string,DeviceInformation>();
  SwitchTile tile;
  StackPanel rows,expanded;
  TextBlock openArrow;
  TextBlock status;
  PasswordBox password;
  bool wifi,busy,scanning,networkChanged;
  int retries;
  internal void NetworkChanged(){
   if(!wifi||tile.state!=true)return;
   networkChanged=true;
   ScheduleWifi(generation,650);
  }
  void ScheduleWifi(int id,int delay){
   app.Defer("Повторный поиск сетей",delay,()=>{
    if(!Current(id)||tile.state==false)return;
    bool typing=false;
    if(password!=null)using(var secret=password.SecurePassword)typing=secret.Length!=0;
    if(busy||scanning||typing||(expanded!=null&&!networkChanged)){
     ScheduleWifi(id,2000);return;
    }
    if(networkChanged){Refresh();return;}
    ScanWifi(id);
   },true);
  }
  internal bool Busy {get{return busy;}}
  int generation;
  const string Address="System.Devices.Aep.DeviceAddress";
  const string Connected="System.Devices.Aep.IsConnected";
  internal ConnectionPicker(Aura owner,Window window,StackPanel content){app=owner;host=window;page=content;}
  bool Current(int id){return id==generation&&app.card==host;}
  internal void Stop(){
   generation++;scanning=false;networkChanged=false;retries=0;
   foreach(var watcher in watchers)try{
    if(watcher.Status==DeviceWatcherStatus.Started||watcher.Status==DeviceWatcherStatus.EnumerationCompleted)watcher.Stop();
   }catch(InvalidOperationException){}
   watchers.Clear();found.Clear();
   if(password!=null)password.Clear();
   password=null;expanded=null;openArrow=null;busy=false;page.Children.Clear();
  }
  internal void Show(int index,SwitchTile source){wifi=index==0;tile=source;Refresh();}
  void Settings(string section){
   if(app.demo)return;
   app.CloseCard();Open("ms-settings:"+section);
  }
  internal void Refresh(){
   if(busy)return;
   Stop();int id=generation;
   status=Label(page,wifi?"Поиск доступных сетей…":"Поиск устройств рядом…",12);
   status.Opacity=.8;
   rows=new StackPanel();
   Child(page,new ScrollViewer{Content=rows,Template=(ControlTemplate)host.FindResource("SettingsScroll"),Height=296,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   var settings=ActionButton(page,wifi?"Параметры Wi-Fi  ›":"Параметры Bluetooth  ›",()=>Settings(tile.uri));
   settings.Margin=new Thickness(3,10,3,2);settings.FontSize=13;
   if(tile.state==false){
    if(wifi){app.recentWifi.Clear();app.wifiJobs.Clear();}
    status.Text=tile.title+" выключен";
    Label(rows,"Включи "+tile.title+" переключателем вверху, чтобы начать поиск.",13).TextWrapping=TextWrapping.Wrap;
   }else if(app.demo)Samples();
   else if(wifi)ScanWifi(id);
   else StartDiscovery(id);
  }
  void Section(string title){
   var text=Label(rows,title,12,true);text.Foreground=Paint(app.Accent);text.Margin=new Thickness(6,9,0,3);
  }
  void Row(string title,string detail,string glyph,bool active,Action<StackPanel> select){
   var box=Child(rows,new StackPanel());
   var extra=new StackPanel{Margin=new Thickness(8,0,8,7),Visibility=Visibility.Collapsed};
   var mark=Glyph(active?"\uE73E":"\uE70D",12);
   var button=ActionButton(box,"",()=>{
    if(busy)return;
    if(password!=null)password.Clear();password=null;
    var old=expanded;
    if(old!=null){old.Children.Clear();old.Visibility=Visibility.Collapsed;}
    if(openArrow!=null)openArrow.Text="\uE70D";
    openArrow=null;
    expanded=old==extra?null:extra;
    if(expanded!=null){
     if(!active){openArrow=mark;mark.Text="\uE70E";}
     extra.Visibility=Visibility.Visible;select(extra);extra.UpdateLayout();extra.BringIntoView();
    }else if(!wifi&&!app.demo)Schedule(generation);
   });
   box.Children.Add(extra);
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(11,8,11,8);
   button.Background=Paint(active?app.Accent:"#FFFFFF",active?.18:.06);
   HintButton(button,title+" · "+detail);
   var line=new DockPanel();button.Content=line;
   var symbol=Child(line,Glyph(glyph,17));symbol.Width=26;symbol.Margin=new Thickness(0,0,9,0);symbol.Foreground=Paint(app.Accent);
   Child(line,mark);DockPanel.SetDock(mark,Dock.Right);
   var labels=Child(line,new StackPanel());
   Single(labels,title,14,true);
   var sub=Single(labels,detail,12);sub.Opacity=.72;sub.Margin=new Thickness(0,2,0,0);
  }
  void Samples(){
   status.Text=wifi?"Доступные сети":"Подключённые и доступные устройства";
   if(wifi){
    Row("Velora Home","Подключено · Защищено","\uE701",true,p=>ActionButton(p,"Отключиться",()=>{}));
    Row("Studio 5G","Защищено · Сигнал 75%","\uE874",false,p=>Password(p,null,null));
    Row("Coffee Room","Открытая сеть · Сигнал 50%","\uE873",false,p=>ActionButton(p,"Подключиться",()=>{}));
   }else{
    Section("Мои устройства");
    Row("Studio Buds","Подключено","\uE702",true,p=>Label(p,"Подключено"));
    Row("GameSir","Сопряжено","\uE702",false,p=>Label(p,"Сопряжено"));
    Section("Рядом");
    Row("Sound Mini","Готово к сопряжению","\uE702",false,p=>ActionButton(p,"Сопрячь",()=>{}));
   }
  }
  static async Task<WifiSnapshot> ReadWifi(WiFiAdapter adapter){
   try{
    var scan=adapter.ScanAsync();
    var done=new TaskCompletionSource<bool>();
    scan.Completed=(op,result)=>{
     try{op.GetResults();done.TrySetResult(true);}
     catch(UnauthorizedAccessException ex){done.TrySetException(ex);}
     catch{done.TrySetResult(false);}
    };
    if(await Task.WhenAny(done.Task,Task.Delay(9000))!=done.Task&&done.TrySetResult(false)){scan.Cancel();return null;}
    if(!await done.Task)return null;
    var snapshot=new WifiSnapshot{adapter=adapter,time=DateTimeOffset.UtcNow,networks=adapter.NetworkReport.AvailableNetworks.ToArray()};
    try{
     var profile=await Await(adapter.NetworkAdapter.GetConnectedProfileAsync());
     if(profile!=null&&profile.IsWlanConnectionProfile&&profile.GetNetworkConnectivityLevel()!=NetworkConnectivityLevel.None)
      snapshot.connected=ProfileNetwork(profile);
    }catch(UnauthorizedAccessException){throw;}catch(Exception){}
    return snapshot;
   }catch(UnauthorizedAccessException){throw;}
   catch(Exception){return null;}
  }
  async void ReleaseJob(Guid key,Task<WifiSnapshot> job){
   try{await job;}catch(UnauthorizedAccessException){}
   Task<WifiSnapshot> current;
   if(app.wifiJobs.TryGetValue(key,out current)&&current==job)app.wifiJobs.Remove(key);
  }
  async void ScanWifi(int id){
   if(scanning||!Current(id))return;
   scanning=true;
   bool denied=false,success=false;
   var render=new List<Action>();
   try{
    var access=await Await(WiFiAdapter.RequestAccessAsync());
    if(!Current(id))return;
    if(access!=WiFiAccessStatus.Allowed){denied=true;Location();return;}
    var adapters=await Await(WiFiAdapter.FindAllAdaptersAsync());
    if(!Current(id))return;
    if(adapters.Count==0){status.Text="Не найден адаптер Wi-Fi.";return;}
    var reports=new Dictionary<Guid,WifiSnapshot>();
    var jobs=new Dictionary<Guid,Task<WifiSnapshot>>();
    foreach(var device in adapters){
     var key=device.NetworkAdapter.NetworkAdapterId;
     Task<WifiSnapshot> job;
     if(!app.wifiJobs.TryGetValue(key,out job)||job.IsCompleted){
      job=ReadWifi(device);app.wifiJobs[key]=job;
      ReleaseJob(key,job);
     }
     jobs[key]=job;
     WifiSnapshot last;
     if(app.recentWifi.TryGetValue(key,out last)){
      if(RecentWifi(DateTimeOffset.UtcNow-last.time))
       reports[key]=new WifiSnapshot{adapter=last.adapter,networks=last.networks};
      else app.recentWifi.Remove(key);
     }
     try{
      var report=device.NetworkReport;
      if(report.AvailableNetworks.Count>0&&RecentWifi(DateTimeOffset.UtcNow-report.Timestamp))
       reports[key]=new WifiSnapshot{adapter=device,networks=report.AvailableNetworks.ToArray()};

     }catch(Exception){}
    }
    var saved=new HashSet<string>(StringComparer.Ordinal);
    try{
     foreach(var known in NetworkInformation.GetConnectionProfiles())try{
      string key=ProfileNetwork(known);
      if(key==null)continue;
      saved.Add(key);
      WifiSnapshot report;
      if(known.NetworkAdapter!=null&&reports.TryGetValue(known.NetworkAdapter.NetworkAdapterId,out report)&&known.GetNetworkConnectivityLevel()!=NetworkConnectivityLevel.None)
       report.connected=key;
     }catch(Exception){/* A removed adapter must not hide the remaining profiles. */}
    }catch(Exception){}
    bool fresh=false;
    while(true){
     if(!Current(id)||busy)return;
     if(expanded!=null){status.Text="Выбор сети";return;}
     var seen=new HashSet<string>(StringComparer.Ordinal);
     render.Clear();
     // Sort across adapters before deduplication so a cached copy from
     // another adapter never wins over the actual connected network.
     foreach(var match in reports.Values.SelectMany(entry=>entry.networks.Select(n=>new{
      report=entry,network=n,key=WifiIdentity(n.Ssid,n.SecuritySettings.NetworkAuthenticationType)
     })).Where(x=>x.key!=null).OrderByDescending(x=>x.report.connected==x.key).ThenByDescending(x=>x.network.SignalBars)){
      if(!seen.Add(match.key))continue;
      var adapter=match.report.adapter;
      var network=match.network;
      bool active=match.report.connected==match.key;
      bool secured=network.SecuritySettings.NetworkEncryptionType!=NetworkEncryptionType.None;
      string description=(active?"Подключено · ":"")+(secured?"Защищено":"Открытая сеть")+" · "+Math.Min(100,25*network.SignalBars)+"%";
      render.Add(()=>Row(network.Ssid,description,new[]{"\uE871","\uE872","\uE873","\uE874","\uE701"}[Math.Min(4,(int)network.SignalBars)],active,p=>{
       if(active)ActionButton(p,"Отключиться",()=>{adapter.Disconnect();status.Text="Отключение…";app.Defer("Отключение Wi-Fi",800,()=>{if(Current(id))Refresh();},true);});
       else{
        if(!secured||saved.Contains(match.key))ActionButton(p,secured?"Подключиться по сохранённому профилю":"Подключиться",()=>Connect(adapter,network,null));
        if(secured)Password(p,adapter,network);
       }
      }));
     }
     if(render.Count>0||jobs.Count==0){
      rows.Children.Clear();
      foreach(var draw in render)draw();
      success=fresh&&seen.Count>0;
      status.Text=jobs.Count>0?"Обновление сетей…":!fresh?"Повторяем поиск…":seen.Count==0?"Сети не найдены. Обнови список.":"Доступно сетей · "+seen.Count;
     }
     if(jobs.Count==0)break;
     var completed=await Task.WhenAny(jobs.Values);
     if(!Current(id))return;
     var key=jobs.First(x=>x.Value==completed).Key;
     jobs.Remove(key);
     var result=await completed;
     if(result!=null){
      fresh=true;reports[key]=result;app.recentWifi[key]=result;
     }else reports.Remove(key);
    }
   }catch(UnauthorizedAccessException){denied=true;if(Current(id))Location();}
   catch(Exception){if(Current(id))status.Text="Не удалось обновить сети. Повторяем поиск…";}
   finally{
    if(Current(id)){
     scanning=false;
     if(success)retries=0;
     if(!denied)ScheduleWifi(id,networkChanged?500:!success&&retries++<3?2200:18000);
    }
   }
  }
  void Location(){
   rows.Children.Clear();app.recentWifi.Clear();
   status.Text="Windows ограничила поиск сетей. Проверь доступ к геолокации для классических приложений.";
   ActionButton(rows,"Параметры геолокации",()=>Settings("privacy-location"));
  }
  void Password(StackPanel panel,WiFiAdapter adapter,WiFiAvailableNetwork network){
   Label(panel,"Пароль сети",12);
   var frame=Child(panel,new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=Paint(app.Accent,.48),Background=Paint("#12FFFFFF"),Margin=new Thickness(3)});
   var input=password=new PasswordBox{Background=Brushes.Transparent,Foreground=Brushes.White,CaretBrush=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(8),MaxLength=64};
   frame.Child=input;System.Windows.Automation.AutomationProperties.SetName(input,"Пароль сети");
   var join=ActionButton(panel,"Подключиться",()=>{if(!app.demo)Connect(adapter,network,input);});
   join.IsEnabled=false;input.PasswordChanged+=delegate{using(var secret=input.SecurePassword)join.IsEnabled=secret.Length>0;};
   input.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&join.IsEnabled){e.Handled=true;join.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  }
  async void Connect(WiFiAdapter adapter,WiFiAvailableNetwork network,PasswordBox input){
   if(busy)return;
   int id=generation;busy=true;status.Text="Подключение…";
   try{
    var op=input==null?adapter.ConnectAsync(network,network.SecuritySettings.NetworkEncryptionType==NetworkEncryptionType.None?WiFiReconnectionKind.Manual:WiFiReconnectionKind.Automatic):
     adapter.ConnectAsync(network,WiFiReconnectionKind.Automatic,new PasswordCredential{Password=input.Password});
    if(input!=null)input.Clear();
    var result=await Await(op);
    if(!Current(id))return;
    busy=false;
    if(result.ConnectionStatus==WiFiConnectionStatus.Success)Refresh();
    else status.Text=input==null?"Не удалось подключиться. Проверь пароль или параметры сети.":"Проверь пароль и повтори попытку.";
   }catch(Exception){if(Current(id))status.Text="Подключение недоступно. Проверь параметры Wi-Fi.";}
   finally{if(Current(id))busy=false;}
  }
  void StartDiscovery(int id){
   Schedule(id,true);
   try{
    foreach(bool paired in new[]{true,false})foreach(string filter in new[]{
     BluetoothDevice.GetDeviceSelectorFromPairingState(paired),BluetoothLEDevice.GetDeviceSelectorFromPairingState(paired)}){
     var watcher=DeviceInformation.CreateWatcher(filter,new[]{Connected,Address},DeviceInformationKind.AssociationEndpoint);
     watchers.Add(watcher);
     watcher.Added+=(s,d)=>app.Post(()=>{if(Current(id)){found[d.Id]=d;Schedule(id);}});
     watcher.Updated+=(s,d)=>app.Post(()=>{
      DeviceInformation item;
      if(Current(id)&&found.TryGetValue(d.Id,out item)){
       bool online=Online(item);item.Update(d);
       if(online!=Online(item)&&!busy)expanded=null;
       Schedule(id);
      }
     });
     watcher.Removed+=(s,d)=>app.Post(()=>{if(Current(id)&&found.Remove(d.Id)){if(!busy)expanded=null;Schedule(id);}});
     watcher.Stopped+=(s,e)=>app.Post(()=>{
      if(Current(id)&&s.Status==DeviceWatcherStatus.Aborted)RetryBluetooth(id);
     });
     watcher.Start();
    }
    app.Defer("Поиск Bluetooth",15000,()=>{
     if(!Current(id))return;
     // Keep watchers alive until the user leaves this page.
     if(watchers.Any(w=>w.Status==DeviceWatcherStatus.Aborted)&&!busy&&expanded==null){Refresh();return;}
     if(!busy&&expanded==null)RenderDevices(true);
    },true);
   }catch(Exception){status.Text="Поиск недоступен. Проверь Bluetooth в Windows.";RetryBluetooth(id);}
  }
  void RetryBluetooth(int id){
   app.Defer("Повтор Bluetooth",5000,()=>{if(Current(id)&&!busy&&expanded==null)Refresh();},true);
  }
  void Schedule(int id,bool replace=false){
   app.Defer("Список Bluetooth",240,()=>{if(Current(id)&&!busy&&expanded==null)RenderDevices(false);},replace);
  }
  static bool Online(DeviceInformation item){
   object value;return item.Properties.TryGetValue(Connected,out value)&&true.Equals(value);
  }
  void RenderDevices(bool complete){
   openArrow=null;rows.Children.Clear();
   var devices=found.Values.Where(d=>!String.IsNullOrWhiteSpace(d.Name)&&(d.Pairing.IsPaired||d.Pairing.CanPair))
    .OrderByDescending(Online).ThenBy(d=>d.Name).ToList();
   status.Text=complete?(devices.Count==0?"Устройства не найдены. Включи режим сопряжения.":"Найдено устройств · "+devices.Count):"Поиск устройств рядом…";
   foreach(bool paired in new[]{true,false}){
    var group=devices.Where(d=>d.Pairing.IsPaired==paired).ToList();
    if(group.Count==0)continue;
    Section(paired?"Мои устройства":"Рядом");
    foreach(var d in group){
     bool online=Online(d);
     Row(d.Name,online?"Подключено":paired?"Сопряжено":"Готово к сопряжению","\uE702",online,p=>{
      if(!paired)ActionButton(p,"Сопрячь",()=>Pair(d));
      else{
       object value;
       if(d.Properties.TryGetValue(Address,out value)&&value is string)
        AudioOptions(p,((string)value).Replace(":","").Replace("-",""),online);
       ActionButton(p,"Управление в Windows  ›",()=>Settings("bluetooth"));
      }
     });
    }
   }
  }
  async void AudioOptions(StackPanel panel,string address,bool online){
   int id=generation;
   try{
    string endpoint=await Task.Run(()=>AuraAudio.BluetoothOutput(address,null));
    if(endpoint==null||!Current(id)||expanded!=panel)return;
    var button=ActionButton(null,online?"Отключить звук Bluetooth":"Подключить",async ()=>{
     if(busy||!Current(id))return;
     busy=true;
     try{
      status.Text=online?"Отключение…":"Подключение…";
      var result=await Task.Run(()=>AuraAudio.BluetoothOutput(address,!online));
      if(!Current(id))return;
      if(result==null){status.Text="Драйвер не поддерживает команду. Открой параметры Bluetooth.";return;}
      await Task.Delay(1500);
      if(Current(id)){busy=false;Refresh();}
     }catch(Exception){if(Current(id))status.Text="Не удалось переключить устройство.";}
     finally{if(Current(id))busy=false;}
    });
    panel.Children.Insert(0,button);
    if(online){
     var output=AuraAudio.Devices(false).FirstOrDefault(o=>o.Id==endpoint);
     if(output!=null){
      var use=ActionButton(panel,output.Current?"Используется для звука":"Вывести звук на устройство",()=>{AuraAudio.ChooseDevice(endpoint);Refresh();});
      use.IsEnabled=!output.Current;
     }
    }
    panel.BringIntoView();
   }catch(Exception){if(Current(id))status.Text="Управление звуком недоступно.";}
  }
  async void Pair(DeviceInformation device){
   if(busy)return;
   busy=true;int id=generation;status.Text="Подтверди сопряжение в Windows…";
   try{
    var result=await Await(device.Pairing.PairAsync());
    if(!Current(id))return;
    busy=false;
    if(result.Status==DevicePairingResultStatus.Paired||result.Status==DevicePairingResultStatus.AlreadyPaired)Refresh();
    else status.Text="Сопряжение не завершено. Проверь устройство и попробуй снова.";
   }catch(Exception){if(Current(id))status.Text="Не удалось выполнить сопряжение. Открой параметры Bluetooth.";}
   finally{if(Current(id))busy=false;}
  }
 }
}
