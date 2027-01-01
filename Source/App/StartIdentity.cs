using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal sealed partial class Aura {
 // Launch identity is independent from both the localized label and the path
 // used to store the tile position. Never group by a process name alone.
 static readonly string ExplorerExecutable=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
 static readonly string ExplorerTarget=StartTarget("explorer.exe","");
 static readonly string[] ExplorerNames={"Проводник","Проводник Windows","File Explorer","Windows Explorer","explorer","explorer.exe"};
 static bool ExplorerProgram(string path){
  return String.Equals(path,ExplorerExecutable,StringComparison.OrdinalIgnoreCase)||
   String.Equals(path,"explorer.exe",StringComparison.OrdinalIgnoreCase)||String.Equals(path,"explorer",StringComparison.OrdinalIgnoreCase);
 }
 static string AppParsingPath(string path){
  if(String.IsNullOrEmpty(path))return "";
  const string apps=@"::{4234D49B-0245-4DF3-B780-3893943456E1}\";
  if(path.StartsWith("shell:::",StringComparison.OrdinalIgnoreCase))path=path.Substring(6);
  if(path.StartsWith(apps,StringComparison.OrdinalIgnoreCase))path=@"shell:AppsFolder\"+path.Substring(apps.Length);
  return path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase)&&Profile.SafePin(path)?path:"";
 }
 static string StartTarget(string path,string args){
  if(String.IsNullOrWhiteSpace(path))return "";
  string dest=path.Trim().Trim('"').Replace('/','\\');
  if(dest.StartsWith(@"\\?\",StringComparison.Ordinal))dest=dest.Substring(4);
  string shell=AppParsingPath(dest);
  if(shell!="")dest=shell;
  args=(args??"").Trim();
  var toolPath=WindowsTool.WrappedPath(dest,args);
  if(toolPath!=null){dest=toolPath;args="";}
  // Only an exact AppsFolder activation is a wrapper. Folder paths, /select
  // and command lines with extra switches must remain separate launches.
  if(ExplorerProgram(dest)&&args.Length!=0){
   string package=AppParsingPath(args.Length>=2&&args[0]=='"'&&args[args.Length-1]=='"'?args.Substring(1,args.Length-2):args);
   if(package!=""){
    dest=package;args="";
   }
  }
  // Taskbar grouping intentionally combines helpers and version directories.
  // Start launches are stricter: keep exact paths except for known app IDs.
  string id=dest.ToLowerInvariant();
  if(ExplorerProgram(dest)||Regex.IsMatch(dest,@"\Ashell:AppsFolder\\Microsoft\.Windows\.(?:File)?Explorer(?:_[\w.-]+)?(?:!App)?\z",RegexOptions.IgnoreCase))
   id=Profile.Id("explorer.exe");
  else{
   string app=Profile.Id(dest);
   if(app.StartsWith("aura:",StringComparison.Ordinal)&&app!=Profile.Id("explorer.exe"))id=app;
  }
  // Keep arguments case-sensitive without writing them to the profile.
  using(var hash=System.Security.Cryptography.SHA256.Create())
   return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(id+"\n"+args)));
 }
 static string DirectStartTarget(string path){
  if(String.IsNullOrEmpty(path)||StartShortcut(path)||StartDocument(path))return "";
  return StartTarget(path,"");
 }
 static string StartKey(Entry item){
  return String.IsNullOrEmpty(item.target)?LaunchKey(item):item.target;
 }
 static bool SameApp(Entry a,Entry b){
  return String.Equals(a.path,b.path,StringComparison.OrdinalIgnoreCase)||
   (!String.IsNullOrEmpty(a.target)&&a.target==b.target);
 }
 static string StartTitle(Entry item){
  if(item.handle==IntPtr.Zero&&item.target==ExplorerTarget&&ExplorerNames.Contains(item.title,StringComparer.OrdinalIgnoreCase))
   return "Проводник";
  return item.title;
 }
 static IEnumerable<Entry> StartApps(IEnumerable<Entry> entries,string query){
  // Match aliases before choosing one tile. For example, an English query
  // should still find a Russian Explorer pin or a renamed shortcut.
  var groups=entries.Where(x=>!x.missing&&!String.IsNullOrWhiteSpace(x.title)&&(StartPath(x.path)||!String.IsNullOrEmpty(query)&&StartDocument(x.path)))
   .GroupBy(StartKey,StringComparer.Ordinal);
  if(String.IsNullOrEmpty(query))return groups.Select(g=>g.First())
   .GroupBy(LaunchKey,StringComparer.Ordinal).Select(g=>g.First())
   .OrderBy(StartTitle,StringComparer.CurrentCultureIgnoreCase);
  var search=new StartSearch(query);
  return groups.Select(g=>new{Item=g.First(),Rank=search.Rank(g)})
   .Where(x=>x.Rank!=StartSearch.NoMatch)
   .OrderBy(x=>x.Rank).ThenBy(x=>StartTitle(x.Item),StringComparer.CurrentCultureIgnoreCase)
   .ThenBy(x=>x.Item.path,StringComparer.OrdinalIgnoreCase)
   .Select(x=>x.Item).GroupBy(LaunchKey,StringComparer.Ordinal).Select(g=>g.First());
 }
 static Entry PreferredStartPin(IEnumerable<Entry> group){
  return group.OrderByDescending(x=>!String.IsNullOrEmpty(x.folder))
   .ThenByDescending(x=>String.IsNullOrEmpty(x.windowsPin)).First();
 }
 // The list is already in tile order. Preserve a folder or an explicit local
 // position over an imported one, and repair a missing pin using a live alias.
 static bool CollapseStartPins(List<Entry> pins,List<string> order,bool trustShortcuts=true){
  bool changed=false;
  Func<Entry,string> byTarget=x=>!trustShortcuts&&StartShortcut(x.path)?LaunchKey(x):StartKey(x);
  foreach(var by in new Func<Entry,string>[]{LaunchKey,byTarget}){
   foreach(var group in pins.GroupBy(by,StringComparer.Ordinal).Where(g=>g.Count()>1)){
    var keep=PreferredStartPin(group);
    var live=group.FirstOrDefault(x=>!x.missing);
    foreach(var other in group)if(other!=keep){
     if(LaunchKey(other)!=LaunchKey(keep))order.Remove(LaunchKey(other));
     pins.Remove(other);changed=true;
    }
    if(keep.missing&&live!=null)RenameStart(keep,live,order);
   }
  }
  return changed;
 }
 // Before the first background scan, a saved shortcut may have been edited
 // while VeloraBar was closed. Collapse the view but keep both paths for the
 // indexer until it has checked the actual command lines.
 List<Entry> VisibleStartPins(List<Entry> pins){
  if(launchIndex!=null||pins.Count<2)return pins;
  var visible=new HashSet<Entry>(pins.GroupBy(StartKey).Select(PreferredStartPin));
  return pins.Where(visible.Contains).ToList();
 }
}
