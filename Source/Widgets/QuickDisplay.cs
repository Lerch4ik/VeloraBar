using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;

// Bind controls to the display hosting the clicked panel. Never guess which
// screen to change if the device has moved or is part of a mirrored pair.
internal sealed class QuickDisplay {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct DisplayDevice {
  public int Size;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Title;
  public int Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct Physical {
  public IntPtr Handle;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
 }
 // Public display fields in DEVMODEW. Do not copy any driver-specific bytes.
 [StructLayout(LayoutKind.Explicit,Size=220)]
 internal struct Mode {
  [FieldOffset(68)] public ushort Size;
  [FieldOffset(72)] public uint Fields;
  [FieldOffset(84)] public int Orientation;
  [FieldOffset(168)] public int Bits;
  [FieldOffset(172)] public int Width;
  [FieldOffset(176)] public int Height;
  [FieldOffset(180)] public int Flags;
  [FieldOffset(184)] public int Rate;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string name,uint index,ref DisplayDevice device,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string name,int index,ref Mode mode);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string name,ref Mode mode,IntPtr owner,uint flags,IntPtr param);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref AuraDesk.Display display);
 [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr screen,out uint count);
 [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr screen,uint count,[Out] Physical[] monitors);
 [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count,[In] Physical[] monitors);
 [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr screen,out uint min,out uint current,out uint max);
 [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr screen,uint value);
 string name,identity,instance;
 IntPtr window;
 Mode initialMode;
 byte[] levels;
 internal string Title;
 internal int[] Rates=new int[0];
 internal int Rate;
 internal int? Brightness;
 internal bool BuiltIn{get{return instance!=null;}}
 internal static bool Compatible(Mode current,Mode next){
  return current.Width==next.Width&&current.Height==next.Height&&current.Bits==next.Bits&&
   current.Orientation==next.Orientation&&current.Flags==next.Flags&&next.Rate>1&&next.Rate<2000;
 }
 static bool GetDevice(string name,out DisplayDevice device){
  device=new DisplayDevice{Size=Marshal.SizeOf(typeof(DisplayDevice))};
  var other=device;
  return EnumDisplayDevices(name,0,ref device,1)&&!String.IsNullOrEmpty(device.Id)&&!EnumDisplayDevices(name,1,ref other,1);
 }
 bool StillAttached(){
  DisplayDevice current;
  return GetDevice(name,out current)&&String.Equals(identity,current.Id,StringComparison.OrdinalIgnoreCase);
 }
 bool ReadMode(int index,out Mode mode){
  mode=new Mode{Size=(ushort)Marshal.SizeOf(typeof(Mode))};
  return EnumDisplaySettings(name,index,ref mode);
 }
 internal static QuickDisplay Probe(string name,IntPtr window){
  var display=new QuickDisplay{name=name,window=window,Title="Текущий монитор"};
  DisplayDevice device;
  if(!GetDevice(name,out device))return display;
  display.identity=device.Id;
  if(!String.IsNullOrWhiteSpace(device.Title))display.Title=device.Title;
  Mode current;
  if(display.ReadMode(-1,out current)&&current.Rate>1){
   display.initialMode=current;display.Rate=current.Rate;
   var rates=new SortedSet<int>{current.Rate};
   Mode item;
   for(int i=0;i<4096&&display.ReadMode(i,out item);i++)
    if(Compatible(current,item))rates.Add(item.Rate);
   display.Rates=rates.ToArray();
  }
  // Internal monitors normally expose WMI levels, external monitors DDC/CI.
  try{display.Brightness=display.InternalBrightness(null);}catch(ManagementException){}catch(UnauthorizedAccessException){}catch(COMException){}
  if(!display.Brightness.HasValue)display.Brightness=display.Ddc(null);
  return display;
 }
 internal static string InstanceName(string path){
  if(String.IsNullOrEmpty(path)||!path.StartsWith(@"\\?\DISPLAY#",StringComparison.OrdinalIgnoreCase))return null;
  int end=path.IndexOf("#{",StringComparison.Ordinal);
  return end<5?null:path.Substring(4,end-4).Replace('#','\\');
 }
 internal static byte ClosestLevel(byte[] supported,int percent){
  int value=Math.Max(0,Math.Min(100,percent));
  return supported==null||supported.Length==0?(byte)value:supported.OrderBy(x=>Math.Abs(x-value)).First();
 }
 int? InternalBrightness(int? requested){
  string target=InstanceName(identity);
  if(target==null)return null;
  string cls=requested.HasValue?"WmiMonitorBrightnessMethods":"WmiMonitorBrightness";
  using(var search=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM "+cls+" WHERE Active = TRUE")){
   search.Options.Timeout=TimeSpan.FromSeconds(2);
   using(var rows=search.Get())foreach(ManagementObject row in rows)using(row){
    var id=row["InstanceName"] as string;
    if(id==null||!id.StartsWith(target+"_",StringComparison.OrdinalIgnoreCase))continue;
    if(requested.HasValue){
     if(!String.Equals(id,instance,StringComparison.OrdinalIgnoreCase))continue;
     byte level=ClosestLevel(levels,requested.Value);
     var result=row.InvokeMethod("WmiSetBrightness",new object[]{0u,level});
     return result!=null&&Convert.ToUInt32(result)==0?(int?)level:null;
    }
    if(row["CurrentBrightness"]==null)continue;
    int actual=Convert.ToInt32(row["CurrentBrightness"]);
    if(actual<0||actual>100)continue;
    levels=row["Level"] as byte[];instance=id;return actual;
   }
  }
  return null;
 }
 // A refresh-rate switch can replace HMONITOR without changing the panel
 // window. Reacquire from the panel, then verify both display and device.
 IntPtr PhysicalScreen(){
  IntPtr monitor=MonitorFromWindow(window,0);
  var info=new AuraDesk.Display{Size=Marshal.SizeOf(typeof(AuraDesk.Display))};
  return monitor!=IntPtr.Zero&&GetMonitorInfo(monitor,ref info)&&
   String.Equals(info.Name,name,StringComparison.OrdinalIgnoreCase)&&StillAttached()?monitor:IntPtr.Zero;
 }
 int? Ddc(int? requested){
  IntPtr monitor=PhysicalScreen();
  if(monitor==IntPtr.Zero)return null;
  uint count;
  if(!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out count)||count!=1)return null;
  var screens=new Physical[1];
  if(!GetPhysicalMonitorsFromHMONITOR(monitor,1,screens))return null;
  try{
   var handle=screens[0].Handle;
   uint min,actual,max;
   if(!GetMonitorBrightness(handle,out min,out actual,out max)||max<=min||actual<min||actual>max)return null;
   if(requested.HasValue){
    uint target=min+(uint)Math.Round((max-min)*(requested.Value/100.0));
    if(PhysicalScreen()!=monitor||!SetMonitorBrightness(handle,target))return null;
    actual=target;
   }
   return (int)Math.Round((actual-min)*100d/(max-min));
  }finally{DestroyPhysicalMonitors(1,screens);}
 }
 internal int? ChangeBrightness(int percent){
  if(!Brightness.HasValue||percent<0||percent>100||!StillAttached())return null;
  return BuiltIn?InternalBrightness(percent):Ddc(percent);
 }
 internal int? CurrentRate(){
  Mode current;
  return StillAttached()&&ReadMode(-1,out current)&&Compatible(initialMode,current)?(int?)current.Rate:null;
 }
 internal bool SetRate(int previous,int next,bool persist){
  Mode mode;
  if(!Rates.Contains(next)||!StillAttached()||!ReadMode(-1,out mode)||!Compatible(initialMode,mode)||mode.Rate!=previous)return false;
  mode.Fields=0x00400000; // DM_DISPLAYFREQUENCY, leave resolution and topology untouched
  mode.Rate=next;
  if(ChangeDisplaySettingsEx(name,ref mode,IntPtr.Zero,2,IntPtr.Zero)!=0)return false; // CDS_TEST
  if(ChangeDisplaySettingsEx(name,ref mode,IntPtr.Zero,persist?1u:0u,IntPtr.Zero)!=0)return false;
  return CurrentRate()==next;
 }
}
