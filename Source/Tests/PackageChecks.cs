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
 void CheckUpdatePackages(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Обновления · "+name);};
  Action<Action,string> reject=(run,name)=>{
   try{run();}catch(InvalidDataException){return;}
   throw new InvalidDataException("Принято некорректное обновление · "+name);
  };
  var current=new Version(UpdatePackage.CurrentVersion);
  var next=new Version(current.Major,current.Minor,current.Build+1);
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
  }finally{Directory.Delete(root,true);}
  Console.WriteLine("PASS: update versions, setup and portable assets, integrity, failed extraction cleanup and runtime files");
 }
}
