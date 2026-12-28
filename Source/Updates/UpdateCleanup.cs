using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Receipts live outside the packages. Only remove the exact, unchanged
// files written by this updater. Never follow a link or delete recursively.
internal sealed partial class Aura {
 const string Receipt=".velora-receipt";
 static bool Plain(string path){
  return (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0;
 }
 static string Fingerprint(string file){
  var info=new FileInfo(file);
  if(!Plain(file)||info.Length>16*1024*1024)return "";
  using(var sha=SHA256.Create())using(var stream=File.OpenRead(file))
   return BitConverter.ToString(sha.ComputeHash(stream));
 }
 static string PackagePrint(string folder){
  if(!Plain(folder))return "";
  var list=RuntimeFiles();
  var subdirs=new[]{"System","Data","Tools"}.Select(x=>Path.Combine(folder,x)).ToArray();
  if(subdirs.Any(x=>!Directory.Exists(x)||!Plain(x)))return "";
  if(Directory.GetFileSystemEntries(folder).Length+subdirs.Sum(d=>Directory.GetFileSystemEntries(d).Length)!=list.Length+subdirs.Length)return "";
  var files=list.Select(x=>Path.Combine(folder,x)).ToArray();
  if(files.Any(f=>!File.Exists(f)))return "";
  var hash=files.Select(Fingerprint).ToArray();
  return hash.Any(x=>x=="")?"":string.Join("\n",hash);
 }
 static void RecordPackage(string path,bool setup){
  try{
   string hash=setup?Fingerprint(path):PackagePrint(path);
   if(hash.Length==0)return;
   using(var stream=new FileStream(path+Receipt,FileMode.CreateNew,FileAccess.Write))
   using(var writer=new StreamWriter(stream))writer.Write(hash);
  }catch(Exception e){Log(e);}
 }
 static bool MatchesReceipt(string path,bool setup){
  var record=path+Receipt;
  if(!File.Exists(record)||!Plain(record)||new FileInfo(record).Length>4096)return false;
  string hash=setup?Fingerprint(path):PackagePrint(path);
  return hash!=""&&File.ReadAllText(record)==hash;
 }
 static void PrunePackages(string root,string current,string prior,Version version){
  // Portable and installed copies share preferences. A manually extracted
  // copy must not prune a sibling installation's managed files either.
  if(!string.Equals(Path.GetDirectoryName(current),root,StringComparison.OrdinalIgnoreCase)||
     !Directory.Exists(root)||!Plain(root))return;
  var packages=Directory.GetDirectories(root).Select(path=>new DirectoryInfo(path))
   .Where(d=>Regex.IsMatch(d.Name,@"\Av[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}-[a-f0-9]{32}\z")&&Plain(d.FullName))
   .Where(d=>new Version(d.Name.Substring(1,d.Name.IndexOf('-')-1))<version&&
    !string.Equals(d.FullName,current,StringComparison.OrdinalIgnoreCase))
   .OrderByDescending(d=>d.CreationTimeUtc).ToArray();
  if(packages.Length==0)return;
  var keep=packages.FirstOrDefault(d=>string.Equals(d.FullName,prior,StringComparison.OrdinalIgnoreCase))??packages[0];
  foreach(var entry in packages){
   string dir=entry.FullName;
   try{
    if(entry==keep||!MatchesReceipt(dir,false))continue;
    foreach(var file in RuntimeFiles())File.Delete(Path.Combine(dir,file));
    foreach(var sub in new[]{"System","Data","Tools"})Directory.Delete(Path.Combine(dir,sub));
    Directory.Delete(dir);File.Delete(dir+Receipt);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 static void PruneInstallers(string root){
  if(!Directory.Exists(root)||!Plain(root))return;
  foreach(string file in Directory.GetFiles(root,"VeloraBar-Setup-*.exe")){
   try{
    if(!Regex.IsMatch(Path.GetFileName(file),@"\AVeloraBar-Setup-[a-f0-9]{32}\.exe\z")||
       File.GetLastWriteTimeUtc(file)>DateTime.UtcNow.AddDays(-1)||!MatchesReceipt(file,true))continue;
    File.Delete(file);File.Delete(file+Receipt);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 void ScheduleCleanup(){
  if(ending||demo||checking||!p.On("CleanVersions",false))return;
  Defer("Очистка обновлений",30000,()=>{
   if(ending||updating||!p.On("CleanVersions",false))return;
   Task.Run(()=>{
    try{
     if(Installed)PruneInstallers(Path.Combine(Profile.Home,"Updates"));
     else PrunePackages(PortableRoot,Path.GetDirectoryName(Exe),previousExe==null?null:Path.GetDirectoryName(previousExe),new Version(UpdatePackage.CurrentVersion));
    }catch(Exception e){Log(e);}
   });
  },true);
 }
}
