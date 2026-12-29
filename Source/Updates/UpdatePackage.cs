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
 // Internal build IDs keep portable restart and profile migration independent of public tags.
 internal const int Build=211;
 internal const string CurrentVersion="1.2.13";
 internal const string Repo="Lerch4ik/VeloraBar";
 const int Limit=16*1024*1024;
 internal System.Version Version;
 internal string Url,Digest;
 internal bool Preview;
 internal string Label{get{return Version+(Preview?" · тестовая":"");}}
 internal static UpdatePackage SelectList(string text,bool installed,bool previous){
  var releases=new JavaScriptSerializer().Deserialize<Map[]>(text);
  if(releases==null)throw new InvalidDataException("Пустой ответ GitHub.");
  UpdatePackage best=null;
  foreach(var item in releases){
   if(item==null||!false.Equals(item["draft"])||previous&&!false.Equals(item["prerelease"]))continue;
   try{
    var match=Parse(item,installed,!previous,previous);
    if(match!=null&&(best==null||match.Version>best.Version||match.Version==best.Version&&!match.Preview))best=match;
   }catch(InvalidDataException){/* Skip legacy tags and incomplete packages. */}
  }
  return best;
 }
 internal static UpdatePackage Select(string text,bool installed=false){
  var release=new JavaScriptSerializer().Deserialize<Map>(text);
  return Parse(release,installed,false,false);
 }
 static UpdatePackage Parse(Map release,bool installed,bool testing,bool previous){
  bool preview=true.Equals(release["prerelease"]);
  if(!false.Equals(release["draft"])||!(false.Equals(release["prerelease"])||testing&&preview))throw new InvalidDataException("Версия не опубликована.");
  var tag=(string)release["tag_name"];
  var core=tag;
  if(preview&&tag!=null)core=Regex.Replace(tag,@"-(?:alpha|beta|rc)(?:\.?[0-9]{1,6})?\z","");
  if(core==null||!Regex.IsMatch(core,@"\Av(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\.(0|[1-9][0-9]{0,5})\z"))
   throw new InvalidDataException("Неизвестная версия VeloraBar.");
  var number=new System.Version(core.Substring(1));
  var current=new System.Version(CurrentVersion);
  if(previous?(number>=current||number<new Version(1,1,0)):number<=current)return null;
  var file=installed?"VeloraBar-Setup.exe":"VeloraBar-Portable.zip";
  foreach(Map asset in (System.Collections.IEnumerable)release["assets"]){
   if((string)asset["name"]!=file)continue;
   string url="https://github.com/"+Repo+"/releases/download/"+tag+"/"+file;
   if((string)asset["browser_download_url"]!=url||Convert.ToInt64(asset["size"])>Limit)break;
   var digest=asset["digest"] as string;
   if(digest==null||!Regex.IsMatch(digest,@"\Asha256:[0-9a-f]{64}\z"))break;
   return new UpdatePackage{Version=number,Preview=preview,Url=url,Digest=digest};
  }
  throw new InvalidDataException("Не найден файл VeloraBar с контрольной суммой GitHub.");
 }
 internal static string HttpError(int status,bool limited){
  if(status==429||status==403&&limited)return "Исчерпан лимит запросов GitHub. Повтори проверку позже.";
  if(status==403)return "GitHub отклонил запрос (403).";
  if(status==404)return "Релиз или файл не найден на GitHub (404).";
  return "GitHub вернул ошибку HTTP "+status+".";
 }
 internal static void ConfigureHttps(){
  // csc builds without app.config can inherit legacy .NET Framework TLS defaults.
  AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto",false);
  AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions",false);
  try{ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;}
  catch(ArgumentException){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
  catch(NotSupportedException){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
 }
 static async Task<byte[]> Fetch(string url,int max){
  for(int attempt=0;;attempt++){
   try{
    return await FetchOnce(url,max,attempt!=0).ConfigureAwait(false);
   }catch(TaskCanceledException){if(attempt!=0)throw;}
   catch(HttpRequestException){if(attempt!=0)throw;}
   catch(ArgumentException){if(attempt!=0)throw;}
   await Task.Delay(600).ConfigureAwait(false);
  }
 }
 internal static async Task<byte[]> FetchOnce(string url,int max,bool compatible){
  var handler=new HttpClientHandler{AllowAutoRedirect=false};
  if(compatible)handler.SslProtocols=System.Security.Authentication.SslProtocols.Tls12;
  using(var client=new HttpClient(handler)){
   client.DefaultRequestHeaders.UserAgent.ParseAdd("VeloraBar/"+CurrentVersion);
   client.Timeout=TimeSpan.FromSeconds(max==Limit?30:12);client.MaxResponseContentBufferSize=max;
   return await Request(client,url,!compatible).ConfigureAwait(false);
  }
 }
 static async Task<byte[]> Request(HttpClient client,string url,bool retry){
  for(int hop=0;hop<4;hop++){
   using(var reply=await client.GetAsync(url).ConfigureAwait(false)){
    int code=(int)reply.StatusCode;
    if(code>=300&&code<400){
     var next=reply.Headers.Location;
     if(next==null||!next.IsAbsoluteUri||next.Scheme!="https"||!next.IsDefaultPort||
       (next.Host!="release-assets.githubusercontent.com"&&next.Host!="objects.githubusercontent.com"))
      throw new InvalidDataException("Неизвестный адрес загрузки.");
     url=next.AbsoluteUri;continue;
    }
    if(!reply.IsSuccessStatusCode){
     if(retry&&(code==502||code==503||code==504))throw new HttpRequestException();
     System.Collections.Generic.IEnumerable<string> values;
     bool limited=reply.Headers.TryGetValues("X-RateLimit-Remaining",out values)&&System.Linq.Enumerable.Contains(values,"0");
     throw new IOException(HttpError(code,limited));
    }
    return await reply.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
   }
  }
  throw new IOException("Слишком много перенаправлений.");
 }
 internal static async Task<UpdatePackage> Latest(bool installed,bool testing=false,bool previous=false){
  var api="https://api.github.com/repos/"+Repo;
  var info=new JavaScriptSerializer().Deserialize<Map>(Encoding.UTF8.GetString(await Fetch(api,512*1024).ConfigureAwait(false)));
  if(Convert.ToInt64(((Map)info["owner"])["id"])!=163652303||!Repo.Equals(info["full_name"]))
   throw new InvalidDataException("Владелец репозитория изменился.");
  if(testing||previous){
   var bytes=await Fetch(api+"/releases?per_page=30",2*1024*1024).ConfigureAwait(false);
   return SelectList(Encoding.UTF8.GetString(bytes),installed,previous);
  }
  return Select(Encoding.UTF8.GetString(await Fetch(api+"/releases/latest",1024*1024).ConfigureAwait(false)),installed);
 }
 internal async Task<string> Download(string root,string[] files){
  var data=await Fetch(Url,Limit).ConfigureAwait(false);
  return Extract(data,root,files);
 }
 internal async Task<string> DownloadInstaller(string root){
  var data=await Fetch(Url,Limit).ConfigureAwait(false);
  Verify(data);
  Directory.CreateDirectory(root);
  var path=Path.Combine(root,"VeloraBar-Setup-"+Guid.NewGuid().ToString("N")+".exe");
  using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))output.Write(data,0,data.Length);
  return path;
 }
 void Verify(byte[] data){
  using(var sha=SHA256.Create()){
   if(Digest!="sha256:"+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant())
    throw new InvalidDataException("Контрольная сумма архива не совпала. Обновление отменено.");
  }
 }
 internal string Extract(byte[] data,string root,string[] files){
  Verify(data);
  var folder=Path.Combine(root,"v"+Version+"-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  try{
   using(var zip=new ZipArchive(new MemoryStream(data),ZipArchiveMode.Read)){
    int remaining=Limit;
    var buffer=new byte[32768];
    foreach(var file in files){
     var entry=zip.GetEntry("VeloraBar/"+file);
     if(entry==null||entry.Length<=0||entry.Length>remaining)throw new InvalidDataException("Повреждён файл "+file);
     Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder,file)));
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
