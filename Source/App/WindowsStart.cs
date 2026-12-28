using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 sealed class WindowsLayout {
  internal bool complete=true;
  internal readonly List<Entry> pins=new List<Entry>();
 }
 // Keep unknown or unresolved Windows pins out of the removal pass. The
 // absence of an entry in a partial export is not proof of an unpin.
 static WindowsLayout ReadWindowsLayout(string json,Func<string,Entry> resolve){
  var layout=new JavaScriptSerializer().DeserializeObject(json) as Map;
  if(layout==null||!layout.ContainsKey("pinnedList")||!(layout["pinnedList"] is object[]))
   throw new InvalidDataException("Нет списка закреплений Windows");
  var result=new WindowsLayout();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var row in Profile.List(layout,"pinnedList")){
   var pin=row as Map;
   string path=Environment.ExpandEnvironmentVariables(Profile.Get(pin,"desktopAppLink"));
   string id=Profile.Get(pin,"packagedAppId");
   if(id=="")id=Profile.Get(pin,"desktopAppId");
   Entry app=null;
   try{
    if(path!=""&&StartPath(path)&&File.Exists(path)){
     app=ReadStartFile(path);
    }else if(id!="")app=resolve(id);
   }catch(Exception){result.complete=false;}
   if(app==null||!StartPath(app.path)||String.IsNullOrWhiteSpace(app.title)){result.complete=false;continue;}
   app.windowsPin=id!=""?"id:"+id:app.path;
   if(seen.Add(app.windowsPin))result.pins.Add(app);
  }
  return result;
 }
 static WindowsLayout ExportWindowsStart(){
  string file=Path.Combine(Path.GetTempPath(),"velorabar-start-"+Guid.NewGuid().ToString("N")+".json");
  object shell=null,apps=null;
  try{
   string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
   var info=new ProcessStartInfo(ps,"-NoProfile -NonInteractive -Command \"Export-StartLayout -Path $env:VELORA_LAYOUT -ErrorAction Stop\""){
    UseShellExecute=false,CreateNoWindow=true};
   info.EnvironmentVariables["VELORA_LAYOUT"]=file;
   using(var process=Process.Start(info)){
    if(!process.WaitForExit(20000)){process.Kill();throw new TimeoutException("Export-StartLayout");}
    if(process.ExitCode!=0)throw new IOException("Export-StartLayout "+process.ExitCode);
   }
   if(new FileInfo(file).Length>2097152)throw new InvalidDataException("Слишком большой файл закреплений");
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   apps=((dynamic)shell).NameSpace("shell:AppsFolder");
   return ReadWindowsLayout(File.ReadAllText(file),id=>{
    object app=null;
    try{
     app=((dynamic)apps).ParseName(id);
     if(app==null)return null;
     string path=@"shell:AppsFolder\"+id;
     if(!Profile.SafePin(path))path=((dynamic)app).ExtendedProperty("System.Link.TargetParsingPath") as string;
     return new Entry{path=path,title=((dynamic)app).Name};
    }finally{ReleaseStartObject(app);}
   });
  }finally{
   try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
   ReleaseStartObject(apps);ReleaseStartObject(shell);
  }
 }
 bool startSyncing,repeatStart;
 long startSynced=-60000;
 WindowsLayout pendingLayout;
 string syncMessage="";
 void SyncWindowsStart(bool force=false){
  if(checking||demo||ending||!p.On("StartSync"))return;
  if(startSyncing){repeatStart|=force;return;}
  if(!force&&life.ElapsedMilliseconds-startSynced<20000)return;
  startSyncing=true;
  var worker=new Thread(new ThreadStart(delegate{
   WindowsLayout result=null;
   try{result=ExportWindowsStart();}catch(Exception e){Log(e);}
   Post(()=>{
    startSyncing=false;startSynced=life.ElapsedMilliseconds;
    if(p.On("StartSync")){
     pendingLayout=result;
     syncMessage=result==null?"Windows не отдала список закреплений. Текущие значки сохранены.":
      !result.complete?"Часть закреплений Windows недоступна. Остальные значки сохранены.":"Закрепления обновлены";
     if(catalogReady!=null)catalogReady();
     else if(!indexing)SyncClosedStart();
    }
    if(repeatStart){repeatStart=false;SyncWindowsStart(true);}
   });
  }));
  worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);worker.Start();
 }
 static Entry SavedStartPin(Map data){
  string path=Profile.Get(data,"path");
  bool document=Profile.Flag(data,"document",false);
  if(document ? !StartDocument(path) : !StartPath(path))return null;
  string title=document?Path.GetFileName(path):Profile.Get(data,"name");
  if(String.IsNullOrWhiteSpace(title))return null;
  return new Entry{
   path=path,title=title,folder=Profile.Get(data,"folder"),fileId=Profile.Get(data,"fileId"),
   target=StartShortcut(path)?Profile.Get(data,"target"):"",
   windowsPin=document?"":Profile.Get(data,"windowsPin")
  };
 }
 static List<Entry> SavedStart(Profile profile){
  return Profile.List(profile.data,"launcherPins").OfType<Map>().Select(SavedStartPin).Where(pin=>pin!=null).ToList();
 }
 static Map StoreEntry(Entry pin){
  var record=new Map{{"name",pin.title},{"path",pin.path},{"folder",pin.folder}};
  if(!String.IsNullOrEmpty(pin.fileId))record["fileId"]=pin.fileId;
  if(StartDocument(pin.path)){record["document"]=true;return record;}
  if(!String.IsNullOrEmpty(pin.target))record["target"]=pin.target;
  if(!String.IsNullOrEmpty(pin.windowsPin))record["windowsPin"]=pin.windowsPin;
  return record;
 }
 void StoreStart(List<Entry> pins,List<string> order,List<string> folders){
  CollapseStartPins(pins,order,launchIndex!=null);
  SyncOrder(order,pins,folders);
  p.data["launcherOrder"]=order.ToArray();
  p.data["launcherPins"]=pins.Select(StoreEntry).ToArray();
  p.data["launcherFolders"]=folders.ToArray();
  foreach(string key in new[]{"launcherPins","launcherOrder","launcherFolders","windowsStartSeen","startTracking"})
   if(draft!=null&&p.data.ContainsKey(key))draft.data[key]=p.data[key];
  Save();
 }
 static void RenameStart(Entry pin,Entry app,List<string> order){
  string old=LaunchKey(pin);
  pin.title=app.title;pin.path=app.path;pin.target=app.target;pin.fileId=app.fileId;
  pin.missing=false;
  int i=order==null?-1:order.IndexOf(old);
  if(i>=0)order[i]=LaunchKey(pin);
 }
 static bool RefreshStartEntry(Entry pin,StartIndex index,List<string> order){
  if(index==null)return false;
  var app=index.Match(pin);
  if(app==null){
   bool missing=index.checkedPaths.Contains(pin.path)||
    (index.packagesLoaded&&pin.path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)&&pin.path.Contains("!"));
   if(pin.missing==missing)return false;
   pin.missing=missing;return true;
  }
  if(app.path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
   var link=index.ShortcutFor(app.target);
   if(link!=null)app=new Entry{path=app.path,title=link.title,target=app.target,fileId=app.fileId};
  }
  if(!pin.missing&&pin.path==app.path&&pin.title==app.title&&pin.fileId==app.fileId&&pin.target==app.target)return false;
  RenameStart(pin,app,order);return true;
 }
 // Only Windows-owned tiles follow a Windows unpin or reorder. A local move
 // or folder assignment takes ownership without changing Windows itself.
 static bool MergeWindowsPins(Profile profile,List<Entry> pins,List<string> order,WindowsLayout layout,StartIndex index){
  var previous=new HashSet<string>(Profile.List(profile.data,"windowsStartSeen").OfType<string>(),StringComparer.OrdinalIgnoreCase);
  var now=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  bool legacy=!profile.data.ContainsKey("startTracking");
  bool changed=legacy;
  var managed=new List<Entry>();
  foreach(var raw in layout.pins){
   var app=raw.CopyPin();
   RefreshStartEntry(app,index,null);
   string key=raw.windowsPin;
   now.Add(key);
   // Remember every Windows representation, even when only one tile is
   // rendered. Changing an export from a link to an AppID is not a new pin.
   string identity=String.IsNullOrEmpty(app.target)?null:"target:"+app.target;
   if(identity!=null)now.Add(identity);
   var local=pins.FirstOrDefault(x=>String.Equals(x.windowsPin,key,StringComparison.OrdinalIgnoreCase))
    ??pins.FirstOrDefault(x=>SameApp(x,app));
   if(local==null){
    if(previous.Contains(key)||identity!=null&&previous.Contains(identity)||legacy&&previous.Contains(raw.path))continue;
    local=app.CopyPin();local.windowsPin=key;pins.Add(local);changed=true;
   }else{
    if(legacy&&previous.Contains(raw.path)&&local.folder==""&&String.Equals(local.path,raw.path,StringComparison.OrdinalIgnoreCase))
     local.windowsPin=key;
    if(String.IsNullOrEmpty(local.windowsPin)||managed.Contains(local))continue;
    if(local.windowsPin!=key){
     if(layout.pins.Any(x=>x.windowsPin==local.windowsPin))continue;
     local.windowsPin=key;changed=true;
    }
    if(local.path!=app.path||local.title!=app.title||local.fileId!=app.fileId||local.target!=app.target){
     RenameStart(local,app,order);changed=true;
    }
   }
   managed.Add(local);
  }
  if(layout.complete){
   changed|=pins.RemoveAll(x=>!String.IsNullOrEmpty(x.windowsPin)&&x.folder==""&&!now.Contains(x.windowsPin))>0;
  }
  else now.UnionWith(previous);
  // Replace only managed slots. Local apps and folders retain their positions.
  var keys=managed.Select(LaunchKey).ToList();
  var slots=new HashSet<string>(keys);
  int pos=0;
  for(int i=0;i<order.Count&&pos<keys.Count;i++)if(slots.Contains(order[i])){
   if(order[i]!=keys[pos])changed=true;
   order[i]=keys[pos++];
  }
  while(pos<keys.Count)order.Add(keys[pos++]);
  changed|=!previous.SetEquals(now);
  profile.data["windowsStartSeen"]=now.ToArray();
  profile.data["startTracking"]=true;
  return changed;
 }
 bool ReconcileStart(List<Entry> pins,List<string> order,List<string> folders){
  bool changed=false,save=false;
  foreach(var pin in pins){
   var old=pin.path;
   if(!RefreshStartEntry(pin,launchIndex,order))continue;
   changed=true;
   if(!pin.missing&&p.data.ContainsKey("launcherPins"))save=true;
   if(old==pin.path)continue;
   int was=recentApps.FindIndex(x=>String.Equals(old,x,StringComparison.OrdinalIgnoreCase));
   if(was>=0){recentApps[was]=pin.path;SaveRecent();}
   paths.Remove(old);paths.Remove(pin.path);
  }
  // This also migrates old profiles when Windows sync is disabled or fails.
  if(CollapseStartPins(pins,order,launchIndex!=null)){
   changed=true;
   save=p.data.ContainsKey("launcherPins");
  }
  if(pendingLayout!=null&&!indexing){
   var layout=pendingLayout;pendingLayout=null;
   if(p.On("StartSync")){
    if(!p.data.ContainsKey("launcherPins")){
     if(!layout.complete&&layout.pins.Count==0)return changed;
     pins.Clear();order.Clear();
    }
    if(MergeWindowsPins(p,pins,order,layout,launchIndex))changed=save=true;
   }
  }
  if(save)StoreStart(pins,order,folders);
  return changed;
 }
 void SyncClosedStart(){
  if(ending||demo||checking||(!p.data.ContainsKey("launcherPins")&&pendingLayout==null))return;
  var pins=SavedStart(p);
  var order=Profile.List(p.data,"launcherOrder").OfType<string>().ToList();
  var folders=Profile.List(p.data,"launcherFolders").OfType<string>().Concat(pins.Select(x=>x.folder))
   .Where(s=>!String.IsNullOrWhiteSpace(s)).Distinct().ToList();
  SyncOrder(order,pins,folders);
  ReconcileStart(pins,order,folders);
 }
}
