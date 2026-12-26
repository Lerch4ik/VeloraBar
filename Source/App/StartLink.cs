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
 static string ReadLinkTarget(string path,out string arguments){
  var link=(IStartLink)(object)new ShellLinkObject();
  try{
   ((IPersistFile)link).Load(path,0);
   var dest=new StringBuilder(2048);
   var args=new StringBuilder(8192);
   // Read only. Resolving a missing target can search the network or prompt.
   link.GetPath(dest,dest.Capacity,IntPtr.Zero,4);
   link.GetArguments(args,args.Capacity);
   arguments=args.ToString();
   return Environment.ExpandEnvironmentVariables(dest.ToString());
  }finally{Marshal.ReleaseComObject(link);}
 }
}
