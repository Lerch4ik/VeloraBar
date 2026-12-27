using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

internal sealed partial class Aura {
 sealed class Accessory {
  internal string Id,Address,Name;
  internal bool Ble;
  internal Guid Container;
  internal DateTime ReadAfter;
  internal string Key{get{return "bt:"+(Address??Id);}}
 }
 readonly Dictionary<string,Accessory> accessories=new Dictionary<string,Accessory>();
 readonly List<DeviceWatcher> batteryWatchers=new List<DeviceWatcher>();
 bool pendingScan,deviceEvent;
 int batteryRevision;
 const string OnlineKey="System.Devices.Aep.IsConnected";
 const string ContainerKey="System.Devices.Aep.ContainerId";
 static readonly string[] endpointProperties={AddressKey,OnlineKey,ContainerKey};
 static readonly Guid computerContainer=new Guid("00000000-0000-0000-ffff-ffffffffffff");
 const string AddressKey="System.Devices.Aep.DeviceAddress";
 internal static string BatteryAddress(string address){
  if(String.IsNullOrEmpty(address))return null;
  var value=address.Replace(":","").Replace("-","").ToLowerInvariant();
  return value.Length==12&&value!="000000000000"&&value.All(Uri.IsHexDigit)?value:null;
 }
 static string RemoteAddress(string address,string id){
  string value=BatteryAddress(address);
  if(value!=null||String.IsNullOrEmpty(id))return value;
  // AEP IDs contain local-remote addresses. Never match the radio's MAC.
  int split=id.LastIndexOf('-');
  return split<0?null:BatteryAddress(id.Substring(split+1));
 }
 static string ConnectedSelector(bool ble){
  return ble?BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)
            :BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
 }
 static Accessory Endpoint(DeviceInformation item,bool ble){
  object connected,address,container;
  // Selectors already require Connected. Explicit false overrides a stale Added event.
  if(item.Properties.TryGetValue(OnlineKey,out connected)&&false.Equals(connected))return null;
  item.Properties.TryGetValue(AddressKey,out address);item.Properties.TryGetValue(ContainerKey,out container);
  return new Accessory{Id=item.Id,Ble=ble,Name=item.Name,Address=RemoteAddress(address as string,item.Id),
   Container=container is Guid?(Guid)container:Guid.Empty};
 }
 bool UpdateEndpoint(string id,Accessory next){
  Accessory old;
  if(accessories.TryGetValue(id,out old)){
   if(next!=null&&next.Key==old.Key&&next.Name==old.Name&&next.Container==old.Container&&next.Ble==old.Ble)return false;
   accessories.Remove(id);
  }else if(next==null)return false;
  if(next!=null)accessories[id]=next;
  if(old!=null&&!accessories.Values.Any(x=>x.Key==old.Key)){
   foreach(var key in devices.Values.Where(x=>x.Endpoint==old.Key).Select(x=>x.Key).ToArray())ForgetBattery(key);
  }
  batteryRevision++;
  return true;
 }
 void EndpointChanged(string id,Accessory next){
  if(UpdateEndpoint(id,next)){
   DrawDevices();SetBadges();DeviceChanged();
  }else if(next==null){
   // A removal can arrive while the first enumeration is still in flight.
   // Invalidate that snapshot even if no Added callback has run yet.
   batteryRevision++;DeviceChanged();
  }
 }
 void WatchBatteries(){
  if(demo||ending||checking)return;
  StopWatchingBatteries();
  int generation=++watcherGeneration;
  foreach(bool ble in new[]{true,false})StartBatteryWatcher(ble,generation);
 }
 int watcherGeneration;
 void StartBatteryWatcher(bool ble,int generation){
  if(ending)return;
  DeviceWatcher watch=null;
  try{
   watch=DeviceInformation.CreateWatcher(ConnectedSelector(ble),endpointProperties,DeviceInformationKind.AssociationEndpoint);
   batteryWatchers.Add(watch);
   watch.Added+=(s,d)=>Post(()=>{
    if(ending||!batteryWatchers.Contains(watch))return;
    EndpointChanged(d.Id,Endpoint(d,ble));
   });
   watch.Updated+=(s,d)=>Post(()=>{
    Accessory device;object value;
    if(ending||!batteryWatchers.Contains(watch))return;
    // Updates contain only changed properties. A name change is not a disconnect.
    if(d.Properties.TryGetValue(OnlineKey,out value)&&false.Equals(value)){EndpointChanged(d.Id,null);return;}
    if(!accessories.TryGetValue(d.Id,out device)){
     if(true.Equals(value))DeviceChanged();
     return;
    }
    var next=new Accessory{Id=device.Id,Name=device.Name,Address=device.Address,Container=device.Container,Ble=ble};
    if(d.Properties.TryGetValue("System.ItemNameDisplay",out value)&&!String.IsNullOrWhiteSpace(value as string))next.Name=(string)value;
    if(d.Properties.TryGetValue(AddressKey,out value))next.Address=RemoteAddress(value as string,d.Id)??device.Address;
    if(d.Properties.TryGetValue(ContainerKey,out value)&&value is Guid)next.Container=(Guid)value;
    EndpointChanged(d.Id,next);
   });
   watch.Removed+=(s,d)=>Post(()=>{
    if(!ending&&batteryWatchers.Contains(watch))EndpointChanged(d.Id,null);
   });
   watch.Stopped+=(s,e)=>Post(()=>{
    if(ending||watch.Status!=DeviceWatcherStatus.Aborted||!batteryWatchers.Remove(watch))return;
    // Do not tear down the other transport while its watcher is healthy.
    DeviceChanged();
    Defer(ble?"Перезапуск BLE":"Перезапуск Bluetooth",30000,()=>{
     if(!ending&&generation==watcherGeneration)StartBatteryWatcher(ble,generation);
    },true);
   });
   watch.Start();
  }catch(Exception e){batteryWatchers.Remove(watch);Log(e);}
 }
 void StopWatchingBatteries(){
  foreach(var watcher in batteryWatchers)try{
   if(watcher.Status==DeviceWatcherStatus.Started||watcher.Status==DeviceWatcherStatus.EnumerationCompleted)watcher.Stop();
  }catch(Exception e){Log(e);}
  batteryWatchers.Clear();
  batteryRevision++;
  foreach(var id in accessories.Keys.ToArray())UpdateEndpoint(id,null);
  if(!ending){DrawDevices();SetBadges();}
 }
 // Reconcile missed watcher events without letting an old snapshot undo a
 // newer disconnect. Only a successful enumeration can remove an endpoint.
 bool ApplyConnections(int revision,bool ble,List<Accessory> online){
  if(ending||revision!=batteryRevision)return false;
  bool changed=false;
  foreach(var item in online)changed|=UpdateEndpoint(item.Id,item);
  foreach(var id in accessories.Values.Where(a=>a.Ble==ble&&!online.Any(x=>x.Id==a.Id)).Select(a=>a.Id).ToArray())
   changed|=UpdateEndpoint(id,null);
  return changed;
 }
 async Task RefreshConnections(){
  foreach(bool ble in new[]{false,true}){
   int revision=batteryRevision;
   var result=await Await(DeviceInformation.FindAllAsync(ConnectedSelector(ble),endpointProperties,DeviceInformationKind.AssociationEndpoint));
   if(ending)return;
   if(ApplyConnections(revision,ble,result.Select(x=>Endpoint(x,ble)).Where(x=>x!=null).ToList())){
    DrawDevices();SetBadges();DeviceChanged();
   }
  }
 }
 void DeviceChanged(){
  if(ending||demo||checking)return;
  // Batch the device interfaces of a receiver. A second pass catches late drivers.
  Action scan=()=>{deviceEvent=true;ScanDevices();};
  Defer("Изменение устройств",650,scan,true);
  Defer("Повторный поиск устройств",5000,scan,true);
 }
 // One physical device can have both classic Bluetooth and BLE endpoints.
 // Match the address rather than whichever watcher happened to run first.
 Accessory Wireless(string key,AuraSystemBattery.BluetoothLink link){
  if(key.StartsWith("bt:",StringComparison.OrdinalIgnoreCase))
   return accessories.Values.FirstOrDefault(x=>String.Equals(x.Key,key,StringComparison.OrdinalIgnoreCase));
  var path=link==null?key:link.Path;
  var found=accessories.Values.FirstOrDefault(x=>AuraAudio.MatchesBluetooth(path,x.Address));
  if(found!=null||link==null||link.Container==Guid.Empty||link.Container==computerContainer)return found;
  return accessories.Values.FirstOrDefault(x=>x.Container==link.Container);
 }
 string NativeBatteryKey(Accessory device){
  return devices.Values.Where(x=>x.Endpoint==device.Key&&!x.Key.StartsWith("bt:",StringComparison.OrdinalIgnoreCase))
   .Select(x=>x.Key).FirstOrDefault();
 }
 static async Task<int?> BlePercent(string id){
  // Read only the standard Battery Level of an already connected, paired device.
  using(var peer=await Await(BluetoothLEDevice.FromIdAsync(id))){
   if(peer==null||peer.ConnectionStatus!=BluetoothConnectionStatus.Connected||!peer.DeviceInformation.Pairing.IsPaired)return null;
   var result=await Await(peer.GetGattServicesForUuidAsync(GattServiceUuids.Battery));
   if(result.Status!=GattCommunicationStatus.Success)return null;
   try{
    foreach(var service in result.Services){
     var chars=await Await(service.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel));
     if(chars.Status!=GattCommunicationStatus.Success)continue;
     foreach(var characteristic in chars.Characteristics){
      if((characteristic.CharacteristicProperties&GattCharacteristicProperties.Read)==0)continue;
      var read=await Await(characteristic.ReadValueAsync(BluetoothCacheMode.Uncached));
      if(read.Status!=GattCommunicationStatus.Success||read.Value==null||read.Value.Length!=1)continue;
      using(var data=DataReader.FromBuffer(read.Value)){
       byte value=data.ReadByte();if(value<=100)return value;
      }
     }
    }
   }finally{foreach(var service in result.Services)service.Dispose();}
  }
  return null;
 }
 async Task ReadBluetooth(Accessory device){
  device.ReadAfter=DateTime.UtcNow.AddMinutes(2);
  try{
   var percent=await BlePercent(device.Id);
   Accessory current;
   if(ending||!accessories.TryGetValue(device.Id,out current)||current!=device)return;
   if(percent.HasValue&&NativeBatteryKey(device)==null)
    Reading(device.Key,device.Name,percent,false,"Bluetooth LE");
  }catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
 }
}
