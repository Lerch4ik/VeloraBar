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
  internal DateTime ReadAfter;
  internal string Key{get{return "bt:"+(Address??Id);}}
 }
 readonly Dictionary<string,Accessory> accessories=new Dictionary<string,Accessory>();
 readonly List<DeviceWatcher> batteryWatchers=new List<DeviceWatcher>();
 bool pendingScan,deviceEvent;
 const string AddressKey="System.Devices.Aep.DeviceAddress";
 internal static string BatteryAddress(string address){
  if(String.IsNullOrEmpty(address))return null;
  var value=address.Replace(":","").Replace("-","").ToLowerInvariant();
  return value.Length==12&&value!="000000000000"&&value.All(Uri.IsHexDigit)?value:null;
 }
 void WatchBatteries(){
  if(demo||ending||checking)return;
  StopWatchingBatteries();
  foreach(bool ble in new[]{true,false})try{
   string filter=ble?BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected)
                    :BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected);
   var watch=DeviceInformation.CreateWatcher(filter,new[]{AddressKey},DeviceInformationKind.AssociationEndpoint);
   batteryWatchers.Add(watch);
   watch.Added+=(s,d)=>Post(()=>{
    if(ending||!batteryWatchers.Contains(watch))return;
    object address;
    d.Properties.TryGetValue(AddressKey,out address);
    accessories[d.Id]=new Accessory{Id=d.Id,Name=d.Name,Address=BatteryAddress(address as string),Ble=ble};
    DeviceChanged();
   });
   watch.Updated+=(s,d)=>Post(()=>{
    Accessory device;object value;
    if(ending||!batteryWatchers.Contains(watch)||!accessories.TryGetValue(d.Id,out device))return;
    bool changed=false;
    if(d.Properties.TryGetValue("System.ItemNameDisplay",out value)&&!String.IsNullOrWhiteSpace(value as string)&&device.Name!=(string)value){
     device.Name=(string)value;changed=true;
    }
    if(d.Properties.TryGetValue(AddressKey,out value)){
     string address=BatteryAddress(value as string);
     if(address!=null&&address!=device.Address){
      string old=device.Key;
      device.Address=address;device.ReadAfter=DateTime.MinValue;changed=true;
      if(!accessories.Values.Any(x=>x.Key==old))ForgetBattery(old);
     }
    }
    if(changed)DeviceChanged();
   });
   watch.Removed+=(s,d)=>Post(()=>{
    Accessory old;
    if(ending||!batteryWatchers.Contains(watch)||!accessories.TryGetValue(d.Id,out old))return;
    accessories.Remove(d.Id);
    if(!accessories.Values.Any(x=>x.Key==old.Key)){
     ForgetBattery(old.Key);
     if(old.Address!=null)foreach(var id in devices.Keys.Where(k=>k.IndexOf(old.Address,StringComparison.OrdinalIgnoreCase)>=0).ToArray())ForgetBattery(id);
    }
    DeviceChanged();
   });
   watch.Start();
  }catch(Exception e){Log(e);}
 }
 void StopWatchingBatteries(){
  foreach(var watcher in batteryWatchers)try{
   if(watcher.Status==DeviceWatcherStatus.Started||watcher.Status==DeviceWatcherStatus.EnumerationCompleted)watcher.Stop();
  }catch(Exception e){Log(e);}
  batteryWatchers.Clear();accessories.Clear();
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
 static bool WirelessKey(string key,Accessory device){
  return String.Equals(key,device.Key,StringComparison.OrdinalIgnoreCase)||
   (device.Address!=null&&key.IndexOf(device.Address,StringComparison.OrdinalIgnoreCase)>=0);
 }
 Accessory Wireless(string key){
  return accessories.Values.FirstOrDefault(x=>WirelessKey(key,x));
 }
 string NativeBatteryKey(Accessory device){
  return devices.Keys.FirstOrDefault(k=>!k.StartsWith("bt:",StringComparison.OrdinalIgnoreCase)&&WirelessKey(k,device));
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
