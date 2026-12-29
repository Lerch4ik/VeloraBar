using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Devices.Power;
using Windows.System.Power;
using Sample=AuraSystemBattery.Reading;

internal sealed partial class Aura {
 // Windows also exposes individual battery-class devices (including USB
 // peripherals). The aggregate battery would count the laptop again.
 static async Task<Sample[]> UsbBatteries(){
  const string instance="System.Devices.DeviceInstanceId";
  var rows=new List<Sample>();
  var items=await Await(DeviceInformation.FindAllAsync(Battery.GetDeviceSelector(),new[]{instance}));
  foreach(var item in items){
   object value;
   if(!item.IsEnabled||!item.Properties.TryGetValue(instance,out value))continue;
   string id=value as string;
   string usb=AuraSystemBattery.UsbParent(id);
   if(!GenericUsb(usb))continue;
   try{
    var battery=await Await(Battery.FromIdAsync(item.Id));
    if(battery==null)continue;
    var report=battery.GetReport();
    if(report==null||report.Status==BatteryStatus.NotPresent)continue;
    int? percent=ControllerBattery.Percent(report.RemainingCapacityInMilliwattHours,report.FullChargeCapacityInMilliwattHours);
    bool charging=report.Status==BatteryStatus.Charging;
    if(percent.HasValue||charging)
     rows.Add(new Sample{Id=id,UsbId=usb,Name=item.Name,Percent=percent,Charging=charging,Source="USB"});
   }catch(UnauthorizedAccessException){}catch(System.Runtime.InteropServices.COMException){}
  }
  return rows.ToArray();
 }
 static bool GenericUsb(string usb){
  return !String.IsNullOrEmpty(usb)&&!AuraBatteryHid.IsVxe(usb)&&!AuraBatteryHid.NovaCable(usb)&&
   usb.IndexOf("vid_3537&pid_1098",StringComparison.OrdinalIgnoreCase)<0;
 }
 sealed class UsbScan {
  internal int Pending=3;
  internal Sample[] Power=new Sample[0],Pnp=new Sample[0];
  internal AuraBatteryHid.Reading[] Hid=new AuraBatteryHid.Reading[0];
 }
 UsbScan currentUsbScan;
 void ApplyUsb(UsbScan scan){
  var hid=scan.Hid.Where(x=>GenericUsb(x.UsbId)).Select(x=>new Sample{Id=x.Id,UsbId=x.UsbId,
   Name=x.Name,Kind=x.Kind,Source="HID",Percent=x.Percent,Charging=x.Charging});
  var pnp=scan.Pnp.Where(x=>GenericUsb(x.UsbId)&&!(x.Percent==100&&ControllerBattery.Is360(x.Name,x.Id)));
  ReplaceReadings(BatteryProvider.Usb,()=>{
   foreach(var r in MergeUsb(hid.Concat(scan.Power).Concat(pnp)))
    Reading(r.Id,r.Name,r.Percent,r.Charging,"USB",r.Kind,null,BatteryProvider.Usb);
  });
  if(controllers.Count!=0)ApplyControllers(controllers);
 }
 // Only combine interfaces on the same physical USB device. In particular
 // never assign the charge flag to an arbitrary child of a multi-device receiver.
 internal static IEnumerable<Sample> MergeUsb(IEnumerable<Sample> data){
  foreach(var group in data.Where(r=>GenericUsb(r.UsbId)&&(r.Charging||r.Percent>=0&&r.Percent<=100))
    .GroupBy(r=>r.UsbId,StringComparer.OrdinalIgnoreCase)){
   var levels=group.Where(r=>r.Percent>=0&&r.Percent<=100).ToList();
   var preferred=levels.GroupBy(r=>r.Source).FirstOrDefault();
   if(preferred!=null&&preferred.Count()>1){
    foreach(var item in preferred)yield return item;
    continue;
   }
   var best=levels.FirstOrDefault()??group.First();
   var label=group.FirstOrDefault(r=>!String.IsNullOrWhiteSpace(r.Name)&&r.Name!="HID-устройство")??best;
   yield return new Sample{Id=group.Key,Name=label.Name,Kind=group.Select(r=>r.Kind).FirstOrDefault(x=>x!=null&&x!="unknown"),
    Percent=levels.Count==0?null:best.Percent,Charging=group.Any(r=>r.Charging),Source="USB"};
  }
 }
}
