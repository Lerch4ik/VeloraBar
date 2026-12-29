using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Windows.Gaming.Input;
using Windows.System.Power;

internal static class ControllerBattery {
 internal sealed class Pad {
  internal string Key,Name,Details,Level;
  internal int? Percent;
  internal bool Charging,Wired;
  internal string Hardware;
  internal bool Xbox360{get{return Is360(Name,Hardware);}}
  internal bool Matches(string id){
   return !String.IsNullOrEmpty(Hardware)&&id!=null&&id.IndexOf(Hardware,StringComparison.OrdinalIgnoreCase)>=0;
  }
 }
 [StructLayout(LayoutKind.Sequential)]
 struct Info { public byte Type,Level; }
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("xinput1_4.dll")]
 static extern uint XInputGetCapabilities(uint index,uint flags,[Out] byte[] caps);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("xinput1_4.dll")]
 static extern uint XInputGetBatteryInformation(uint index,byte device,out Info result);

 internal static int? Percent(int? remaining,int? full){
  if(!remaining.HasValue||!full.HasValue||full<=0||remaining<0||remaining>full)return null;
  return (int)Math.Round(remaining.Value*100.0/full.Value,MidpointRounding.AwayFromZero);
 }
 internal static string Level(byte type,byte level){
  if((type!=2&&type!=3)||level>3)return null;
  return new[]{"Разряжен","Низкий","Средний","Полный"}[level];
 }
 internal static bool Is360(string name,string id){
  return (name??"").IndexOf("Xbox 360",StringComparison.OrdinalIgnoreCase)>=0||
   (id??"").IndexOf("vid_045e&pid_028e",StringComparison.OrdinalIgnoreCase)>=0;
 }
 static Pad Read(RawGameController raw,int index){
  var pad=new Pad{Key="pad:raw:"+index,Name="Геймпад",Details="Windows Gaming Input"};
  try{
   if(!String.IsNullOrWhiteSpace(raw.DisplayName))pad.Name=raw.DisplayName.Trim();
   pad.Hardware="vid_"+raw.HardwareVendorId.ToString("X4")+"&pid_"+raw.HardwareProductId.ToString("X4");
   pad.Details+=" · VID "+raw.HardwareVendorId.ToString("X4")+" · PID "+raw.HardwareProductId.ToString("X4");
   if(!String.IsNullOrEmpty(raw.NonRoamableId))pad.Key="pad:raw:"+raw.NonRoamableId;
  }catch(Exception){}
  try{
   var report=raw.TryGetBatteryReport();
   if(report!=null&&report.Status!=BatteryStatus.NotPresent){
    pad.Percent=Percent(report.RemainingCapacityInMilliwattHours,report.FullChargeCapacityInMilliwattHours);
    pad.Charging=report.Status==BatteryStatus.Charging;
   }
  }catch(Exception){}
  return pad;
 }
 internal static List<Pad> Scan(){
  var raw=new List<Pad>();
  try{
   foreach(var controller in RawGameController.RawGameControllers){
    try{
     if(controller.ButtonCount>0||controller.AxisCount>0)raw.Add(Read(controller,raw.Count));
    }catch(Exception){}
   }
  }catch(Exception){}
  var slots=new List<Pad>();
  try{
   for(uint i=0;i<4;i++){
    Info data;
    if(XInputGetBatteryInformation(i,0,out data)!=0||data.Type==0){
     if(XInputGetCapabilities(i,0,new byte[20])!=0)continue;
     data=new Info();
    }
    slots.Add(new Pad{Key="pad:x:"+i,Name="Геймпад "+(i+1),Details="XInput · "+(data.Type==1?"определён как проводной":"слот "+(i+1)),Wired=data.Type==1,Level=Level(data.Type,data.Level)});
   }
  }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
  return Merge(raw,slots);
 }
 internal static List<Pad> Merge(List<Pad> raw,List<Pad> slots){
  // Xbox 360 emulation can expose a synthetic full battery even on a USB receiver.
  // Leave native HID readings intact. XInput only reports four discrete levels.
  var xbox=raw.Where(x=>x.Xbox360).ToList();
  foreach(var pad in raw){
   if(AuraBatteryHid.NovaCable(pad.Hardware)){
    pad.Wired=true;pad.Name="GameSir · USB";
   }
   if((pad.Xbox360||pad.Wired)&&pad.Percent==100)pad.Percent=null;
  }
  if(raw.Count==0)return slots;
  if(slots.Count==0)return raw;
  if(slots.Count==1&&(raw.Count==1||xbox.Count==1)){
   var pad=xbox.Count==1?xbox[0]:raw[0];
   var slot=slots[0];
   if(slot.Wired&&pad.Percent==100&&!pad.Charging)pad.Percent=null;
   pad.Wired|=slot.Wired;
   if(!pad.Percent.HasValue){
    pad.Level=slot.Level;
    pad.Details+=" · "+slot.Details;
   }
   return raw;
  }
  // With ambiguous slot ownership keep levels labelled by slot.
  if(slots.Count>raw.Count||raw.Any(x=>!x.Percent.HasValue))
   raw.AddRange(slots.Where(x=>x.Level!=null));
  if(slots.Count>raw.Count)raw.AddRange(slots.Where(x=>x.Level==null).Take(slots.Count-raw.Count));
  return raw;
 }
}
