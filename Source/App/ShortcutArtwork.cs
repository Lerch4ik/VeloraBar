using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

internal sealed partial class Aura {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct ShellFileInfo {
  internal IntPtr icon;
  internal int index;
  internal uint attrs;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)] internal string type;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr SHGetFileInfoW(IntPtr pidl,uint attrs,out ShellFileInfo info,uint size,uint flags);

 static IntPtr NamespaceIcon(string path){
  IntPtr item=IntPtr.Zero;
  try{
   uint attributes;
   if(SHParseDisplayName(path,IntPtr.Zero,out item,0,out attributes)!=0||item==IntPtr.Zero)return IntPtr.Zero;
   ShellFileInfo info;
   // SHGFI_PIDL | SHGFI_ICON, caller owns the returned HICON.
   SHGetFileInfoW(item,0,out info,(uint)Marshal.SizeOf(typeof(ShellFileInfo)),0x108);
   return info.icon;
  }finally{if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);}
 }
 static IntPtr ResourceIcon(string name,int index,string shortcut){
  if(String.IsNullOrWhiteSpace(name))return IntPtr.Zero;
  string file=Environment.ExpandEnvironmentVariables(name.Trim().Trim('"'));
  if(!Path.IsPathRooted(file))file=Path.Combine(Path.GetDirectoryName(shortcut),file);
  int unused;
  if(!AuraNative.LocalIcon(file,out file,out unused)||new DriveInfo(file.Substring(0,3)).DriveType!=DriveType.Fixed||!File.Exists(file))return IntPtr.Zero;
  return AuraNative.ResourceIcon(file,index);
 }
 // Read icon metadata without invoking the shortcut or opening a game URI.
 static IntPtr ShortcutIcon(string path,out string target){
  target=null;
  if(GameLink(path)){
   if(GameAddress(path)==null)return IntPtr.Zero;
   string file=null;int index=0;
   foreach(string line in File.ReadLines(path)){
    if(line.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))file=line.Substring(9);
    if(line.StartsWith("IconIndex=",StringComparison.OrdinalIgnoreCase))int.TryParse(line.Substring(10),out index);
   }
   return ResourceIcon(file,index,path);
  }
  if(!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
  var link=(IStartLink)(object)new ShellLinkObject();
  try{
   ((IPersistFile)link).Load(path,0);
   var text=new StringBuilder(2048);
   int index;link.GetIconLocation(text,text.Capacity,out index);
   var icon=ResourceIcon(text.ToString(),index,path);
   if(icon!=IntPtr.Zero)return icon;
   text.Clear();link.GetPath(text,text.Capacity,IntPtr.Zero,4);
   target=text.Length==0?VirtualStartTarget(link):Environment.ExpandEnvironmentVariables(text.ToString());
   return IntPtr.Zero;
  }finally{ReleaseStartObject(link);}
 }
 internal static void LoadArtwork(AuraNative.IconResult result,string path,int size){
  if(String.IsNullOrEmpty(path))return;
  if(!path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)&&!File.Exists(path))return;
  string target=null;
  try{result.Icon=ShortcutIcon(path,out target);}catch{}
  if(result.Icon!=IntPtr.Zero)return;
  try{result.Bitmap=AuraNative.FileBitmap(path,size);}catch{}
  if(result.Bitmap!=IntPtr.Zero)return;
  if(!Profile.SafePin(target)||(!target.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)&&
     new DriveInfo(target.Substring(0,3)).DriveType!=DriveType.Fixed))target=path;
  if(target!=path)try{result.Bitmap=AuraNative.FileBitmap(target,size);}catch{}
  if(result.Bitmap!=IntPtr.Zero)return;
  if(target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
   try{result.Icon=ResourceIcon(target,0,path);}catch{}
  if(result.Icon==IntPtr.Zero&&!GameLink(target))
   try{result.Icon=NamespaceIcon(target);}catch{}
 }
}
