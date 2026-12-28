using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

internal sealed partial class Aura {
 // Document pins have their own allowlist. Neither the app catalog nor the
 // Windows layout importer should ever discover or activate these files.
 const string StartDocumentPattern=
  "*.txt;*.md;*.rtf;*.pdf;*.epub;*.fb2;*.doc;*.docx;*.odt;*.xls;*.xlsx;*.ods;*.csv;*.tsv;*.ppt;*.pptx;*.odp;"+
  "*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff;*.webp;*.heic;*.avif;*.ico;"+
  "*.mp3;*.wav;*.flac;*.aac;*.m4a;*.ogg;*.opus;*.wma;*.mp4;*.m4v;*.mov;*.avi;*.mkv;*.webm;*.wmv;*.mpg;*.mpeg";
 static readonly HashSet<string> StartDocumentExtensions=new HashSet<string>(
  StartDocumentPattern.Split(';').Select(mask=>mask.Substring(1)),StringComparer.OrdinalIgnoreCase);
 static bool StartDocument(string path){
  if(String.IsNullOrEmpty(path)||path.Length>=1024)return false;
  int dot=path.LastIndexOf('.');
  if(dot<4||!StartDocumentExtensions.Contains(path.Substring(dot)))return false;
  if(!Regex.IsMatch(path,@"\A[A-Za-z]:\\[^""<>:|?*/\x00-\x1f]+\z"))return false;
  foreach(var part in path.Substring(3).Split('\\')){
   // Reject path traversal, Win32 normalization, device names and files
   // sent to the Recycle Bin (their original file IDs can still resolve).
   if(part.Length==0||part.EndsWith(".",StringComparison.Ordinal)||part.EndsWith(" ",StringComparison.Ordinal)||
      part.Equals("$Recycle.Bin",StringComparison.OrdinalIgnoreCase)||
      Regex.IsMatch(part,@"\A(?:CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|(?:COM|LPT)[0-9¹²³]) *(?:\.|\z)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return false;
  }
  return true;
 }
 static bool LocalDocumentDrive(string path){
  var type=new DriveInfo(path.Substring(0,3)).DriveType;
  return type==DriveType.Fixed||type==DriveType.Removable||type==DriveType.CDRom||type==DriveType.Ram;
 }
 static Entry ReadStartDocument(string path){
  string directory;
  return ReadStartDocument(path,out directory);
 }
 static Entry ReadStartDocument(string path,out string directory){
  directory=null;
  if(!StartDocument(path))return null;
  try{
   if(!LocalDocumentDrive(path))return null;
   // Check parents from the local root before following a possible junction.
   const FileAttributes blocked=FileAttributes.ReparsePoint|FileAttributes.Offline;
   for(int i=path.IndexOf('\\',3);i>=0;i=path.IndexOf('\\',i+1))
    if((File.GetAttributes(path.Substring(0,i))&(FileAttributes.Directory|blocked))!=FileAttributes.Directory)return null;
   directory=Path.GetDirectoryName(path);
   var file=new FileInfo(path);
   if(!file.Exists||(file.Attributes&blocked)!=0)return null;
   return new Entry{path=path,title=file.Name,fileId=StartFileKey(path),stamp=file.LastWriteTimeUtc.Ticks};
  }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
  return null;
 }

 // Look up only the selected file. The volume hint is a normal directory
 // handle and both opens request metadata only. Unsupported file systems
 // fall back to the missing tile and the manual picker.
 [StructLayout(LayoutKind.Sequential)]
 struct StartFileId {
  public uint size,type;
  public ulong index,reserved;
 }
 [DllImport("kernel32.dll",ExactSpelling=true)]
 static extern SafeFileHandle OpenFileById(SafeFileHandle volume,ref StartFileId id,uint access,uint share,IntPtr security,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern uint GetFinalPathNameByHandleW(SafeFileHandle file,StringBuilder path,uint size,uint flags);
 static string MovedStartDocument(Entry pin){
  ulong number;
  if(String.IsNullOrEmpty(pin.fileId)||pin.fileId.Length!=40||
     !UInt64.TryParse(pin.fileId.Substring(8,16),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out number)||
     !LocalDocumentDrive(pin.path))return null;
  const uint directoryHandle=0x02000000,openReparsePoint=0x00200000,noRecall=0x00100000;
  using(var root=OpenStartFile(pin.path.Substring(0,3),0,7,IntPtr.Zero,3,directoryHandle,IntPtr.Zero)){
   if(root.IsInvalid)return null;
   var id=new StartFileId{size=(uint)Marshal.SizeOf(typeof(StartFileId)),index=number};
   using(var file=OpenFileById(root,ref id,0,7,IntPtr.Zero,openReparsePoint|noRecall)){
    if(file.IsInvalid)return null;
    var path=new StringBuilder(1028);
    uint count=GetFinalPathNameByHandleW(file,path,(uint)path.Capacity,0);
    if(count<=4||count>=path.Capacity||path.ToString(0,4)!=@"\\?\")return null;
    return path.ToString(4,(int)count-4);
   }
  }
 }
 static void IndexStartDocument(StartIndex index,Entry pin,List<KeyValuePair<string,bool>> watch){
  if(!StartDocument(pin.path))return;
  index.checkedPaths.Add(pin.path);
  string directory;
  var file=ReadStartDocument(pin.path,out directory);
  if(file==null){
   string movedDirectory;
   var moved=ReadStartDocument(MovedStartDocument(pin),out movedDirectory);
   // Check the volume and creation time as well as the file number.
   if(moved!=null&&moved.fileId==pin.fileId){file=moved;directory=movedDirectory;}
  }
  index.Add(file,false);
  if(directory!=null&&directory.Length>3&&watch.Count<48&&!watch.Any(x=>String.Equals(x.Key,directory,StringComparison.OrdinalIgnoreCase)))
   watch.Add(new KeyValuePair<string,bool>(directory,false));
 }
}
