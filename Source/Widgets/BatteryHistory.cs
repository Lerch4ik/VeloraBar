using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

internal sealed partial class Aura {
 // One timeline per physical Bluetooth endpoint, regardless of which Windows
 // API supplied a percentage. Keep local history out of exported themes.
 sealed class BatteryPoint {
  public int Minute,Level;
  public bool Power,Break;
 }
 sealed class BatteryRecord {
  public string Alias="",Icon="",HiddenName="";
  public bool Hidden,Alerted,ExactOnly;
  internal VxeGauge Gauge;
  // A low-charge episode belongs to the physical device, not a particular
  // scan or Windows interface. Only the delivered latch survives a restart.
  internal bool Noted;
  internal DateTime Recovery;
  internal string LastKind;
  internal void Acknowledge(){
   Alerted=true;Noted=true;Recovery=DateTime.MinValue;
  }
  internal bool CheckRecovery(int level,int limit,DateTime utc){
   if(!Alerted&&!Noted)return false;
   if(!AuraSystemBattery.Rearm(level,limit)){
    Recovery=DateTime.MinValue;return false;
   }
   // Ignore a lone spike and multiple reports from one scan.
   if(Recovery==DateTime.MinValue||utc<Recovery)Recovery=utc;
   if((utc-Recovery).TotalSeconds<10)return false;
   Alerted=Noted=false;Recovery=DateTime.MinValue;return true;
  }
  public List<BatteryPoint> Points=new List<BatteryPoint>();
  internal bool Interrupted;
  internal const int Day=1440,Limit=360;
  internal static int Minute(DateTime utc){return (int)(utc.Ticks/TimeSpan.TicksPerMinute);}
  internal string Title(string fallback){return String.IsNullOrEmpty(Alias)?fallback:Alias;}
  internal string Shape(string original){return String.IsNullOrEmpty(Icon)?original:Icon;}
  internal bool Custom{get{return Hidden||ExactOnly||!String.IsNullOrEmpty(Alias)||!String.IsNullOrEmpty(Icon);}}
  internal void Trim(int now){
   Points.RemoveAll(pt=>pt==null||pt.Minute<now-Day||pt.Minute>now||pt.Level<0||pt.Level>100);
   if(Points.Count>Limit)Points.RemoveRange(0,Points.Count-Limit);
  }
  internal bool Observe(int minute,int level,bool power){
   if(Hidden||level<0||level>100)return false;
   var last=Points.LastOrDefault();
   bool split=Interrupted||last==null||minute-last.Minute>10||minute<last.Minute;
   if(!split&&last.Power==power&&last.Level==level&&minute-last.Minute<5)return false;
   if(last!=null&&minute<=last.Minute){
    split|=last.Break||last.Power!=power||level>last.Level;
    Points.RemoveAll(x=>x.Minute>=minute);
   }
   Points.Add(new BatteryPoint{Minute=minute,Level=level,Power=power,Break=split});
   Interrupted=false;Trim(minute);
   return true;
  }
  // Estimate only over a recent uninterrupted discharge, never across a
  // reconnect, a rise in charge, a long sleep or a single coarse step.
  internal int Remaining(int now){
   var end=Points.LastOrDefault();
   if(Interrupted||Hidden||end==null||end.Power||end.Level==0||end.Minute>now||now-end.Minute>10)return 0;
   var start=end;
   int drops=0;
   for(int i=Points.Count-2;i>=0;i--){
    var pt=Points[i];
    if(start.Break||pt.Power||pt.Level<start.Level||pt.Minute>=start.Minute||
       start.Minute-pt.Minute>10||end.Minute-pt.Minute>360)break;
    if(pt.Level>start.Level)drops++;
    start=pt;
   }
   int elapsed=end.Minute-start.Minute,loss=start.Level-end.Level;
   if(drops<2||elapsed<20||loss<3)return 0;
   int minutes=(int)Math.Round((double)end.Level*elapsed/loss);
   return minutes>7*Day?0:minutes;
  }
  internal string Estimate(int now){
   int minutes=Remaining(now);
   if(minutes==0)return "";
   if(minutes>=Day)return "≈ "+minutes/Day+" дн. "+minutes%Day/60+" ч";
   if(minutes<60)return "≈ "+minutes+" мин";
   return "≈ "+minutes/60+" ч"+(minutes%60==0?"":" "+minutes%60+" мин");
  }
 }
 static readonly string batteryFile=Path.Combine(Profile.Home,"battery-history.json");
 Dictionary<string,BatteryRecord> batteryRecords;
 static string BatteryId(string key){
  using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes((key??"").ToUpperInvariant())));
 }
 static Dictionary<string,BatteryRecord> ReadBatteryRecords(string json,int now){
  var all=Profile.Json.Deserialize<Dictionary<string,BatteryRecord>>(json);
  var result=new Dictionary<string,BatteryRecord>();
  if(all==null)return result;
  foreach(var pair in all){
   var record=pair.Value;
   if(record==null||record.Points==null||pair.Key.Length!=44)continue;
   if(!batteryIcons.Contains(record.Icon))record.Icon="";
   if(record.Alias==null||record.Alias.Length>40)record.Alias="";
   if(record.HiddenName==null||record.HiddenName.Length>120)record.HiddenName="";
   record.Trim(now);
   if(record.Points.Count==0)record.Alerted=false;
   if(record.Custom||record.Points.Count!=0)result[pair.Key]=record;
  }
  return result;
 }
 Dictionary<string,BatteryRecord> BatteryRecords{
  get{
   if(batteryRecords==null){
    if(!checking&&!demo&&File.Exists(batteryFile))try{
     if(new FileInfo(batteryFile).Length<=2097152)
      batteryRecords=ReadBatteryRecords(File.ReadAllText(batteryFile),BatteryRecord.Minute(DateTime.UtcNow));
    }catch(Exception e){Log(e);}
    if(batteryRecords==null)batteryRecords=new Dictionary<string,BatteryRecord>();
   }
   return batteryRecords;
  }
 }
 BatteryRecord BatteryInfo(string key){
  string id=BatteryId(key);
  BatteryRecord record;
  if(!BatteryRecords.TryGetValue(id,out record))batteryRecords[id]=record=new BatteryRecord();
  return record;
 }
 BatteryRecord BatteryInfo(Device device){
  return device.Record??(device.Record=BatteryInfo(device.Endpoint??device.Key));
 }
 string DeviceName(Device item){return BatteryInfo(item).Title(item.Name);}
 string DeviceIcon(Device item){return BatteryInfo(item).Shape(item.Key=="computer"?"computer":BatteryKind(item.Kind,item.Name));}
 void AcknowledgeBattery(Device device){
  BatteryInfo(device).Acknowledge();
  if(!checking&&!demo)Defer("История заряда",1800,WriteBatteryRecords);
 }
 void RecordBattery(Device device){
  var record=BatteryInfo(device);
  string kind=BatteryKind(device.Kind,device.Name);
  if(kind!="battery")record.LastKind=kind;
  else if(record.LastKind!=null)device.Kind=record.LastKind;
  if(device.Provider==BatteryProvider.Vxe&&device.Millivolts>0&&!record.Hidden){
   if(record.Gauge==null)record.Gauge=new VxeGauge();
   device.Estimated=record.Gauge.Update(device.Value,device.Millivolts,device.ChargingNow,device.Updated,record.Interrupted);
  }
  bool recovered=record.CheckRecovery(device.Value,Profile.Threshold(p.studio,device.Key),device.Updated);
  if((record.Observe(BatteryRecord.Minute(device.Updated),device.Value,IsCharging(device))||recovered)&&!checking&&!demo)
   Defer("История заряда",1800,WriteBatteryRecords);
 }
 void WriteBatteryRecords(){
  if(checking||demo||batteryRecords==null)return;
  try{
   int now=BatteryRecord.Minute(DateTime.UtcNow);
   // Keep in-memory references stable while an editor is open.
   foreach(var record in batteryRecords.Values)record.Trim(now);
   var data=batteryRecords.Where(pair=>pair.Value.Custom||pair.Value.Points.Count>0)
    .ToDictionary(pair=>pair.Key,pair=>pair.Value);
   string json=Profile.Json.Serialize(data);
   Directory.CreateDirectory(Profile.Home);
   string temp=batteryFile+".new";
   File.WriteAllText(temp,json);
   if(File.Exists(batteryFile))File.Replace(temp,batteryFile,null);else File.Move(temp,batteryFile);
  }catch(Exception e){Log(e);}
 }
 void SetBatteryHidden(BatteryRecord record,string name,bool hidden){
  record.Hidden=hidden;record.Interrupted=true;
  record.HiddenName=hidden&&!String.IsNullOrWhiteSpace(name)?name.Substring(0,Math.Min(120,name.Length)):"";
  foreach(var item in devices.Values.Where(d=>BatteryInfo(d)==record)){
   if(hidden&&toast!=null&&toastKey==item.Key)toast.Close();
  }
  WriteBatteryRecords();SetBadges();DrawDevices();
  if(!hidden&&!checking&&!demo)Defer("Предупреждение о заряде",250,DispatchNotices);
 }
}
