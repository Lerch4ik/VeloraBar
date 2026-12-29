// Windows HID transport. Known VXE and GameSir battery queries and standard battery feature reads.
// Protocol references and verified model distinctions: BATTERY-SUPPORT.txt.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static class AuraBatteryHid {
 public class Reading { internal AuraSystemBattery.BluetoothLink Link; internal string PadToken,UsbId; public string Name,Id,Source,Status,Kind; public int? Percent; public int Millivolts; public bool Charging; }
 [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid Guid; public uint Flags; public IntPtr Reserved; }
 [StructLayout(LayoutKind.Sequential)] struct Caps {
  public ushort Usage,Page,Input,Output,Feature;
  [MarshalAs(UnmanagedType.ByValArray,SizeConst=17)] public ushort[] Reserved;
  public ushort Links,InputButtons,InputValues,InputIndices,OutputButtons,OutputValues,OutputIndices,FeatureButtons,FeatureValues,FeatureIndices;
 }
 [StructLayout(LayoutKind.Sequential)] struct Overlapped { public IntPtr Internal,InternalHigh; public uint Offset,OffsetHigh; public IntPtr Event; }
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h,out IntPtr data);
 [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,out Caps caps);
 [DllImport("hid.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern bool HidD_GetProductString(IntPtr handle,System.Text.StringBuilder text,int bytes);
 [DllImport("hid.dll")] static extern bool HidD_GetInputReport(IntPtr h,byte[] buffer,int count);
 [DllImport("hid.dll")] static extern bool HidD_GetFeature(IntPtr h,byte[] buffer,int count);
 [DllImport("hid.dll")] static extern int HidP_GetSpecificButtonCaps(int type,ushort page,ushort link,ushort usage,IntPtr caps,ref ushort count,IntPtr data);
 [DllImport("hid.dll")] static extern int HidP_GetSpecificValueCaps(int type,ushort page,ushort link,ushort usage,IntPtr caps,ref ushort count,IntPtr data);
 [DllImport("hid.dll")] static extern int HidP_GetUsages(int type,ushort page,ushort link,[Out] ushort[] usages,ref uint count,IntPtr data,byte[] report,uint length);
 [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type,ushort page,ushort link,ushort usage,out uint value,IntPtr data,byte[] report,uint count);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid,string enumerator,IntPtr window,uint flags);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr device,ref Guid guid,uint index,ref InterfaceData data);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref InterfaceData data,IntPtr detail,uint size,out uint needed,IntPtr info);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(IntPtr h,IntPtr bytes,uint count,out uint read,IntPtr overlapped);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(IntPtr h,IntPtr bytes,uint count,out uint written,IntPtr overlapped);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(IntPtr h,IntPtr overlapped,out uint count,bool wait);
 [DllImport("kernel32.dll")] static extern bool CancelIoEx(IntPtr h,IntPtr overlapped);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateEvent(IntPtr security,bool manual,bool initial,string name);
 [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint ms);
 static readonly IntPtr Invalid=new IntPtr(-1);
 static List<string> Paths() {
  Guid guid;HidD_GetHidGuid(out guid);var result=new List<string>();var set=SetupDiGetClassDevs(ref guid,null,IntPtr.Zero,0x12);
  if(set==Invalid)return result;
  try {var data=new InterfaceData();data.Size=Marshal.SizeOf(typeof(InterfaceData));
   for(uint i=0;SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref guid,i,ref data);i++) {
    uint needed;SetupDiGetDeviceInterfaceDetail(set,ref data,IntPtr.Zero,0,out needed,IntPtr.Zero);
    if(needed<6 || needed>65536)continue;
    IntPtr ptr=Marshal.AllocHGlobal((int)needed);
    try {Marshal.WriteInt32(ptr,IntPtr.Size==8?8:6);if(SetupDiGetDeviceInterfaceDetail(set,ref data,ptr,needed,out needed,IntPtr.Zero))result.Add(Marshal.PtrToStringUni(IntPtr.Add(ptr,4)));}
    finally {Marshal.FreeHGlobal(ptr);}
   }
  } finally {SetupDiDestroyDeviceInfoList(set);}return result;
 }
 public static byte[] Request() {var report=new byte[17];report[0]=8;report[1]=4;report[16]=0x49;return report;}
 public static int Decode(byte[] report) {
  int mv;return Decode(report,out mv);
 }
 internal static int Decode(byte[] report,out int millivolts) {
  if(report==null || report.Length!=17 || report[0]!=8 || report[1]!=4 || report[6]>100 || report[7]>1)throw new FormatException("Invalid VXE battery response");
  millivolts=(report[8]<<8)|report[9];if(millivolts<2000 || millivolts>5000)throw new FormatException("Missing or implausible battery voltage");
  int sum=0;foreach(byte b in report)sum=(sum+b)&255;if(sum!=0x55)throw new FormatException("VXE checksum mismatch");return report[6];
 }
 static uint Transfer(IntPtr h,byte[] bytes,bool write,int timeout) {
  IntPtr buffer=Marshal.AllocHGlobal(bytes.Length),ov=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Overlapped))),ev=CreateEvent(IntPtr.Zero,true,false,null);
  bool pending=false;
  try {
   if(ev==IntPtr.Zero)throw new Win32Exception();
   Marshal.Copy(bytes,0,buffer,bytes.Length);var state=new Overlapped();state.Event=ev;Marshal.StructureToPtr(state,ov,false);
   uint count;bool done=write?WriteFile(h,buffer,(uint)bytes.Length,out count,ov):ReadFile(h,buffer,(uint)bytes.Length,out count,ov);
   if(!done) {
    int error=Marshal.GetLastWin32Error();if(error!=997)throw new Win32Exception(error);
    pending=true;
    if(WaitForSingleObject(ev,(uint)timeout)!=0)throw new TimeoutException("Receiver did not respond; wake the mouse and retry");
    if(!GetOverlappedResult(h,ov,out count,false))throw new Win32Exception();pending=false;
   }
   if(!write)Marshal.Copy(buffer,bytes,0,(int)count);return count;
  } finally {
   if(pending){CancelIoEx(h,ov);uint ignored;GetOverlappedResult(h,ov,out ignored,true);}
   if(ev!=IntPtr.Zero)CloseHandle(ev);Marshal.FreeHGlobal(ov);Marshal.FreeHGlobal(buffer);
  }
 }
 public static string InstanceKey(string path){
  string[] parts=path.ToLowerInvariant().Split('#');
  return parts.Length>=3 ? @"hid\"+parts[1]+@"\"+parts[2] : path.ToLowerInvariant();
 }
 // Nova 2 Lite: same FF7A collection on the receiver (1098) and USB cable (100F).
 // https://github.com/ferloom/Wireless-Device-Battery-Monitor/issues/826
 // https://github.com/Magniswerfer/padsquire/blob/main/PROTOCOL.md (USB host info)
 internal static bool NovaCable(string id){
  return System.Text.RegularExpressions.Regex.IsMatch(id??"", @"^(?:(?:hid|usb)\\)?vid_3537&pid_100f(&|\\|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 }
 internal static bool GameSirInterface(string id,int page,int usage,int input,int output){
  return page==0xff7a&&usage==1&&input==65&&output==65&&
   System.Text.RegularExpressions.Regex.IsMatch(id??"", @"^hid\\vid_3537&pid_(1098|100f)(&|\\)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 }
 internal static bool DecodeGameSir(byte[] frame,Reading result){
  if(frame==null||frame.Length!=65||frame[0]!=0||frame[1]!=1)return false;
  if((frame[2]|frame[3]|frame[4]|frame[5]|frame[6])<=1)return false;
  int level=frame[19];
  if(level>100&&level!=255)return false;
  // Match two transports in memory without saving an address in diagnostics or history.
  using(var hash=System.Security.Cryptography.SHA256.Create())
   result.PadToken=Convert.ToBase64String(hash.ComputeHash(frame,1,6));
  result.Percent=level==255?(int?)null:level;
  result.Charging=level==255||frame[20]!=0;
  result.Status=result.Charging?"Заряжается":"Уровень заряда";
  return true;
 }
 internal static bool DecodeGameSirHost(byte[] frame,Reading result){
  // Windows prepends report ID 0. Only accept a fresh five-byte host-info
  // reply, never the four-byte echo, an input event or a charge sentinel.
  if(frame==null||frame.Length!=65||frame[0]!=0||frame[1]!=0x24||frame[2]!=1||
     frame[3]!=5||frame[4]>100||frame[5]!=0x24+1+5+frame[4])return false;
  result.Percent=frame[4];
  result.Status="USB · Уровень заряда";
  return true;
 }
 static void QueryGameSir(IntPtr handle,Reading result,bool host){
  var request=new byte[65];
  if(host){request[1]=0x24;request[2]=1;request[3]=4;request[4]=0x29;}
  else request[1]=request[2]=1;
  if(Transfer(handle,request,true,600)!=65)return;
  var timer=Stopwatch.StartNew();
  var frame=new byte[65];
  int budget=host?650:1500;
  while(timer.ElapsedMilliseconds<budget){
   uint n=Transfer(handle,frame,false,(int)Math.Max(1,budget-timer.ElapsedMilliseconds));
   if(n==0||n==65&&(host?DecodeGameSirHost(frame,result):DecodeGameSir(frame,result)))break;
  }
 }
 static Reading GameSir(string path,string id){
  bool cable=NovaCable(id);
  var result=new Reading{Id=id,Name=cable?"GameSir · USB":"GameSir · 2,4 ГГц",Source="GameSir",
   Status=cable?"USB · Нет данных о заряде":"Разбуди геймпад и повтори поиск."};
  IntPtr handle=CreateFile(path,0xC0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
  if(handle==Invalid){result.Status="Закрой утилиту GameSir и повтори поиск.";return result;}
  try{
   try{QueryGameSir(handle,result,false);}catch(TimeoutException){}
   // Basic info can be FF throughout charging. The cable can still report
   // a numeric host level. Preserve the charging flag if that query times out.
   if(cable&&!result.Percent.HasValue)QueryGameSir(handle,result,true);
  }catch(TimeoutException){}catch(Win32Exception){if(!result.Charging)result.Status="Нет ответа. Повтори поиск.";}
  finally{CloseHandle(handle);}
  return result;
 }
 public static bool IsVxe(string id){
  return System.Text.RegularExpressions.Regex.IsMatch(id,@"^(?:hid|usb)\\vid_(3554&pid_f58[acf]|373b&pid_1085)(&|\\)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 }
 static Reading Vxe(string path,string id) {
  var result=new Reading{Name=(id.Contains("pid_f58a") || id.Contains("pid_1085"))?"VXE R1 · приёмник":"VXE R1 · кабель",Id=id,Source="VXE USB HID (experimental)"};
  IntPtr h=CreateFile(path,0xC0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
  if(h==Invalid){result.Status="Приёмник занят или доступ запрещён. Закрой фирменную утилиту и повтори.";return result;}
  try {
   if(Transfer(h,Request(),true,800)!=17)throw new FormatException("Incomplete request");
   var watch=Stopwatch.StartNew();
   while(watch.ElapsedMilliseconds<1600) {
    var reply=new byte[17];uint count=Transfer(h,reply,false,(int)Math.Max(1,1600-watch.ElapsedMilliseconds));
    if(count!=17 || reply[0]!=8 || reply[1]!=4)continue;
    // Discard an echo or malformed packet without losing a valid following reply.
    try{int mv;result.Percent=Decode(reply,out mv);result.Millivolts=mv;}catch(FormatException){continue;}
    result.Charging=reply[7]==1;result.Status=result.Charging?"Заряжается":"От батареи";return result;
   }
   result.Status="Нет ответа. Разбуди мышь и обнови.";
  } catch(Exception ex){result.Status=ex is TimeoutException?"Нет ответа. Разбуди мышь и обнови.":"Ответ не прочитан: "+ex.Message;}
  finally {CloseHandle(h);}return result;
 }
 // Battery Strength is a relative scale. RelativeStateOfCharge is already a percentage.
 internal static int? BatteryLevel(ushort page,int minimum,int maximum,uint raw){
  if(minimum!=0||maximum<=0||maximum>65535||raw>maximum)return null;
  if(page==0x85)return maximum==100?(int?)raw:null;
  if(page!=6||maximum<100)return null;
  return ControllerBattery.Percent((int)raw,maximum);
 }
 static Reading Standard(IntPtr h,IntPtr pp,Caps caps,string id) {
  // Read only capabilities declared by this collection. The status and level
  // can have different report IDs and even different report types.
  var result=new Reading{Name="HID-устройство",Id=id,Source="Standard HID battery"};
  foreach(int type in new[]{2,0}){
   int length=type==2?caps.Feature:caps.Input;
   if(length<2||length>4096)continue;
   var reports=new Dictionary<byte,byte[]>();
   if((type==2?caps.FeatureValues:caps.InputValues)>0){
    if(!result.Percent.HasValue)ReadField(h,pp,type,length,6,0x20,false,reports,result);
    if(!result.Percent.HasValue)ReadField(h,pp,type,length,0x85,0x64,false,reports,result);
    if(!result.Charging)ReadField(h,pp,type,length,0x85,0x44,false,reports,result);
   }
   if(!result.Charging&&(type==2?caps.FeatureButtons:caps.InputButtons)>0)
    ReadField(h,pp,type,length,0x85,0x44,true,reports,result);
  }
  if(!result.Percent.HasValue&&!result.Charging)return null;
  result.Status=result.Charging?"Заряжается":"Заряд устройства";
  return result;
 }
 static void ReadField(IntPtr h,IntPtr pp,int type,int length,ushort page,ushort usage,bool button,
   Dictionary<byte,byte[]> reports,Reading result){
  // HIDP_BUTTON_CAPS and HIDP_VALUE_CAPS share the report and link offsets.
  const int stride=72,success=0x110000;
  IntPtr caps=Marshal.AllocHGlobal(stride*32);
  try{
   ushort count=32;
   int status=button?HidP_GetSpecificButtonCaps(type,page,0,usage,caps,ref count,pp):
    HidP_GetSpecificValueCaps(type,page,0,usage,caps,ref count,pp);
   if(status!=success)return;
   for(int i=0;i<Math.Min(32,(int)count);i++){
    IntPtr cap=IntPtr.Add(caps,i*stride);
    ushort link=(ushort)Marshal.ReadInt16(cap,6);
    byte id=Marshal.ReadByte(cap,2);
    byte[] report;
    if(!reports.TryGetValue(id,out report)){
     report=new byte[length];report[0]=id;
     if(!(type==2?HidD_GetFeature(h,report,length):HidD_GetInputReport(h,report,length))||report[0]!=id)report=null;
     reports[id]=report;
    }
    if(report==null)continue;
    if(button){
     var flags=new ushort[128];uint n=(uint)flags.Length;
     if(HidP_GetUsages(type,page,link,flags,ref n,pp,report,(uint)length)==success&&n<=flags.Length&&
       Array.IndexOf(flags,usage,0,(int)n)>=0){result.Charging=true;return;}
     continue;
    }
    uint value;
    if(HidP_GetUsageValue(type,page,link,usage,out value,pp,report,(uint)length)!=success)continue;
    if(usage==0x44){if(value==1){result.Charging=true;return;}continue;}
    result.Percent=BatteryLevel(page,Marshal.ReadInt32(cap,40),Marshal.ReadInt32(cap,44),value);
    if(result.Percent.HasValue)return;
   }
  }finally{Marshal.FreeHGlobal(caps);}
 }
 public static string[] ReceiverInfo(){
  var rows=new HashSet<string>();
  foreach(string path in Paths()){
   string key=InstanceKey(path);
   var m=System.Text.RegularExpressions.Regex.Match(key,@"vid_([a-f0-9]{4})&pid_([a-f0-9]{4})");
   if(!m.Success)continue;
   string model=m.Groups[1].Value+":"+m.Groups[2].Value;
   bool known=IsVxe(key);
   IntPtr h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(h==Invalid)continue;
   IntPtr pp=IntPtr.Zero;
   try{
    Caps caps;
    if(!HidD_GetPreparsedData(h,out pp)||HidP_GetCaps(pp,out caps)!=0x110000)continue;
    if(!known && caps.Page!=0xff02 && !(caps.Page==1 && caps.Usage==2))continue;
    rows.Add(model.ToUpperInvariant()+"  "+caps.Page.ToString("X4")+":"+caps.Usage.ToString("X4")+"  IN="+caps.Input+" OUT="+caps.Output+"  "+(known && caps.Page==0xff02 && caps.Input==17 && caps.Output==17?"VXE query enabled":"descriptor only"));
   }finally{if(pp!=IntPtr.Zero)HidD_FreePreparsedData(pp);CloseHandle(h);}
  }
  return new List<string>(rows).ToArray();
 }
 // The UI polls completion. A slow driver must never queue unlimited retries.
 public static System.Threading.Tasks.Task<Reading[]> ScanAsync(bool vxe,string receiver=null) {
  return System.Threading.Tasks.Task.Factory.StartNew<Reading[]>(
   delegate { return Scan(vxe,!vxe,receiver); }, System.Threading.CancellationToken.None,
   System.Threading.Tasks.TaskCreationOptions.None,System.Threading.Tasks.TaskScheduler.Default);
 }
 public static Reading[] Scan() { return Scan(true,true); }
 public static Reading[] Scan(bool includeVxe,bool includeStandard,string receiver=null) {
  bool receiverPresent=false;
  var result=new List<Reading>();var seen=new HashSet<string>();
  foreach(string path in Paths()) {
   if(path==null)continue;string id=InstanceKey(path);
   bool vxe=IsVxe(id);
   if((vxe && !includeVxe) || (!vxe && !includeStandard))continue;
   if(vxe&&String.Equals(id,receiver,StringComparison.OrdinalIgnoreCase))receiverPresent=true;
   IntPtr h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);if(h==Invalid)continue;
   IntPtr pp=IntPtr.Zero;
   try {
    if(!HidD_GetPreparsedData(h,out pp))continue;Caps caps;if(HidP_GetCaps(pp,out caps)!=0x110000)continue;
    if(GameSirInterface(id,caps.Page,caps.Usage,caps.Input,caps.Output)){
     if(seen.Add(id))result.Add(GameSir(path,id));
    }else if(vxe && caps.Page==0xFF02 && caps.Input==17 && caps.Output==17) {
     if(seen.Add(id))result.Add(Vxe(path,id));
    } else if(!vxe && caps.Page==1 && (caps.Usage==4||caps.Usage==5)) {
     var name=new System.Text.StringBuilder(128);
     var pad=Standard(h,pp,caps,id)??new Reading{Id=id};
     pad.Source="Gamepad HID";pad.Kind="pad";
     pad.Name=HidD_GetProductString(h,name,256)&&name.Length>0?name.ToString():"Геймпад HID";
     result.Add(pad);
    } else if(!vxe && (caps.Feature>0||caps.Input>0)) {
     var reading=Standard(h,pp,caps,id);
     if(reading!=null){
      if(caps.Page==1 && caps.Usage==2){reading.Name="Мышь";reading.Kind="mouse";}
      if(caps.Page==1 && caps.Usage==6){reading.Name="Клавиатура";reading.Kind="keyboard";}
      if(caps.Page==0x0B)reading.Kind="audio";
      var product=new System.Text.StringBuilder(128);
      if(HidD_GetProductString(h,product,256)&&product.Length>0)reading.Name=product.ToString();
      result.Add(reading);
     }
    }
   } catch(Exception ex){if(vxe)result.Add(new Reading{Name="VXE",Id=id,Source="USB HID",Status=ex.Message});}
   finally {if(pp!=IntPtr.Zero)HidD_FreePreparsedData(pp);CloseHandle(h);}
  }
  // Another utility may have opened this interface exclusively. Don't drop
  // its identity while SetupAPI still enumerates the exact same receiver.
  if(receiverPresent&&!result.Exists(x=>x.Id==receiver))
   result.Add(new Reading{Id=receiver,Name="VXE",Kind="mouse",Source="USB HID"});
  foreach(var row in result)if((row.Percent.HasValue||row.Charging)&&row.Source!="GameSir"&&!IsVxe(row.Id)){
   row.Link=AuraSystemBattery.BluetoothParent(row.Id);
   if(row.Link==null)row.UsbId=AuraSystemBattery.UsbParent(row.Id);
  }
  return result.ToArray();
 }
}
