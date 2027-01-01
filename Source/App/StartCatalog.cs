using System;
using System.IO;
using System.Linq;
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
 static bool StartPath(string path){return Profile.SafePin(path)||GameLink(path)||WindowsTool.Find(path)!=null;}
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
 static bool StartShortcut(string path){
  return path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||GameLink(path);
 }
 static void ReleaseStartObject(object value){
  if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);
 }
 static Entry ReadStartFile(string path){
  if(!StartPath(path)||!File.Exists(path))return null;
  var info=new FileInfo(path);
  if((info.Attributes&FileAttributes.ReparsePoint)!=0&&(info.Attributes&FileAttributes.Offline)!=0)return null;
  string title=Path.GetFileNameWithoutExtension(info.Name);
  if(String.IsNullOrWhiteSpace(title))return null;
  var entry=new Entry{path=path,title=title,fileId=StartFileKey(path),stamp=info.LastWriteTimeUtc.Ticks};
  if(GameLink(path)){
   string uri=GameAddress(path);
   if(uri==null)return null;
   entry.target=StartTarget(uri,"");
  }else if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
   try{
    string args;
    string dest=ReadLinkTarget(path,out args,true);
    if(!String.IsNullOrEmpty(dest))entry.target=StartTarget(dest,args);
   }catch(COMException){}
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
   // A rename must never turn a document into a program or the reverse.
   if(!String.IsNullOrEmpty(pin.fileId)&&ids.TryGetValue(pin.fileId,out value)&&value!=null&&
      StartDocument(pin.path)==StartDocument(value.path))return value;
   if(files.TryGetValue(pin.path,out value))return value;
   if(!String.IsNullOrEmpty(pin.target)&&targets.TryGetValue(pin.target,out value))return value;
   return null;
  }
  internal Entry ShortcutFor(string target){
   Entry item;
   return !String.IsNullOrEmpty(target)&&targets.TryGetValue(target,out item)?item:null;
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
 static void ScanStartFolder(StartIndex index,string root,bool recursive,bool listed,StartIndex previous){
  var queue=new Queue<string>();queue.Enqueue(root);
  for(int n=0;n<1000&&queue.Count>0;n++){
   var dir=queue.Dequeue();
   try{
    foreach(string file in Directory.EnumerateFiles(dir)){
     if(!StartShortcut(file)&&(listed||!file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))continue;
     if(index.files.ContainsKey(file))continue;
     try{
      Entry old;
      if(previous!=null&&previous.files.TryGetValue(file,out old)&&old.path==file&&old.stamp==File.GetLastWriteTimeUtc(file).Ticks)
       index.Add(old,listed);
      else index.Add(ReadStartFile(file),listed);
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
    if(String.IsNullOrEmpty(id))continue;
    string path=@"shell:AppsFolder\"+id;
    if(!Profile.SafePin(path))continue;
    string name=((dynamic)item).Name;
    if(!String.IsNullOrWhiteSpace(name))index.Add(new Entry{path=path,title=name,target=StartTarget(path,"")},id.Contains("!"));
   }catch(COMException){}finally{ReleaseStartObject(item);}
   index.packagesLoaded=true;
  }finally{ReleaseStartObject(items);ReleaseStartObject(apps);ReleaseStartObject(shell);}
 }
 static bool IconChanged(StartIndex before,StartIndex after,string path){
  Entry old,current;
  return after!=null&&after.files.TryGetValue(path,out current)&&
   (before==null||!before.files.TryGetValue(path,out old)||old.stamp!=current.stamp);
 }
 // Taskbar pins have their own grouping and folder order. Follow a rename
 // only when the exact shortcut is found, never by title or EXE alone.
 bool SyncTaskLinks(Profile live,StartIndex before,StartIndex index){
  bool save=false,redraw=false;
  foreach(var pin in Profile.List(live.data,"pins").OfType<Map>()){
   string old=Profile.Get(pin,"path");
   if(!Profile.SafePin(old)||!old.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))continue;
   Entry entry;
   if(!index.files.TryGetValue(old,out entry))
    entry=index.Match(new Entry{path=old,fileId=Profile.Get(pin,"fileId")});
   if(entry==null||!entry.path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)||!Profile.SafePin(entry.path))continue;
   if(!String.IsNullOrEmpty(entry.fileId)&&Profile.Get(pin,"fileId")!=entry.fileId){
    pin["fileId"]=entry.fileId;save=true;
   }
   if(old==entry.path&&(before==null||!IconChanged(before,index,old)))continue;
   var prior=items.FirstOrDefault(x=>x.pin==pin);
   if(prior!=null)icons.Remove(prior.id);
   paths.Remove(old);paths.Remove(entry.path);
   redraw=true;
   if(old==entry.path)continue;
   pin["path"]=entry.path;
   if(Profile.Get(pin,"name")==Path.GetFileNameWithoutExtension(old))pin["name"]=entry.title;
   var order=Profile.List(live.data,"layoutOrder");
   for(int i=0;i<order.Length;i++)
    if(String.Equals(order[i] as string,old,StringComparison.OrdinalIgnoreCase))order[i]=Profile.Id(entry.path);
   save=true;
  }
  if(save&&!checking)Save();
  return redraw;
 }
 Entry IndexedTaskPin(Item item){
  var pin=new Entry{path=item.launch,title=item.name};
  RefreshStartEntry(pin,launchIndex,null);
  return pin;
 }
 StartIndex launchIndex;
 bool indexDirty=true,indexAgain;
 readonly List<FileSystemWatcher> startObservers=new List<FileSystemWatcher>();
 void StopStartObservers(){
  foreach(var w in startObservers)w.Dispose();
  startObservers.Clear();
 }
 void WatchStartFolder(string path,bool recursive,bool layout,StartIndex index=null){
  if(startObservers.Any(w=>String.Equals(w.Path,path,StringComparison.OrdinalIgnoreCase)))return;
  try{
   var watcher=new FileSystemWatcher(path,layout?"start*.bin":"*"){
    IncludeSubdirectories=recursive,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite
   };
   Func<string,bool> tracked=file=>StartPath(file)||index!=null&&(index.checkedPaths.Contains(file)||index.files.ContainsKey(file));
   FileSystemEventHandler signal=(s,e)=>{
    if(!layout&&!tracked(e.FullPath)){
     var renamed=e as RenamedEventArgs;
     if(renamed==null||!tracked(renamed.OldFullPath)){
      if(!recursive||e.ChangeType==WatcherChangeTypes.Changed)return;
     }
    }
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
  Defer(layout?"Закрепления Windows":"Ярлыки Пуска",layout?1100:500,()=>{
   if(layout){
    if(launcher!=null||(!game&&!windowsPanel&&p.On("AuraStart")))SyncWindowsStart(true);
   }else if(launcher!=null||(!game&&!windowsPanel&&p.On("AuraStart")))IndexLaunch();
  },true);
 }
 void RefreshTaskLinks(){
  if(drag==null)Tasks(true);
  else Defer("Ярлыки панели",300,RefreshTaskLinks,true);
 }
 void IndexLaunch(bool force=false){
  if(checking||ending)return;
  if(indexing){indexAgain|=force||indexDirty;return;}
  if(!force&&!indexDirty&&life.ElapsedMilliseconds-indexed<60000)return;
  indexing=true;indexDirty=false;
  var previous=force?null:launchIndex;
  var saved=SavedStart(p);
  var documents=saved.Where(x=>StartDocument(x.path)).ToArray();
  var tracked=saved.Select(x=>x.path)
   .Concat(items.Where(x=>x.pin!=null).Select(x=>x.launch)).Where(StartPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  var worker=new Thread(new ThreadStart(delegate{
   var index=new StartIndex();
   var watch=new List<KeyValuePair<string,bool>>();
   try{
    WindowsTool.Index(index);
    foreach(var root in StartRoots()){
     watch.Add(root);
     ScanStartFolder(index,root.Key,root.Value,true,previous);
     if(ending)return;
    }
    var extra=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var scanned=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var path in tracked){
     if(path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)||index.files.ContainsKey(path)||WindowsTool.Find(path)!=null)continue;
     try{
      var dir=Path.GetDirectoryName(path);
      index.checkedPaths.Add(path);
      if(!Directory.Exists(dir))continue;
      if(extra.Add(dir)&&watch.Count<48)watch.Add(new KeyValuePair<string,bool>(dir,false));
      if(!File.Exists(path)&&scanned.Add(dir))ScanStartFolder(index,dir,false,false,previous);
      index.Add(ReadStartFile(path),false);
     }catch(Exception e){Log(e);}
    }
    foreach(var pin in documents)try{IndexStartDocument(index,pin,watch);}catch(Exception e){Log(e);}
    try{LoadStartPackages(index);}catch(Exception e){Log(e);}
   }catch(Exception e){Log(e);}
   Post(()=>{
    indexing=false;indexed=life.ElapsedMilliseconds;
    if(ending)return;
    if(!index.packagesLoaded&&launchIndex!=null)
     foreach(var app in launchIndex.apps.Where(x=>x.path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)))index.Add(app,true);
    if(indexAgain||indexDirty){indexAgain=false;IndexLaunch(true);return;}
    foreach(var path in tracked)if(index.checkedPaths.Contains(path)||IconChanged(launchIndex,index,path))paths.Remove(path);
    bool changedPins=SyncTaskLinks(p,launchIndex,index);
    launchIndex=index;catalog=index.apps;
    if(changedPins)RefreshTaskLinks();
    StopStartObservers();
    foreach(var root in watch)WatchStartFolder(root.Key,root.Value,false,index);
    // Notification only. Windows owns the binary Start layout; use the supported export for its contents.
    string local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
     @"Packages\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\LocalState");
    if(Directory.Exists(local))WatchStartFolder(local,false,true);
    if(catalogReady!=null)catalogReady();else SyncClosedStart();
    // Spend the existing warm-up budget on the home page first, including
    // the four small icons visible on each folder cover.
    var pins=Profile.List(p.data,"launcherPins").OfType<Map>()
     .GroupBy(pin=>Profile.Get(pin,"folder")).SelectMany(group=>group.Take(group.Key==""?24:4))
     .Select(pin=>Profile.Get(pin,"path")).Where(StartPath).Take(24);
    var alphabetical=catalog.OrderBy(x=>x.title,StringComparer.CurrentCultureIgnoreCase).Select(x=>x.path);
    foreach(var path in pins.Concat(recentApps).Concat(alphabetical).Distinct(StringComparer.OrdinalIgnoreCase).Take(30))
     RequestLaunchIcon(path);
   });
  }));
  worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
 }
}
