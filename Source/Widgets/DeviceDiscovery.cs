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
  if(old!=null&&old.Ble&&!accessories.Values.Any(x=>x.Ble&&x.Key==old.Key))chargingOnly.Remove("bas:"+old.Key);
  if(old!=null&&!accessories.Values.Any(x=>x.Key==old.Key)){
   foreach(var key in chargingOnly.Values.Where(x=>x.Endpoint==old.Key).Select(x=>x.Key).ToArray())chargingOnly.Remove(key);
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
 // Bluetooth SIG Battery Service 1.1, Battery Level Status (0x2BED).
 // A cable being present (bits 1-2) is not itself proof of charging.
 static readonly Guid levelStatusUuid=new Guid("00002bed-0000-1000-8000-00805f9b34fb");
 internal static AuraSystemBattery.Reading BatteryStatusPacket(byte[] bytes){
  if(bytes==null||bytes.Length<3||(bytes[0]&0xf8)!=0||(bytes[1]&1)==0)return null;
  int levelOffset=(bytes[0]&1)!=0?5:3;
  bool level=(bytes[0]&2)!=0;
  if(bytes.Length!=levelOffset+(level?1:0)+((bytes[0]&4)!=0?1:0))return null;
  return new AuraSystemBattery.Reading{Charging=(bytes[1]&0x60)==0x20,
   Percent=level&&bytes[levelOffset]<=100?(int?)bytes[levelOffset]:null};
 }
 static async Task<byte[]> BatteryBytes(GattDeviceService service,Guid uuid){
  var chars=await Await(service.GetCharacteristicsForUuidAsync(uuid));
  if(chars.Status!=GattCommunicationStatus.Success)return null;
  foreach(var characteristic in chars.Characteristics){
   if((characteristic.CharacteristicProperties&GattCharacteristicProperties.Read)==0)continue;
   var read=await Await(characteristic.ReadValueAsync(BluetoothCacheMode.Uncached));
   if(read.Status!=GattCommunicationStatus.Success||read.Value==null||read.Value.Length==0||read.Value.Length>7)continue;
   using(var data=DataReader.FromBuffer(read.Value)){
    byte[] bytes=new byte[read.Value.Length];data.ReadBytes(bytes);return bytes;
   }
  }
  return null;
 }
 static async Task<AuraSystemBattery.Reading> BleReport(string id,bool needLevel){
  using(var peer=await Await(BluetoothLEDevice.FromIdAsync(id))){
   if(peer==null||peer.ConnectionStatus!=BluetoothConnectionStatus.Connected||!peer.DeviceInformation.Pairing.IsPaired)return null;
   var result=await Await(peer.GetGattServicesForUuidAsync(GattServiceUuids.Battery));
   if(result.Status!=GattCommunicationStatus.Success)return null;
   try{
    foreach(var service in result.Services){
     AuraSystemBattery.Reading status=null;
     try{status=BatteryStatusPacket(await BatteryBytes(service,levelStatusUuid));}
     catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
     if(status!=null&&(!needLevel||status.Percent.HasValue))return status;
     if(!needLevel)continue;
     // Keep the existing 0x2A19 fallback, on this same battery service.
     var data=await BatteryBytes(service,GattCharacteristicUuids.BatteryLevel);
     if(data!=null&&data.Length==1&&data[0]<=100){
      if(status==null)status=new AuraSystemBattery.Reading();
      status.Percent=data[0];return status;
     }
     if(status!=null&&status.Charging)return status;
    }
   }finally{foreach(var service in result.Services)service.Dispose();}
  }
  return null;
 }
 void ApplyBleReport(Accessory device,AuraSystemBattery.Reading report){
  Accessory current;
  if(ending||!accessories.TryGetValue(device.Id,out current)||current!=device)return;
  string key="bas:"+device.Key;
  chargingOnly.Remove(key);
  if(report==null){
   Device old;
   if(devices.TryGetValue(device.Key,out old)&&old.Charging)ForgetBattery(device.Key);
   return;
  }
  if(report.Charging){
   chargingOnly[key]=new Device{Key=key,Endpoint=device.Key,Name=device.Name,Charging=true,ChargingNow=true,Updated=DateTime.UtcNow};
   if(toast!=null&&devices.Values.Any(x=>x.Endpoint==device.Key&&x.Key==toastKey))toast.Close();
  }
  if(NativeBatteryKey(device)!=null)return;
  if(report.Percent.HasValue)Reading(device.Key,device.Name,report.Percent,report.Charging,"Bluetooth LE");
  else ForgetBattery(device.Key);
 }
 async Task ReadBluetooth(Accessory device){
  device.ReadAfter=DateTime.UtcNow.AddSeconds(deviceList==null?120:30);
  try{
   var report=await BleReport(device.Id,NativeBatteryKey(device)==null);
   ApplyBleReport(device,report);
  }catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
 }
}
