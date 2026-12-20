using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed class UpdatePackage {
 internal const int Build=128;
 internal const string Repo="Lerch4ik/VeloraBar";
 const int Limit=16*1024*1024;
 internal int Version;
 internal string Url,Digest;
 internal static UpdatePackage Select(string text){
  var release=new JavaScriptSerializer().Deserialize<Map>(text);
  if(!false.Equals(release["draft"])||!false.Equals(release["prerelease"]))throw new InvalidDataException("Версия не опубликована.");
  var tag=(string)release["tag_name"];
  var m=Regex.Match(tag,@"\Av1\.0-beta([1-9][0-9]{0,5})\z");
  if(!m.Success)throw new InvalidDataException("Неизвестная версия VeloraBar.");
  int number=int.Parse(m.Groups[1].Value);
  if(number<=Build)return null;
  var file="VeloraBar-Win11-"+tag+".zip";
  foreach(Map asset in (System.Collections.IEnumerable)release["assets"]){
   if((string)asset["name"]!=file)continue;
   string url="https://github.com/"+Repo+"/releases/download/"+tag+"/"+file;
   if((string)asset["browser_download_url"]!=url||Convert.ToInt64(asset["size"])>Limit)break;
   var digest=asset["digest"] as string;
   if(digest==null||!Regex.IsMatch(digest,@"\Asha256:[0-9a-f]{64}\z"))break;
   return new UpdatePackage{Version=number,Url=url,Digest=digest};
  }
  throw new InvalidDataException("Не найден архив VeloraBar с контрольной суммой GitHub.");
 }
 static async Task<byte[]> Fetch(string url,int max){
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false})){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("VeloraBar/1.0-beta"+Build);
   client.Timeout=TimeSpan.FromSeconds(30);client.MaxResponseContentBufferSize=max;
   for(int hop=0;hop<4;hop++){
    using(var reply=await client.GetAsync(url).ConfigureAwait(false)){
     if(reply.StatusCode==HttpStatusCode.NotFound)throw new IOException("Релиз ещё не опубликован или недоступен.");
     if((int)reply.StatusCode>=300&&(int)reply.StatusCode<400){
      var next=reply.Headers.Location;
      if(next==null||!next.IsAbsoluteUri||next.Scheme!="https"||!next.IsDefaultPort||
        (next.Host!="release-assets.githubusercontent.com"&&next.Host!="objects.githubusercontent.com"))
       throw new InvalidDataException("Неизвестный адрес загрузки.");
      url=next.AbsoluteUri;continue;
     }
     reply.EnsureSuccessStatusCode();
     return await reply.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    }
   }
   throw new IOException("Слишком много перенаправлений.");
  }
 }
 internal static async Task<UpdatePackage> Latest(){
  var api="https://api.github.com/repos/"+Repo;
  var info=new JavaScriptSerializer().Deserialize<Map>(Encoding.UTF8.GetString(await Fetch(api,512*1024).ConfigureAwait(false)));
  if(Convert.ToInt64(((Map)info["owner"])["id"])!=163652303||!Repo.Equals(info["full_name"]))
   throw new InvalidDataException("Владелец репозитория изменился.");
  return Select(Encoding.UTF8.GetString(await Fetch(api+"/releases/latest",1024*1024).ConfigureAwait(false)));
 }
 internal async Task<string> Download(string root,string[] files){
  var data=await Fetch(Url,Limit).ConfigureAwait(false);
  return Extract(data,root,files);
 }
 internal string Extract(byte[] data,string root,string[] files){
  using(var sha=SHA256.Create()){
   if(Digest!="sha256:"+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant())
    throw new InvalidDataException("Контрольная сумма архива не совпала. Обновление отменено.");
  }
  var folder=Path.Combine(root,"beta"+Version+"-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  try{
   using(var zip=new ZipArchive(new MemoryStream(data),ZipArchiveMode.Read)){
    int remaining=Limit;
    var buffer=new byte[32768];
    foreach(var file in files){
     var entry=zip.GetEntry("VeloraBar/"+file);
     if(entry==null||entry.Length<=0||entry.Length>remaining)throw new InvalidDataException("Повреждён файл "+file);
     using(var src=entry.Open())
     using(var dst=new FileStream(Path.Combine(folder,file),FileMode.CreateNew,FileAccess.Write)){
      int n;
      while((n=src.Read(buffer,0,buffer.Length))>0){
       remaining-=n;if(remaining<0)throw new InvalidDataException("Архив слишком большой.");
       dst.Write(buffer,0,n);
      }
      if(dst.Length!=entry.Length)throw new InvalidDataException("Неполный файл "+file);
     }
    }
   }
   return folder;
  }catch{try{Directory.Delete(folder,true);}catch{}throw;}
 }
}
