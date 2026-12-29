using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

internal sealed partial class Aura {
 static byte[] SampleUpdate(string[] files){
  using(var stream=new MemoryStream()){
   using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
    foreach(var file in files)
     using(var writer=new StreamWriter(zip.CreateEntry("VeloraBar/"+file).Open()))writer.Write(file);
   }
   return stream.ToArray();
  }
 }
 static string SampleDigest(byte[] bytes){
  using(var sha=SHA256.Create())
   return "sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
 }
 static Version NextTestRelease(Version current){
  if(current.Build<9)return new Version(current.Major,current.Minor,current.Build+1);
  if(current.Minor<9)return new Version(current.Major,current.Minor+1,0);
  return new Version(current.Major+1,0,0);
 }
 void CheckUpdatePackages(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Обновления · "+name);};
  Action<Action,string> reject=(run,name)=>{
   try{run();}catch(InvalidDataException){return;}
   throw new InvalidDataException("Принято некорректное обновление · "+name);
  };
  var current=new Version(UpdatePackage.CurrentVersion);
  var next=NextTestRelease(current);
  check(NextTestRelease(new Version(1,3,9))==new Version(1,4,0)&&
    NextTestRelease(new Version(1,9,9))==new Version(2,0,0),"перенос разряда версии");
  const string setup="VeloraBar-Setup.exe",portable="VeloraBar-Portable.zip";
  var files=RuntimeFiles();
  var data=SampleUpdate(files.Concat(new[]{"extra.txt"}).ToArray());
  var incomplete=SampleUpdate(files.Take(files.Length-1).ToArray());
  var installer=new byte[]{1,2,3};
  var prefix="https://github.com/"+UpdatePackage.Repo+"/releases/download/v";
  Func<string,byte[],string> release=(version,bytes)=>{
   var url=prefix+version+"/";
   return new JavaScriptSerializer().Serialize(new{
    draft=false,prerelease=false,tag_name="v"+version,assets=new[]{
     new{name=setup,browser_download_url=url+setup,size=installer.Length,digest=SampleDigest(installer)},
     new{name=portable,browser_download_url=url+portable,size=bytes.Length,digest=SampleDigest(bytes)}
    }
   });
  };
  string json=release(next.ToString(),data);
  foreach(bool installed in new[]{false,true}){
   string beta=release(next+"-beta.1",data).Replace("\"prerelease\":false","\"prerelease\":true");
   string stable=release("1.1.17",data);
   string list="["+stable+","+beta+","+release("1.1.16",data)+"]";
   var test=UpdatePackage.SelectList(list,installed,false);
   var rollback=UpdatePackage.SelectList(list,installed,true);
   check(test!=null&&test.Preview&&test.Version==next&&test.Url.Contains("-beta.1/"),"тестовый канал");
   check(rollback!=null&&!rollback.Preview&&rollback.Version.ToString()=="1.1.17","предыдущий выпуск");
   reject(()=>UpdatePackage.Select(beta,installed),"стабильный канал");
   check(UpdatePackage.SelectList(list.Replace("\"draft\":false","\"draft\":true"),installed,false)==null,"черновики");
   check(UpdatePackage.SelectList(list.Replace("github.com","example.org"),installed,true)==null,"проверка адреса при возврате");
   var package=UpdatePackage.Select(json,installed);
   check(package!=null&&package.Version==next&&package.Url==prefix+next+"/"+(installed?setup:portable)&&
    package.Digest==SampleDigest(installed?installer:data),"выбор пакета "+(installed?setup:portable));
   check(UpdatePackage.Select(release(current.ToString(),data),installed)==null,"текущая версия");
   check(UpdatePackage.Select(release("0.0.0",data),installed)==null,"предыдущая версия");
   reject(()=>UpdatePackage.Select(release(next+"-beta",data),installed),"формат версии");
   reject(()=>UpdatePackage.Select(json.Replace("github.com","example.org"),installed),"адрес файла");
   reject(()=>UpdatePackage.Select(json.Replace("sha256:",""),installed),"формат контрольной суммы");
  }
  var root=Path.Combine(Path.GetTempPath(),"velora-update-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   var update=UpdatePackage.Select(json);
   var missing=UpdatePackage.Select(release(next.ToString(),incomplete));
   reject(()=>update.Extract(SampleUpdate(files),root,files),"контрольная сумма");
   check(!Directory.EnumerateFileSystemEntries(root).Any(),"остатки после ошибки контрольной суммы");
   reject(()=>missing.Extract(incomplete,root,files),"неполный архив");
   check(!Directory.EnumerateFileSystemEntries(root).Any(),"очистка неполной распаковки");
   var target=update.Extract(data,root,files);
   check(Path.GetDirectoryName(target)==root&&Directory.GetFiles(target,"*",SearchOption.AllDirectories).Length==files.Length&&
    files.All(file=>File.ReadAllText(Path.Combine(target,file))==file),"содержимое и состав распакованной версии");
   string prior=update.Extract(data,root,files),modified=update.Extract(data,root,files);
   string older=update.Extract(data,root,files),untracked=update.Extract(data,root,files);
   foreach(string item in new[]{prior,modified,older,target})RecordPackage(item,false);
   File.AppendAllText(Path.Combine(modified,"README.txt"),"custom");
   PrunePackages(root,Path.Combine(root,"other","copy"),prior,new Version(next.Major+1,0,0));
   check(Directory.Exists(older),"запуск из другой папки не очищает установку");
   PrunePackages(root,target,prior,new Version(next.Major+1,0,0));
   string used=Path.Combine(root,"VeloraBar-Setup-"+Guid.NewGuid().ToString("N")+".exe");
   string changed=Path.Combine(root,"VeloraBar-Setup-"+Guid.NewGuid().ToString("N")+".exe");
   foreach(string item in new[]{used,changed}){
    File.WriteAllBytes(item,installer);RecordPackage(item,true);
   }
   PruneInstallers(root);
   check(File.Exists(used),"недавний установщик");
   File.AppendAllText(changed,"extra");
   foreach(string item in new[]{used,changed})File.SetLastWriteTimeUtc(item,DateTime.UtcNow.AddDays(-2));
   PruneInstallers(root);
   check(!File.Exists(used)&&File.Exists(changed),"сохранять изменённый установщик");
   check(!Directory.Exists(older)&&Directory.Exists(prior)&&Directory.Exists(modified)&&Directory.Exists(untracked)&&Directory.Exists(target),"безопасная очистка");
  }finally{Directory.Delete(root,true);}
  Console.WriteLine("PASS: update versions, setup and portable assets, integrity, failed extraction cleanup and runtime files");
 }
}
