using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static partial class AuraAudio {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum {
  [PreserveSig] int EnumAudioEndpoints(int flow,uint mask,out ICollection devices);
  [PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
  [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDevice {
  [PreserveSig] int Activate(ref Guid id,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object value);
  [PreserveSig] int OpenPropertyStore(uint access,out IStore store);
  [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)]out string value);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEndpoint {
  [PreserveSig] int RegisterControlChangeNotify(IntPtr p);[PreserveSig] int UnregisterControlChangeNotify(IntPtr p);[PreserveSig] int GetChannelCount(out uint count);
  [PreserveSig] int SetMasterVolumeLevel(float level,ref Guid context);[PreserveSig] int SetMasterVolumeLevelScalar(float level,ref Guid context);
  [PreserveSig] int GetMasterVolumeLevel(out float level);[PreserveSig] int GetMasterVolumeLevelScalar(out float level);
  [PreserveSig] int SetChannelVolumeLevel(uint channel,float level,ref Guid context);[PreserveSig] int SetChannelVolumeLevelScalar(uint channel,float level,ref Guid context);
  [PreserveSig] int GetChannelVolumeLevel(uint channel,out float level);[PreserveSig] int GetChannelVolumeLevelScalar(uint channel,out float level);
  [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,ref Guid context);[PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IManager {
  [PreserveSig] int GetAudioSessionControl(ref Guid id,uint flags,out IntPtr control);[PreserveSig] int GetSimpleAudioVolume(ref Guid id,uint flags,out IntPtr volume);
  [PreserveSig] int GetSessionEnumerator(out ISessions sessions);
  [PreserveSig] int RegisterSessionNotification(INewSession receiver);
  [PreserveSig] int UnregisterSessionNotification(INewSession receiver);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISessions {
  [PreserveSig] int GetCount(out int count);[PreserveSig] int GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
 }
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IControl {
  [PreserveSig] int GetState(out int state);[PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)]out string name);[PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)]string name,ref Guid context);
  [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)]out string path);[PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)]string path,ref Guid context);
  [PreserveSig] int GetGroupingParam(out Guid id);[PreserveSig] int SetGroupingParam(ref Guid id,ref Guid context);[PreserveSig] int RegisterAudioSessionNotification(IntPtr p);[PreserveSig] int UnregisterAudioSessionNotification(IntPtr p);
  [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);[PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);[PreserveSig] int GetProcessId(out uint pid);
  [PreserveSig] int IsSystemSoundsSession();[PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)]bool disabled);
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVolume {
  [PreserveSig] int SetMasterVolume(float level,ref Guid context);[PreserveSig] int GetMasterVolume(out float level);[PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,ref Guid context);[PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)]out bool mute);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ICollection {
  [PreserveSig] int GetCount(out uint count);
  [PreserveSig] int Item(uint index,out IDevice device);
 }
 [StructLayout(LayoutKind.Sequential)] struct Property { public Guid fmt;public uint index; }
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IStore {
  [PreserveSig] int Count(out uint count);
  [PreserveSig] int At(uint i,out Property key);
  [PreserveSig] int GetValue(ref Property key,IntPtr value);
 }
 [DllImport("ole32.dll")] static extern int PropVariantClear(IntPtr pv);
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class Policy {}
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPolicy {
  void GetMixFormat();void GetDeviceFormat();void ResetDeviceFormat();void SetDeviceFormat();
  void GetProcessingPeriod();void SetProcessingPeriod();void GetShareMode();void SetShareMode();
  void GetPropertyValue();void SetPropertyValue();
  [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
 }
 public sealed class AudioDevice {public string Name,Id; public bool Current; }
 public static AudioDevice[] Devices(bool input){
  int flow=input?1:0;
  IEnum audio=null;ICollection devices=null;IDevice current=null;
  var result=new List<AudioDevice>();
  try{
   audio=(IEnum)new Enumerator();
   string selected=audio.GetDefaultAudioEndpoint(flow,1,out current)>=0?DeviceId(current):"";
   Marshal.ThrowExceptionForHR(audio.EnumAudioEndpoints(flow,1,out devices));
   uint count;Marshal.ThrowExceptionForHR(devices.GetCount(out count));
   for(uint i=0;i<count;i++){
    IDevice dev=null;IStore store=null;
    IntPtr pv=Marshal.AllocCoTaskMem(24);Marshal.WriteInt16(pv,0);
    try{
     if(devices.Item(i,out dev)<0 || dev.OpenPropertyStore(0,out store)<0)continue;
     var key=new Property{fmt=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),index=14};
     if(store.GetValue(ref key,pv)<0 || Marshal.ReadInt16(pv)!=31)continue;
     string id=DeviceId(dev);
     result.Add(new AudioDevice{Id=id,Name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(pv,8)),Current=id==selected});
    }finally{PropVariantClear(pv);Marshal.FreeCoTaskMem(pv);Release(store);Release(dev);}
   }
   return result.ToArray();
  }finally{Release(current);Release(devices);Release(audio);}
 }
 public static void ChooseDevice(string id){
  IPolicy policy=(IPolicy)new Policy();
  try{
   Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id,1));
   Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id,0));
  }finally{Release(policy);}
 }
 public static bool Microphone(bool toggle,out string deviceId){
  IEnum audio=null;IDevice device=null;object value=null;
  try{
   audio=(IEnum)new Enumerator();
   Marshal.ThrowExceptionForHR(audio.GetDefaultAudioEndpoint(1,1,out device));
   deviceId=DeviceId(device);
   Guid id=typeof(IEndpoint).GUID,context=Guid.Empty;
   Marshal.ThrowExceptionForHR(device.Activate(ref id,23,IntPtr.Zero,out value));
   IEndpoint endpoint=(IEndpoint)value;bool muted;
   Marshal.ThrowExceptionForHR(endpoint.GetMute(out muted));
   if(toggle){
    Marshal.ThrowExceptionForHR(endpoint.SetMute(!muted,ref context));
    Marshal.ThrowExceptionForHR(endpoint.GetMute(out muted));
   }
   return muted;
  }finally{Release(value);Release(device);Release(audio);}
 }
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMeter { [PreserveSig] int GetPeakValue(out float peak); }
 static string meterApp="";
 public static void MeterApp(string app){
  lock(meterLock){
   if(meterApp==app)return;
   meterApp=app??"";StopMeter();
  }
 }
 // A session exposes amplitude only. Never fall back to another app's sound.
 sealed class AppSignal {
  internal IVolume Volume;
  internal IEndpoint Output;
 }
 static void ListenApp(string app,int token){
  var sources=new List<AppSignal>();var outputs=new List<object>();
  try{
   RenderEndpoints((device,id)=>{
    IManager manager=null;object output=null;
    try{
     manager=Manager(device);
     VisitSessions(manager,(control,state)=>{
      uint pid;
      if(state!=1||control.GetProcessId(out pid)!=0||pid==0||!(control is IMeter))return false;
      try{
       using(var process=Process.GetProcessById((int)pid))
        if(!String.Equals(process.ProcessName,app,StringComparison.OrdinalIgnoreCase))return false;
      }catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}
       catch(System.ComponentModel.Win32Exception){return false;}
      if(output==null){
       Guid iid=typeof(IEndpoint).GUID;
       Marshal.ThrowExceptionForHR(device.Activate(ref iid,23,IntPtr.Zero,out output));
       outputs.Add(output);
      }
      sources.Add(new AppSignal{Volume=(IVolume)control,Output=(IEndpoint)output});return true;
     });
    }finally{Release(manager);}
   });
   if(sources.Count==0){System.Threading.Thread.Sleep(450);return;}
   for(int k=0;k<50 && System.Threading.Volatile.Read(ref generation)==token;k++){
    bool muted;float peak=0;
    foreach(var item in sources){
     float v;
     if(item.Output.GetMute(out muted)>=0&&!muted&&item.Volume.GetMute(out muted)>=0&&!muted&&
        ((IMeter)item.Volume).GetPeakValue(out v)>=0&&v>peak)peak=v;
    }
    lock(meterLock){
     if(generation!=token)return;
     failed=false;lastFrame=Environment.TickCount;
     for(int i=0;i<5;i++)peaks[i]=Math.Max(peaks[i],Math.Min(1,Math.Sqrt(peak)*(1.55-.29*Math.Abs(i-2))));
    }
    System.Threading.Thread.Sleep(20);
   }
  }finally{
   foreach(var item in sources)Release(item.Volume);
   foreach(var item in outputs)Release(item);
  }
 }
 // Shared-mode WASAPI loopback on the render endpoint only.
 [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IClient {
  [PreserveSig] int Initialize(int mode,uint flags,long duration,long period,IntPtr format,IntPtr session);
  [PreserveSig] int GetBufferSize(out uint frames);
  [PreserveSig] int GetStreamLatency(out long latency);
  [PreserveSig] int GetCurrentPadding(out uint frames);
  [PreserveSig] int IsFormatSupported(int mode,IntPtr format,IntPtr closest);
  [PreserveSig] int GetMixFormat(out IntPtr format);
  [PreserveSig] int GetDevicePeriod(out long normal,out long minimum);
  [PreserveSig] int Start();
  [PreserveSig] int Stop();
  [PreserveSig] int Reset();
  [PreserveSig] int SetEventHandle(IntPtr handle);
  [PreserveSig] int GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object result);
 }
 [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ICapture {
  [PreserveSig] int GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr timestamp);
  [PreserveSig] int ReleaseBuffer(uint frames);
  [PreserveSig] int GetNextPacketSize(out uint frames);
 }

 // Complementary two-pole filters. Each channel has its own state so
 // opposite phases in stereo cannot cancel a whole band.
 struct Filter {
  double a,b,c,z1,z2;
  public Filter(double hz,int rate,bool high){
   double k=Math.Tan(Math.PI*Math.Min(hz/rate,.46)),d=1/(1+Math.Sqrt(2)*k+k*k);
   a=(high?1:k*k)*d;b=2*(k*k-1)*d;c=(1-Math.Sqrt(2)*k+k*k)*d;
   z1=z2=0;
  }
  public double Step(double x,double sign){
   double v=x*a,y=v+z1;
   z1=sign*v-b*y+z2;z2=v-c*y;
   return y;
  }
 }
 public sealed class Bands {
  readonly Filter[] low,high;
  readonly int channels;
  readonly double[] power=new double[5];
  public Bands(int rate,int count){
   if(rate<16000 || rate>384000 || count<1 || count>32)throw new ArgumentOutOfRangeException();
   channels=count;low=new Filter[4*count];high=new Filter[4*count];
   int[] edges={140,450,1500,4800};
   for(int i=0;i<low.Length;i++){
    low[i]=new Filter(edges[i%4],rate,false);
    high[i]=new Filter(edges[i%4],rate,true);
   }
  }
  public void Measure(float[] samples,int frames,double[] result){
   Array.Clear(power,0,5);
   for(int i=0;i<frames*channels;i++){
    double x=samples[i];
    if(double.IsNaN(x) || double.IsInfinity(x))x=0;
    int offset=(i%channels)*4;
    for(int j=0;j<4;j++){
     double y=low[offset+j].Step(x,2);
     power[j]+=y*y;
     x=high[offset+j].Step(x,-2);
    }
    power[4]+=x*x;
   }
   for(int j=0;j<5;j++){
    double rms=Math.Sqrt(power[j]/Math.Max(1,frames*channels));
    result[j]=rms<.0001?0:Math.Min(1,Math.Sqrt(rms*2.4));
   }
  }
 }
 static readonly object meterLock=new object();
 static readonly double[] peaks=new double[5];
 static int generation,lastFrame,lastRead;
 static bool running,failed;
 public static void StopMeter(){
  lock(meterLock){generation++;Array.Clear(peaks,0,5);failed=false;}
 }
 public static bool ReadBands(double[] values){
  lock(meterLock){
   lastRead=Environment.TickCount;
   if(!running){
    int token=generation;
    var thread=new System.Threading.Thread(new System.Threading.ThreadStart(delegate{Listen(token);}));
    thread.IsBackground=true;thread.SetApartmentState(System.Threading.ApartmentState.MTA);
    running=true;thread.Start();
   }
   if(unchecked(Environment.TickCount-lastFrame)>100)Array.Clear(peaks,0,5);
   for(int i=0;i<5;i++)values[i]=failed?0:Math.Max(peaks[i],values[i]*.69);
   Array.Clear(peaks,0,5);
   return !failed;
  }
 }
 static void Listen(int token){
  IEnum audio=null;IDevice device=null;object client=null,capture=null,output=null;
  IntPtr format=IntPtr.Zero;
  bool started=false;
  try{
   string app;lock(meterLock){app=meterApp;}
   if(app.Length>0){
    while(System.Threading.Volatile.Read(ref generation)==token &&
          unchecked(Environment.TickCount-System.Threading.Volatile.Read(ref lastRead))<3000)
     ListenApp(app,token);
    return;
   }
   audio=(IEnum)new Enumerator();
   Marshal.ThrowExceptionForHR(audio.GetDefaultAudioEndpoint(0,1,out device));
   string id=DeviceId(device);
   Guid iid=typeof(IEndpoint).GUID;
   Marshal.ThrowExceptionForHR(device.Activate(ref iid,23,IntPtr.Zero,out output));
   iid=typeof(IClient).GUID;
   Marshal.ThrowExceptionForHR(device.Activate(ref iid,23,IntPtr.Zero,out client));
   var stream=(IClient)client;
   Marshal.ThrowExceptionForHR(stream.GetMixFormat(out format));
   int kind=(ushort)Marshal.ReadInt16(format),channels=Marshal.ReadInt16(format,2);
   int rate=Marshal.ReadInt32(format,4),bits=Marshal.ReadInt16(format,14);
   if(kind==65534 && Marshal.ReadInt16(format,16)>=22)kind=Marshal.ReadInt32(format,24);
   if(!((kind==3 && bits==32) || (kind==1 && (bits==16 || bits==24 || bits==32))) ||
      Marshal.ReadInt16(format,12)!=channels*bits/8)throw new NotSupportedException();
   var bands=new Bands(rate,channels);
   Marshal.ThrowExceptionForHR(stream.Initialize(0,0x20000,800000,0,format,IntPtr.Zero));
   iid=typeof(ICapture).GUID;
   Marshal.ThrowExceptionForHR(stream.GetService(ref iid,out capture));
   var reader=(ICapture)capture;
   uint capacity;Marshal.ThrowExceptionForHR(stream.GetBufferSize(out capacity));
   var samples=new float[checked((int)capacity*channels)];
   var pcm=new byte[kind==1?samples.Length*(bits/8):0];
   var result=new double[5];
   Marshal.ThrowExceptionForHR(stream.Start());started=true;
   lock(meterLock){if(generation==token)failed=false;}
   int check=Environment.TickCount;
   while(System.Threading.Volatile.Read(ref generation)==token){
    int now=Environment.TickCount;
    if(unchecked(now-System.Threading.Volatile.Read(ref lastRead))>3000)break;
    if(unchecked(now-check)>=750){
     IDevice current=null;
     try{
      Marshal.ThrowExceptionForHR(audio.GetDefaultAudioEndpoint(0,1,out current));
      if(DeviceId(current)!=id)break;
     }finally{Release(current);}
     check=now;
    }
    uint frames,flags;IntPtr data;
    Marshal.ThrowExceptionForHR(reader.GetNextPacketSize(out frames));
    if(frames==0){System.Threading.Thread.Sleep(8);continue;}
    int hr=reader.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
    Marshal.ThrowExceptionForHR(hr);
    if(hr!=0 || frames==0){System.Threading.Thread.Sleep(8);continue;}
    try{
     int n=checked((int)frames*channels);
     if((flags&2)!=0 || data==IntPtr.Zero)Array.Clear(samples,0,n);
     else if(kind==3)Marshal.Copy(data,samples,0,n);
     else{
      int bytes=bits/8;
      Marshal.Copy(data,pcm,0,n*bytes);
      for(int i=0,p=0;i<n;i++,p+=bytes){
       int v=0;
       for(int k=0;k<bytes;k++)v|=pcm[p+k]<<(8*k);
       samples[i]=(v<<(32-bits))/2147483648f;
      }
     }
    }finally{reader.ReleaseBuffer(frames);}
    bands.Measure(samples,(int)frames,result);
    bool muted;float volume;
    Marshal.ThrowExceptionForHR(((IEndpoint)output).GetMute(out muted));
    Marshal.ThrowExceptionForHR(((IEndpoint)output).GetMasterVolumeLevelScalar(out volume));
    lock(meterLock){
     if(generation!=token)break;
     failed=false;lastFrame=Environment.TickCount;
     for(int i=0;i<5;i++)peaks[i]=muted || volume<=0?0:Math.Max(peaks[i],result[i]);
    }
   }
  }catch{lock(meterLock){if(generation==token)failed=true;}}
  finally{
   if(started)try{((IClient)client).Stop();}catch{}
   if(format!=IntPtr.Zero)Marshal.FreeCoTaskMem(format);
   Release(capture);Release(client);Release(output);Release(device);Release(audio);
   lock(meterLock){running=false;Array.Clear(peaks,0,5);}
  }
 }
 static string mixerId;
 static string DeviceId(IDevice device){
  string id;Marshal.ThrowExceptionForHR(device.GetId(out id));return id;
 }
 public static bool OutputChanged(){
  IEnum audio=null;IDevice device=null;
  try{
   audio=(IEnum)new Enumerator();
   Marshal.ThrowExceptionForHR(audio.GetDefaultAudioEndpoint(0,1,out device));
   return mixerId!=DeviceId(device);
  }finally{Release(device);Release(audio);}
 }
 static object DefaultOutput(Guid id) {
  IEnum audio=null;IDevice device=null;object value;
  try {
   audio=(IEnum)new Enumerator();
   Marshal.ThrowExceptionForHR(audio.GetDefaultAudioEndpoint(0,1,out device));
   Marshal.ThrowExceptionForHR(device.Activate(ref id,23,IntPtr.Zero,out value));
   return value;
  }finally{Release(device);Release(audio);}
 }
 public static int Adjust(int delta){
  object output=DefaultOutput(typeof(IEndpoint).GUID);
  try{
   IEndpoint device=(IEndpoint)output;
   Guid context=Guid.Empty;float level;
   Marshal.ThrowExceptionForHR(device.GetMasterVolumeLevelScalar(out level));
   int percent=Math.Max(0,Math.Min(100,(int)Math.Round(level*100)+delta));
   Marshal.ThrowExceptionForHR(device.SetMasterVolumeLevelScalar(percent/100f,ref context));
   Marshal.ThrowExceptionForHR(device.GetMasterVolumeLevelScalar(out level));
   return (int)Math.Round(level*100);
  }finally{Release(output);}
 }
 // The media source id is an executable name or an app id ending in "!name".
 public static bool MediaProcess(string source,string process,string package=""){
  if(String.IsNullOrEmpty(source))return false;
  bool packaged=source.IndexOf('!')>=0;
  if(packaged&&!String.IsNullOrEmpty(package))
   return String.Equals(source,package,StringComparison.OrdinalIgnoreCase);
  if(String.IsNullOrEmpty(process))return false;
  string name=source.Substring(Math.Max(source.LastIndexOf('!'),Math.Max(source.LastIndexOf('\\'),source.LastIndexOf('/')))+1);
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
  // A generic package entry point like !App must not target an unrelated App.exe.
  if(packaged&&name.Equals("App",StringComparison.OrdinalIgnoreCase))return false;
  // Firefox publishes a hash of its install folder.
  if(name.Length==16&&name.All(Uri.IsHexDigit))name="firefox";
  return String.Equals(name,process,StringComparison.OrdinalIgnoreCase);
 }
 // Sets the player's own volume when desired is 0..100; returns it, or -1 without a session.
 public static int MediaVolume(string source,int desired,Action<string,int> changed){
  if(String.IsNullOrEmpty(source))return -1;
  bool packaged=source.IndexOf('!')>=0;
  int result=-1;bool active=false;
  try{
   AppSessions((pid,volume,state)=>{
    string appId=packaged?AuraNative.ProcessAppId(pid):"";
    if(appId!=""){
     if(!MediaProcess(source,null,appId))return;
    }else using(var proc=Process.GetProcessById((int)pid))if(!MediaProcess(source,proc.ProcessName))return;
    if(desired>=0){
     Guid context=Guid.Empty;
     Marshal.ThrowExceptionForHR(volume.SetMasterVolume(Math.Min(100,desired)/100f,ref context));
     if(desired>0)volume.SetMute(false,ref context);
     if(changed!=null)changed(Identity(pid),Math.Min(100,desired));
    }
    float level;
    if((!active||state==1)&&volume.GetMasterVolume(out level)>=0){
     if(!active&&state==1){result=-1;active=true;}
     result=Math.Max(result,(int)Math.Round(level*100));
    }
   });
   return result;
  }catch{return -1;}
 }
 // Independent of the mixer. Match the executable path, including browser audio processes.
 public static int AppSound(string path,int desired) {
  if(String.IsNullOrEmpty(path))return -1;
  bool any=false,all=true;
  try{
   AppSessions((pid,volume,state)=>{
    if(!String.Equals(AuraNative.ProcessFile(pid),path,StringComparison.OrdinalIgnoreCase))return;
    bool muted;Guid context=Guid.Empty;
    if(desired==0||desired==1)Marshal.ThrowExceptionForHR(volume.SetMute(desired==1,ref context));
    if(volume.GetMute(out muted)>=0){any=true;all&=muted;}
   });
   return any?(all?1:0):-1;
  }catch{return -1;}
 }
 public class Row {public string Key,Name,Path,IconPath,Identity;public uint Pid;public int Percent;public bool Muted,Active;}
 public static string SessionKey(bool system,uint pid,string path){
  if(system)return "system";
  // A single executable can have multiple processes and multiple WASAPI sessions.
  return string.IsNullOrEmpty(path)?"pid:"+pid:"file:"+path.ToLowerInvariant();
 }
 static object endpointObject;
 static readonly Dictionary<string,IManager> mixerManagers=new Dictionary<string,IManager>(StringComparer.OrdinalIgnoreCase);
 // A routed app can be absent on the default render endpoint.
 static void RenderEndpoints(Action<IDevice,string> visit){
  IEnum audio=null;ICollection devices=null;
  try{
   audio=(IEnum)new Enumerator();
   Marshal.ThrowExceptionForHR(audio.EnumAudioEndpoints(0,1,out devices));
   uint count;Marshal.ThrowExceptionForHR(devices.GetCount(out count));
   for(uint i=0;i<count;i++){
    IDevice dev=null;
    try{
     if(devices.Item(i,out dev)>=0)visit(dev,DeviceId(dev));
    }catch(COMException){}finally{Release(dev);}
   }
  }finally{Release(devices);Release(audio);}
 }
 static IManager Manager(IDevice device){
  Guid iid=typeof(IManager).GUID;object value;
  Marshal.ThrowExceptionForHR(device.Activate(ref iid,23,IntPtr.Zero,out value));
  return (IManager)value;
 }
 // Returning true transfers the session reference to the visitor.
 static void VisitSessions(IManager manager,Func<IControl,int,bool> visit){
  ISessions sessions=null;
  try{
   Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out sessions));
   int n;Marshal.ThrowExceptionForHR(sessions.GetCount(out n));
   for(int i=0;i<n;i++){
    object session=null;
    try{
     if(sessions.GetSession(i,out session)<0||session==null)continue;
     int state;var control=(IControl)session;
     if(control.GetState(out state)>=0&&state!=2&&visit(control,state))session=null;
    }catch(COMException){}catch(InvalidCastException){}
    finally{Release(session);}
   }
  }finally{Release(sessions);}
 }
 static void AppSessions(Action<uint,IVolume,int> visit){
  RenderEndpoints((device,id)=>{
   IManager manager=null;
   try{
    manager=Manager(device);
    VisitSessions(manager,(control,state)=>{
     uint pid;
     try{
      if(control.GetProcessId(out pid)==0&&pid!=0&&control.IsSystemSoundsSession()==1)visit(pid,(IVolume)control,state);
     }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
     return false;
    });
   }finally{Release(manager);}
  });
 }
 // Called only by the open mixer. Ignore volume changes and session order.
 public static bool SessionsChanged(){
  bool changed=false;int count=0,seen=0;
  RenderEndpoints((device,id)=>{
   IManager manager;
   if(!mixerManagers.TryGetValue(id,out manager)){changed=true;return;}
   VisitSessions(manager,(session,state)=>{
    if(!held.Contains(session))changed=true;
    seen++;return false;
   });
   count++;
  });
  return changed||count!=mixerManagers.Count||seen!=held.Count;
 }
 internal static double PeakScale(float peak){
  return peak>0&& !Single.IsInfinity(peak)?Math.Sqrt(Math.Min(1,peak)):0;
 }
 internal static double Peak(string key){
  List<IVolume> volumes;float peak=0;
  if(groups.TryGetValue(key,out volumes))foreach(var v in volumes)try{
   var meter=v as IMeter;float value;bool muted;
   if(meter!=null&&v.GetMute(out muted)>=0&&!muted&&meter.GetPeakValue(out value)>=0&&value>peak)peak=value;
  }catch(COMException){}catch(InvalidComObjectException){}
  return PeakScale(peak);
 }
 static readonly List<object> held=new List<object>();
 static readonly Dictionary<string,List<IVolume>> groups=new Dictionary<string,List<IVolume>>();
 static void Release(object value){if(value!=null && Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
 public static void Close(){mixerId=null;foreach(var manager in mixerManagers.Values)Release(manager);mixerManagers.Clear();groups.Clear();foreach(object value in held)Release(value);held.Clear();Release(endpointObject);endpointObject=null;}
 public static Row[] Open() {return Open(true);}
 public static Row[] Open(Func<uint,string> resolve) {return Open(true,resolve);}
 public static Row[] OpenMaster() {return Open(false);}
 static Row[] Open(bool enumerateSessions,Func<uint,string> resolve=null) {
  Close();IEnum enumerator=null;IDevice device=null;
  try {
   enumerator=(IEnum)new Enumerator();int hr=enumerator.GetDefaultAudioEndpoint(0,1,out device);Marshal.ThrowExceptionForHR(hr);
   Guid id=typeof(IEndpoint).GUID;Marshal.ThrowExceptionForHR(device.Activate(ref id,23,IntPtr.Zero,out endpointObject));
   mixerId=DeviceId(device);
   float level;bool mute;
   Marshal.ThrowExceptionForHR(((IEndpoint)endpointObject).GetMasterVolumeLevelScalar(out level));
   Marshal.ThrowExceptionForHR(((IEndpoint)endpointObject).GetMute(out mute));
   var rows=new List<Row>();rows.Add(new Row{Key="master",Name="Общая громкость",Percent=(int)Math.Round(level*100),Muted=mute});
   if(!enumerateSessions)return rows.ToArray();
   var info=new Dictionary<string,Row>();
   RenderEndpoints((dev,output)=>{
    IManager manager=Manager(dev);mixerManagers.Add(output,manager);
    VisitSessions(manager,(control,state)=>{
     uint pid;control.GetProcessId(out pid);bool system=control.IsSystemSoundsSession()==0;
     string name=system?"Системные звуки":"Приложение "+pid,path=null;
     string sessionIcon=null;
     if(!system){
      if(pid!=0)try{
       if(resolve!=null)path=resolve(pid);
       if(!String.IsNullOrEmpty(path))name=System.IO.Path.GetFileNameWithoutExtension(path);
       else using(var process=Process.GetProcessById((int)pid)){name=process.ProcessName;path=process.MainModule.FileName;}
      }catch{}
      try{control.GetIconPath(out sessionIcon);}catch{}
      if(String.IsNullOrEmpty(path))try{
       string display;if(control.GetDisplayName(out display)==0&&!String.IsNullOrWhiteSpace(display)&&!display.StartsWith("@"))name=display.Trim();
      }catch{}
     }
     string key=SessionKey(system,pid,path);
     var volume=(IVolume)control;
     if(!groups.ContainsKey(key)){groups[key]=new List<IVolume>();info[key]=new Row{Key=key,Name=name,Path=path,Pid=pid};}
     if(String.IsNullOrEmpty(info[key].IconPath))info[key].IconPath=sessionIcon;
     if(state==1&&!info[key].Active)info[key].Pid=pid;
     groups[key].Add(volume);info[key].Active|=state==1;held.Add(control);return true;
    });
   });
   foreach(var pair in groups) {
    var current=ReadLevel(pair.Key);if(current==null)continue;
    var row=info[pair.Key];
    if(row.Key!="system"&&row.Pid!=0)row.Identity=MixerIdentity(row.Path,AuraNative.ProcessAppId(row.Pid));
    row.Percent=current.Percent;row.Muted=current.Muted;rows.Add(row);
   }
   return rows.ToArray();
  }catch{Close();throw;}finally{Release(device);Release(enumerator);}
 }
 public static Row ReadLevel(string key){
  float level;bool muted;
  if(key=="master"){
   if(endpointObject==null)return null;
   var endpoint=(IEndpoint)endpointObject;
   Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out level));
   Marshal.ThrowExceptionForHR(endpoint.GetMute(out muted));
   return new Row{Key=key,Percent=(int)Math.Round(level*100),Muted=muted};
  }
  List<IVolume> list;
  if(!groups.TryGetValue(key,out list))return null;
  double sum=0;int count=0;bool allMuted=true,active=false;
  foreach(var v in list){
   int state;
   if(((IControl)v).GetState(out state)<0||state==2||(active&&state!=1)||
      v.GetMasterVolume(out level)<0||v.GetMute(out muted)<0)continue;
   // Ignore the dormant session on the old output once the app has moved.
   if(!active&&state==1){active=true;count=0;sum=0;allMuted=true;}
   sum+=level;count++;allMuted&=muted;
  }
  if(count==0)return null;
  return new Row{Key=key,Percent=(int)Math.Round(sum*100/count),Muted=allMuted};
 }
 public static void SetLevel(string key,int percent) {
  float level=Math.Max(0,Math.Min(100,percent))/100f;Guid context=Guid.Empty;
  if(key=="master"){if(endpointObject!=null)Marshal.ThrowExceptionForHR(((IEndpoint)endpointObject).SetMasterVolumeLevelScalar(level,ref context));}
  else if(groups.ContainsKey(key)){foreach(var volume in groups[key])Marshal.ThrowExceptionForHR(volume.SetMasterVolume(level,ref context));}
 }
 public static void Mute(string key,bool muted){Guid context=Guid.Empty;if(key=="master"){if(endpointObject!=null)Marshal.ThrowExceptionForHR(((IEndpoint)endpointObject).SetMute(muted,ref context));}else if(groups.ContainsKey(key)){foreach(var volume in groups[key])Marshal.ThrowExceptionForHR(volume.SetMute(muted,ref context));}}
}
