using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

public static class AuraSystemBattery {
 [StructLayout(LayoutKind.Sequential)]
 struct PowerStatus {
  public byte AC,Flags,Percent,Saver;
  public uint Remaining,Full;
 }
 [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerStatus status);
 [DllImport("powrprof.dll")] static extern int PowerDeterminePlatformRoleEx(uint version);
 internal static bool? Saver(){
  PowerStatus status;
  return GetSystemPowerStatus(out status)&&status.Saver<=1?(bool?)(status.Saver==1):null;
 }
 internal static bool? Supply(out int? percent){
  percent=null;PowerStatus status;
  if(!GetSystemPowerStatus(out status))return null;
  if(status.Percent<=100)percent=status.Percent;
  return status.AC<=1?(bool?)(status.AC==1):null;
 }
 internal static bool? Plugged(){
  int? percent;return Supply(out percent);
 }
 // POWER_PLATFORM_ROLE v2. Desktops can expose the charge of a USB UPS.
 public static bool HasBattery(int role,int flags,int percent){
  if(flags==255||(flags&128)!=0||percent<0||percent>100)return false;
  return role==0||role==2||role==8;
 }
 public static int? Laptop(out bool plugged,out bool charging){
  plugged=charging=false;
  PowerStatus status;
  if(!GetSystemPowerStatus(out status)||!HasBattery(PowerDeterminePlatformRoleEx(2),status.Flags,status.Percent))return null;
  charging=(status.Flags&8)!=0;
  plugged=status.AC==1||charging;
  return status.Percent;
 }
 public static bool Low(int percent,int threshold,bool plugged){
  return !plugged&&percent>=0&&percent<=threshold;
 }
 public static bool Rearm(int percent,int threshold){
  return percent>=threshold+2;
 }
 public sealed class Reading {
  public string Name,Id,Source,Status,Kind;
  internal BluetoothLink Link;
  internal string UsbId;
  public int? Percent;
  public bool Charging;
 }
 public static Task<Reading[]> ScanAsync(bool pnp) {
  return Task.Factory.StartNew<Reading[]>(delegate {return pnp?Devices():Batteries();},
    System.Threading.CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
 }
 static Reading[] Batteries(){
  var rows=new List<Reading>();
  using(var search=new ManagementObjectSearcher("SELECT Name, DeviceID, EstimatedChargeRemaining, BatteryStatus FROM Win32_Battery")){
   search.Options.Timeout=TimeSpan.FromSeconds(5);
   using(var results=search.Get()){
    foreach(ManagementObject b in results)using(b){
     if(b["EstimatedChargeRemaining"]==null)continue;
     int n=Convert.ToInt32(b["EstimatedChargeRemaining"]);
     if(n>=0 && n<=100)rows.Add(new Reading{Name=Convert.ToString(b["Name"]),Id="cim:"+b["DeviceID"],
      Percent=n,Charging=Convert.ToInt32(b["BatteryStatus"])==2,Kind="battery",Source="Windows CIM",Status="Батарея компьютера"});
    }
   }
  }
  return rows.ToArray();
 }
 [StructLayout(LayoutKind.Sequential)] struct Key {
  public Guid Format; public uint Id;
  public Key(string format,uint id){Format=new Guid(format);Id=id;}
 }
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int CM_Get_Device_ID_List_SizeW(out uint count,string filter,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int CM_Get_Device_ID_ListW(string filter,[Out] char[] ids,uint count,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,[Out] byte[] value,ref uint length,uint flags);
 const string Device="a45c254e-df1c-4efd-8020-67d146a850e0";
 static readonly Key Level=new Key("104ea319-6ee2-4701-bd47-8ddbf425bbe5",2);
 static readonly Key Friendly=new Key(Device,14), Description=new Key(Device,2), Class=new Key(Device,9);
 static string Text(uint node,Key key,byte[] buffer){
  uint length=(uint)buffer.Length,type;
  if(CM_Get_DevNode_PropertyW(node,ref key,out type,buffer,ref length,0)!=0 || type!=18)return "";
  return Encoding.Unicode.GetString(buffer,0,(int)length).TrimEnd('\0');
 }
 public static int? Decode(uint type,byte[] bytes,uint size){
  if(bytes==null || size>bytes.Length)return null;
  uint value;
  if(type==3 && size==1)value=bytes[0];
  else if(type==5 && size==2)value=BitConverter.ToUInt16(bytes,0);
  else if(type==7 && size==4)value=BitConverter.ToUInt32(bytes,0);
  else return null;
  return value<=100?(int?)value:null;
 }
 [DllImport("cfgmgr32.dll",ExactSpelling=true)]
 static extern int CM_Get_Parent(out uint parent,uint node,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int CM_Get_Device_IDW(uint node,StringBuilder id,uint length,uint flags);
 internal sealed class BluetoothLink {
  internal string Path;
  internal Guid Container;
 }
 // Windows retains battery properties on paired devices. A HID child may
 // identify the Bluetooth transport only through its parent device.
 internal static BluetoothLink BluetoothParent(string id){
  uint node;
  if(CM_Locate_DevNodeW(out node,id,0)!=0)return null;
  return BluetoothParent(id,node);
 }
 static BluetoothLink BluetoothParent(string id,uint node){
  uint original=node;
  for(int i=0;i<6;i++){
   if(id.StartsWith("BTH",StringComparison.OrdinalIgnoreCase)){
    var link=new BluetoothLink{Path=id};
    var key=new Key("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c",2); // DEVPKEY_Device_ContainerId
    uint type,size=16;var bytes=new byte[16];
    if(CM_Get_DevNode_PropertyW(original,ref key,out type,bytes,ref size,0)==0&&type==13&&size==16)
     link.Container=new Guid(bytes);
    return link;
   }
   if(id.StartsWith(@"USB\",StringComparison.OrdinalIgnoreCase)||id.StartsWith(@"PCI\",StringComparison.OrdinalIgnoreCase))break;
   uint parent;if(CM_Get_Parent(out parent,node,0)!=0)break;
   var path=new StringBuilder(256);
   if(CM_Get_Device_IDW(parent,path,256,0)!=0)break;
   node=parent;id=path.ToString();
  }
  return null;
 }
 // Use the physical USB instance (including its serial or port), not just VID/PID.
 // Stop before crossing a Bluetooth radio, a virtual bus or the host battery.
 internal static string UsbParent(string id){
  uint node;
  if(String.IsNullOrEmpty(id)||CM_Locate_DevNodeW(out node,id,0)!=0)return null;
  for(int i=0;i<8;i++){
   string key=id.ToUpperInvariant();
   if(key.StartsWith(@"USB\VID_")){
    int end=key.IndexOf('\\',4);
    if(end<0)return null;
    if(!key.Substring(4,end-4).Contains("&MI_"))return key;
   }else if(!key.StartsWith(@"HID\")&&!key.StartsWith(@"USBSTOR\")&&!key.StartsWith(@"WPD\")&&
     !key.StartsWith(@"SWD\WPDBUSENUM\")&&!key.StartsWith(@"UMB\"))return null;
   uint parent;
   if(CM_Get_Parent(out parent,node,0)!=0)return null;
   var path=new StringBuilder(256);
   if(CM_Get_Device_IDW(parent,path,256,0)!=0)return null;
   node=parent;id=path.ToString();
  }
  return null;
 }
 static Reading[] Devices(){
  const uint present=0x100;
  uint count;
  if(CM_Get_Device_ID_List_SizeW(out count,null,present)!=0 || count>4194304)throw new InvalidOperationException();
  var ids=new char[count];
  if(CM_Get_Device_ID_ListW(null,ids,count,present)!=0)throw new InvalidOperationException();
  var rows=new List<Reading>();
  var buffer=new byte[2048];
  foreach(string id in new string(ids).Split(new char[]{'\0'},StringSplitOptions.RemoveEmptyEntries)){
   uint node;
   if(CM_Locate_DevNodeW(out node,id,0)!=0)continue;
   var level=Level;
   uint length=(uint)buffer.Length,type;
   int? n=CM_Get_DevNode_PropertyW(node,ref level,out type,buffer,ref length,0)==0?Decode(type,buffer,length):null;
   string cls=Text(node,Class,buffer).ToLowerInvariant();
   if(cls=="battery"||id.StartsWith(@"ACPI\PNP0C0A",StringComparison.OrdinalIgnoreCase))continue;
   if(!n.HasValue && cls!="mouse" && cls!="keyboard" && id.IndexOf("VID_3554",StringComparison.OrdinalIgnoreCase)<0 && id.IndexOf("VID_373B",StringComparison.OrdinalIgnoreCase)<0)continue;
   string name=Text(node,Friendly,buffer);
   if(name=="")name=Text(node,Description,buffer);
   rows.Add(new Reading{Name=name==""?"USB-устройство":name,Id=id,Percent=n,UsbId=n.HasValue?UsbParent(id):null,Source="Windows PnP",Link=n.HasValue?BluetoothParent(id,node):null,
    Status=n.HasValue?"Заряд устройства":"Windows не сообщает заряд.",
    Kind=cls=="audioendpoint"?"audio":cls=="keyboard"||cls=="mouse"?cls:"unknown"});
  }
  return rows.ToArray();
 }
}
