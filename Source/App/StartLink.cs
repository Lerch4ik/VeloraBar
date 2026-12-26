using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

internal sealed partial class Aura {
 // WScript.Shell can convert filenames to the active ANSI code page. Use
 // IShellLinkW and IPersistFile so names and game arguments stay Unicode.
 [ComImport,Guid("00021401-0000-0000-C000-000000000046")]
 sealed class ShellLinkObject {}
 [ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("000214F9-0000-0000-C000-000000000046")]
 interface IStartLink {
  void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,IntPtr data,uint flags);
  void GetIDList(out IntPtr list);
  void SetIDList(IntPtr list);
  void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder text,int count);
  void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
  void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir,int count);
  void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
  void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder args,int count);
  void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
  void GetHotkey(out short key);
  void SetHotkey(short key);
  void GetShowCmd(out int value);
  void SetShowCmd(int value);
  void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)] StringBuilder path,int count,out int index);
  void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path,int index);
  void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path,uint reserved);
  void Resolve(IntPtr owner,uint flags);
  void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
 }
 [DllImport("shell32.dll",ExactSpelling=true)]
 static extern int SHGetNameFromIDList(IntPtr item,uint format,out IntPtr name);
 // A virtual shortcut can have an AppsFolder PIDL but no filesystem path.
 // Read only the application namespace, never resolve the shortcut or run it.
 static string VirtualStartTarget(IStartLink link){
  IntPtr item=IntPtr.Zero,name=IntPtr.Zero;
  const string apps=@"::{4234D49B-0245-4DF3-B780-3893943456E1}\";
  try{
   link.GetIDList(out item);
   if(item==IntPtr.Zero||SHGetNameFromIDList(item,0x80028000,out name)!=0||name==IntPtr.Zero)return "";
   string path=Marshal.PtrToStringUni(name);
   if(path.StartsWith(apps,StringComparison.OrdinalIgnoreCase))path=@"shell:AppsFolder\"+path.Substring(apps.Length);
   return path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)&&Profile.SafePin(path)?path:"";
  }finally{
   if(name!=IntPtr.Zero)Marshal.FreeCoTaskMem(name);
   if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);
  }
 }
 static string ReadLinkTarget(string path,out string arguments,bool includeVirtual=false){
  var link=(IStartLink)(object)new ShellLinkObject();
  try{
   ((IPersistFile)link).Load(path,0);
   var dest=new StringBuilder(2048);
   var args=new StringBuilder(8192);
   // Read only. Resolving a missing target can search the network or prompt.
   link.GetPath(dest,dest.Capacity,IntPtr.Zero,4);
   link.GetArguments(args,args.Capacity);
   arguments=args.ToString();
   if(includeVirtual&&dest.Length==0)return VirtualStartTarget(link);
   return Environment.ExpandEnvironmentVariables(dest.ToString());
  }finally{Marshal.ReleaseComObject(link);}
 }
}
