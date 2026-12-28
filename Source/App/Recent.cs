using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

internal sealed partial class Aura {
 // Keep launch targets separate from profiles and their backups. No window captions.
 static readonly string RecentFile=Path.Combine(Profile.Home,"recent-apps.json");
 readonly List<string> recentApps=new List<string>();
 Dictionary<long,uint> recentWindows;
 bool recentLoaded;

 bool RecentEnabled(){
  if(!p.On("RecentApps")||!p.On("AuraStart")||p.WindowsPanel)return false;
  if(checking)return true;
  if(demo)return false;
  try{
   return !Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","Start_TrackProgs",1),0);
  }catch{return false;}
 }
 void SaveRecent(){
  if(demo||checking)return;
  try{
   if(recentApps.Count==0){File.Delete(RecentFile);return;}
   Directory.CreateDirectory(Profile.Home);
   File.WriteAllText(RecentFile,Profile.Json.Serialize(recentApps));
  }catch(Exception e){Log(e);}
 }
 void ClearRecent(){
  recentApps.Clear();recentLoaded=true;SaveRecent();
 }
 bool LoadRecent(){
  if(!RecentEnabled()){
   if(!recentLoaded||recentApps.Count!=0)ClearRecent();
   return false;
  }
  if(recentLoaded)return true;
  recentLoaded=true;
  if(!demo&&!checking)try{
   if(File.Exists(RecentFile)&&new FileInfo(RecentFile).Length<65536){
    var paths=Profile.Json.Deserialize<string[]>(File.ReadAllText(RecentFile));
    if(paths!=null)recentApps.AddRange(paths.Where(AvailableRecent).Distinct(StringComparer.OrdinalIgnoreCase).Take(6));
   }
  }catch(Exception e){Log(e);}
  return true;
 }
 static bool AvailableRecent(string path){
  return StartPath(path)&&(path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)||File.Exists(path));
 }
 // Rendering a recent tile must not open a shell COM object for every
 // unindexed shortcut. Use the existing link cache until indexing catches up.
 string RecentPinKey(string path){
  string target;
  if(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)&&!paths.TryGetValue(path,out target))return "";
  return PinKey(path);
 }
 // Older histories can contain both an AppsFolder ID and a direct EXE.
 // Recent tiles are independent from pins and retain their actual launch path.
 List<Entry> RecentTiles(List<Entry> pins){
  var tiles=new List<Entry>();
  var seen=new HashSet<string>(StringComparer.Ordinal);
  var duplicates=new List<string>();
  foreach(var path in recentApps.Where(AvailableRecent)){
   Entry indexed=null;
   if(launchIndex!=null)launchIndex.files.TryGetValue(path,out indexed);
   var app=indexed??RunningPin(pins,catalog,RecentPinKey(path),path,null,RecentPinKey);
   if(app==null)continue;
   var tile=String.Equals(app.path,path,StringComparison.OrdinalIgnoreCase)?app.CopyPin():new Entry{path=path,title=app.title};
   tile.recent=true;
   if(seen.Add(StartKey(tile)))tiles.Add(tile);
   else duplicates.Add(path);
  }
  if(duplicates.Count>0){
   foreach(var path in duplicates)recentApps.Remove(path);
   SaveRecent();
  }
  return tiles;
 }
 void RememberApp(string path){
  if(!AvailableRecent(path)||!LoadRecent())return;
  string id=PinKey(path);
  if(String.IsNullOrEmpty(id))return;
  // Group running windows by executable, but keep separate explicit
  // launches of two profiles, games or folders with different arguments.
  var old=recentApps.FirstOrDefault(x=>{
   if(String.Equals(path,x,StringComparison.OrdinalIgnoreCase))return true;
   Entry a,b;
   if(StartShortcut(path)&&StartShortcut(x)&&launchIndex!=null&&
      launchIndex.files.TryGetValue(path,out a)&&launchIndex.files.TryGetValue(x,out b)&&
      !String.IsNullOrEmpty(a.target)&&!String.IsNullOrEmpty(b.target))return SameApp(a,b);
   return PinKey(x)==id;
  });
  bool preserve=old!=null&&StartShortcut(old)&&!StartShortcut(path);
  if(old!=null&&old==recentApps[0]&&(preserve||String.Equals(path,old,StringComparison.OrdinalIgnoreCase)))return;
  if(old!=null)recentApps.Remove(old);
  // Preserve a shortcut when the resulting window reports only its executable.
  recentApps.Insert(0,preserve?old:path);
  if(recentApps.Count>6)recentApps.RemoveAt(6);
  SaveRecent();
 }
 void TrackRecent(Dictionary<long,uint> current,Dictionary<long,Item> opened){
  var previous=recentWindows;recentWindows=current;
  if(previous==null||demo&&!checking)return;
  foreach(var pair in opened.Reverse()){
   uint before;
   if(previous.TryGetValue(pair.Key,out before)&&before==current[pair.Key])continue;
   if(!LoadRecent())return;
   var item=pair.Value;
   RememberApp(RunningPath(item.pin==null?null:item.launch,item.package,item.path));
  }
 }
}
