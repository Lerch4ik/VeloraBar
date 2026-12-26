using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 // Explorer can rename the same file, or an installer can replace it with a
 // different shortcut to the same target. Keep the two identities separate.
 [StructLayout(LayoutKind.Sequential)]
 struct StartFileInfo {
  public uint attributes;
  public System.Runtime.InteropServices.ComTypes.FILETIME created,accessed,written;
  public uint volume,sizeHigh,sizeLow,links,indexHigh,indexLow;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,EntryPoint="CreateFileW",ExactSpelling=true)]
 static extern SafeFileHandle OpenStartFile(string path,uint access,uint share,IntPtr security,uint disposition,uint flags,IntPtr template);
 [DllImport("kernel32.dll",EntryPoint="GetFileInformationByHandle")]
 static extern bool StartFileInfoFor(SafeFileHandle file,out StartFileInfo info);
 static string StartFileKey(string path){
  using(var file=OpenStartFile(path,0,7,IntPtr.Zero,3,0,IntPtr.Zero)){
   StartFileInfo info;
   if(file.IsInvalid||!StartFileInfoFor(file,out info)||(info.indexHigh|info.indexLow)==0)return "";
   return String.Format("{0:X8}{1:X8}{2:X8}{3:X8}{4:X8}",info.volume,info.indexHigh,info.indexLow,info.created.dwHighDateTime,info.created.dwLowDateTime);
  }
 }
 static bool GameLink(string path){
  return !String.IsNullOrEmpty(path)&&path.Length<1024&&Regex.IsMatch(path,@"\A[a-z]:\\[^""\r\n:]+\.url\z",RegexOptions.IgnoreCase);
 }
 static bool StartPath(string path){return Profile.SafePin(path)||GameLink(path);}
 // Only launch a validated game URI. Never pass an arbitrary Internet shortcut to the shell.
 static string GameAddress(string path){
  try{
   if(!GameLink(path)||new FileInfo(path).Length>32768)return null;
   foreach(string line in File.ReadLines(path)){
    if(!line.StartsWith("URL=",StringComparison.OrdinalIgnoreCase))continue;
    string uri=line.Substring(4).Trim();
    return Regex.IsMatch(uri,@"\A(?:steam://(?:rungameid|run)/[0-9]+|com\.epicgames\.launcher://apps/[a-z0-9._:%-]+\?action=launch&silent=true|uplay://launch/[0-9]+/[0-9]+|goggalaxy://launch/[0-9]+)\z",RegexOptions.IgnoreCase)?uri:null;
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  return null;
 }
 static string StartTarget(string path,string args){
  if(String.IsNullOrWhiteSpace(path))return "";
  // Do not store shortcut arguments in the profile. Games and browser profiles
  // frequently share one executable and differ only by arguments.
  using(var hash=System.Security.Cryptography.SHA256.Create()){
   string key=Profile.Id(Profile.LinkTarget(path,args))+"\n"+(args??"").Trim();
   return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(key)));
  }
 }
 static bool StartShortcut(string path){
  return path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||GameLink(path);
 }
 static void ReleaseStartObject(object value){
  if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);
 }
 static Entry ReadStartFile(string path,object script){
  if(!StartPath(path)||!File.Exists(path))return null;
  var info=new FileInfo(path);
  if((info.Attributes&FileAttributes.ReparsePoint)!=0)return null;
  string title=Path.GetFileNameWithoutExtension(info.Name);
  if(String.IsNullOrWhiteSpace(title))return null;
  var entry=new Entry{path=path,title=title,fileId=StartFileKey(path),stamp=info.LastWriteTimeUtc.Ticks};
  if(GameLink(path)){
   string uri=GameAddress(path);
   if(uri==null)return null;
   entry.target=StartTarget(uri,"");
  }else if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
   if(script!=null){
    object link=null;
    try{
     link=((dynamic)script).CreateShortcut(path);
     string dest=((dynamic)link).TargetPath,args=((dynamic)link).Arguments;
     if(!String.IsNullOrEmpty(dest))entry.target=StartTarget(dest,args);
    }catch(COMException){}finally{ReleaseStartObject(link);}
   }
  }else entry.target=StartTarget(path,"");
  return entry;
 }
 sealed class StartIndex {
  internal readonly Dictionary<string,Entry> files=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
  internal readonly List<Entry> apps=new List<Entry>();
  readonly Dictionary<string,Entry> ids=new Dictionary<string,Entry>();
  readonly Dictionary<string,Entry> targets=new Dictionary<string,Entry>();
  internal readonly HashSet<string> checkedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  internal bool packagesLoaded;
  static void Unique(Dictionary<string,Entry> table,string key,Entry entry){
   if(String.IsNullOrEmpty(key))return;
   table[key]=table.ContainsKey(key)?null:entry;
  }
  internal void Add(Entry entry,bool listed){
   if(entry==null||files.ContainsKey(entry.path))return;
   files.Add(entry.path,entry);
   Unique(ids,entry.fileId,entry);
   if(StartShortcut(entry.path))Unique(targets,entry.target,entry);
   if(listed)apps.Add(entry);
  }
  internal Entry Match(Entry pin){
   Entry value;
   if(!String.IsNullOrEmpty(pin.fileId)&&ids.TryGetValue(pin.fileId,out value)&&value!=null)return value;
   if(files.TryGetValue(pin.path,out value))return value;
   if(!String.IsNullOrEmpty(pin.target)&&targets.TryGetValue(pin.target,out value))return value;
   return null;
  }
  internal Entry ShortcutFor(string executable){
   Entry item;
   return targets.TryGetValue(StartTarget(executable,""),out item)?item:null;
  }
 }
 static IEnumerable<KeyValuePair<string,bool>> StartRoots(){
  foreach(var kind in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms,
     Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
   string dir=Environment.GetFolderPath(kind);
   if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir))
    yield return new KeyValuePair<string,bool>(dir,kind==Environment.SpecialFolder.Programs||kind==Environment.SpecialFolder.CommonPrograms);
  }
 }
 static void ScanStartFolder(StartIndex index,string root,bool recursive,bool listed,object script,StartIndex previous){
  var queue=new Queue<string>();queue.Enqueue(root);
  for(int n=0;n<1000&&queue.Count>0;n++){
   var dir=queue.Dequeue();
   try{
    foreach(string file in Directory.EnumerateFiles(dir)){
     if(!StartShortcut(file)&&!( !listed&&file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))continue;
     if(index.files.ContainsKey(file))continue;
     try{
      Entry old;
      if(previous!=null&&previous.files.TryGetValue(file,out old)&&old.path==file&&old.stamp==File.GetLastWriteTimeUtc(file).Ticks)
       index.Add(old,listed);
      else index.Add(ReadStartFile(file,script),listed);
     }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
    }
    if(recursive)foreach(var sub in Directory.EnumerateDirectories(dir))
     if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)queue.Enqueue(sub);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 static void LoadStartPackages(StartIndex index){
  object shell=null,apps=null,items=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   apps=((dynamic)shell).NameSpace(@"shell:AppsFolder");
   items=((dynamic)apps).Items();
   foreach(object item in (dynamic)items)try{
    string id=((dynamic)item).Path;
    if(String.IsNullOrEmpty(id)||!id.Contains("!"))continue;
    string path=@"shell:AppsFolder\"+id,name=((dynamic)item).Name;
    if(Profile.SafePin(path)&&!String.IsNullOrWhiteSpace(name))index.Add(new Entry{path=path,title=name},true);
   }catch(COMException){}finally{ReleaseStartObject(item);}
   index.packagesLoaded=true;
  }finally{ReleaseStartObject(items);ReleaseStartObject(apps);ReleaseStartObject(shell);}
 }
 StartIndex launchIndex;
 bool indexDirty=true,indexAgain;
 readonly List<FileSystemWatcher> startObservers=new List<FileSystemWatcher>();
 void StopStartObservers(){
  foreach(var w in startObservers)w.Dispose();
  startObservers.Clear();
 }
 void WatchStartFolder(string path,bool recursive,bool layout){
  if(startObservers.Any(w=>String.Equals(w.Path,path,StringComparison.OrdinalIgnoreCase)))return;
  try{
   var watcher=new FileSystemWatcher(path,layout?"start*.bin":"*"){
    IncludeSubdirectories=recursive,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite
   };
   FileSystemEventHandler signal=(s,e)=>{
    if(!layout&&e.ChangeType==WatcherChangeTypes.Changed&&!StartPath(e.FullPath))return;
    if(!layout&&!(e is RenamedEventArgs)&&!StartPath(e.FullPath)&&Path.HasExtension(e.FullPath))return;
    Post(()=>StartChanged(layout));
   };
   watcher.Created+=signal;watcher.Deleted+=signal;watcher.Changed+=signal;
   watcher.Renamed+=(s,e)=>signal(s,e);
   watcher.Error+=(s,e)=>Post(()=>StartChanged(layout));
   startObservers.Add(watcher);watcher.EnableRaisingEvents=true;
  }catch(Exception e){Log(e);}
 }
 void StartChanged(bool layout){
  if(layout)startSynced=-60000;else indexDirty=true;
  if(launcher==null)return;
  Defer(layout?"Закрепления Windows":"Ярлыки Пуска",layout?1100:350,()=>{
   if(launcher==null)return;
   if(layout)SyncWindowsStart(true);else IndexLaunch();
  },true);
 }
 void IndexLaunch(bool force=false){
  if(checking||ending)return;
  if(indexing){indexAgain|=force||indexDirty;return;}
  if(!force&&!indexDirty&&life.ElapsedMilliseconds-indexed<60000)return;
  indexing=true;indexDirty=false;
  var previous=force?null:launchIndex;
  var tracked=Profile.List(p.data,"launcherPins").OfType<Map>().Select(x=>Profile.Get(x,"path"))
   .Concat(items.Where(x=>x.pin!=null).Select(x=>x.launch)).Where(StartPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var worker=new Thread(new ThreadStart(delegate{
   var index=new StartIndex();
   var watch=new List<KeyValuePair<string,bool>>();
   object script=null;
   try{
    try{script=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));}catch(Exception e){Log(e);}
    foreach(var root in StartRoots()){
     watch.Add(root);
     ScanStartFolder(index,root.Key,root.Value,true,script,previous);
     if(ending)return;
    }
    var extra=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var path in tracked){
     if(path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)||index.files.ContainsKey(path))continue;
     try{
      var dir=Path.GetDirectoryName(path);
      if(!Directory.Exists(dir))continue;
      if(extra.Add(dir)){
       if(watch.Count<48)watch.Add(new KeyValuePair<string,bool>(dir,false));
       if(!File.Exists(path))ScanStartFolder(index,dir,false,false,script,previous);
      }
      index.Add(ReadStartFile(path,script),false);
      index.checkedPaths.Add(path);
     }catch(Exception e){Log(e);}
    }
    try{LoadStartPackages(index);}catch(Exception e){Log(e);}
   }catch(Exception e){Log(e);}
   finally{ReleaseStartObject(script);}
   Post(()=>{
    indexing=false;indexed=life.ElapsedMilliseconds;
    if(ending)return;
    if(!index.packagesLoaded&&launchIndex!=null)
     foreach(var app in launchIndex.apps.Where(x=>x.path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)))index.Add(app,true);
    launchIndex=index;catalog=index.apps;
    StopStartObservers();
    foreach(var root in watch)WatchStartFolder(root.Key,root.Value,false);
    // Notification only. Windows owns the binary Start layout; use the supported export for its contents.
    string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
     @"Packages\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\LocalState");
    if(Directory.Exists(local))WatchStartFolder(local,false,true);
    if(catalogReady!=null)catalogReady();else SyncClosedStart();
    foreach(var x in catalog.OrderBy(x=>x.title,StringComparer.CurrentCultureIgnoreCase).Take(30))RequestLaunchIcon(x.path);
    if(indexAgain||indexDirty){indexAgain=false;IndexLaunch(true);}
   });
  }));
  worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
 }
}
