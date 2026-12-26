using System;
using System.Runtime.InteropServices;

public static partial class AuraAudio {
 [ComImport,Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ITopology {
  [PreserveSig] int GetConnectorCount(out uint count);
  [PreserveSig] int GetConnector(uint index,out IConnector connector);
 }
 [ComImport,Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IConnector {
  void Type(out int type);void Flow(out int flow);void ConnectTo(IConnector other);void Disconnect();
  void Connected(out int yes);void ConnectedTo(out IConnector other);void ConnectorId(out IntPtr id);
  [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)]out string id);
 }
 [StructLayout(LayoutKind.Sequential)] struct KsRequest {public Guid set;public uint id,flags;}
 [ComImport,Guid("28F54685-06FD-11D2-B27A-00A0C9223196"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IKsControl {
  [PreserveSig] int KsProperty(ref KsRequest request,uint length,IntPtr data,uint size,out uint written);
 }
 internal static bool MatchesBluetooth(string filter,string address){
  return filter!=null&&address!=null&&address.Length==12&&address!="000000000000"&&
   System.Linq.Enumerable.All(address,Uri.IsHexDigit)&&filter.IndexOf("BTH",StringComparison.OrdinalIgnoreCase)>=0&&
   System.Text.RegularExpressions.Regex.IsMatch(filter,"(?i)(?<![0-9a-f])"+address+"(?![0-9a-f])");
 }
 // Only send the documented one-shot Bluetooth audio request to a matched render adapter.
 // A null command is a read-only lookup of the corresponding output endpoint.
 internal static string BluetoothOutput(string address,bool? connect){
  IEnum audio=null;ICollection devices=null;
  try{
   audio=(IEnum)new Enumerator();
   uint count;
   if(audio.EnumAudioEndpoints(0,9,out devices)<0||devices.GetCount(out count)<0)return null;
   for(uint i=0;i<count;i++){
    IDevice output=null,adapter=null;object topology=null,control=null;IConnector connector=null;
    try{
     Guid topo=typeof(ITopology).GUID,ks=typeof(IKsControl).GUID;
     string filter;
     if(devices.Item(i,out output)<0||output.Activate(ref topo,23,IntPtr.Zero,out topology)<0||
       ((ITopology)topology).GetConnector(0,out connector)<0||connector.GetDeviceIdConnectedTo(out filter)<0||
       !MatchesBluetooth(filter,address))continue;
     string id=DeviceId(output);
     if(!connect.HasValue)return id;
     if(audio.GetDevice(filter,out adapter)<0||adapter.Activate(ref ks,23,IntPtr.Zero,out control)<0)continue;
     var request=new KsRequest{set=new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"),id=connect.Value?0u:1u,flags=1};
     uint written;
     if(((IKsControl)control).KsProperty(ref request,(uint)Marshal.SizeOf(typeof(KsRequest)),IntPtr.Zero,0,out written)>=0)return id;
    }finally{Release(control);Release(adapter);Release(connector);Release(topology);Release(output);}
   }
  }catch(COMException){}catch(InvalidCastException){}
  finally{Release(devices);Release(audio);}
  return null;
 }
}
