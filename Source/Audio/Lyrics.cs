using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal static class Lyrics {
 internal sealed class Line {internal int Time;internal string Text;}
 static readonly Regex tags=new Regex(@"\[([0-9]{1,3}):([0-5][0-9])(?:[.:]([0-9]{1,3}))?\]");
 internal static Line[] Parse(string lrc){
  var lines=new List<Line>();
  if(String.IsNullOrEmpty(lrc)||lrc.Length>131072)return lines.ToArray();
  var offset=Regex.Match(lrc,@"(?i)\[offset:\s*([+-]?[0-9]{1,6})\]");
  int advance=offset.Success?int.Parse(offset.Groups[1].Value,CultureInfo.InvariantCulture):0;
  foreach(string row in lrc.Split('\n')){
   var matches=tags.Matches(row);
   if(matches.Count==0||matches.Count>32)continue;
   string text=tags.Replace(row,"").Trim();
   if(text.Length>500)continue;
   foreach(Match m in matches){
    int time=int.Parse(m.Groups[1].Value)*60000+int.Parse(m.Groups[2].Value)*1000+int.Parse(m.Groups[3].Value.PadRight(3,'0'));
    lines.Add(new Line{Time=time-advance,Text=text});
   }
  }
  if(!lines.Any(x=>x.Text.Length>0))return new Line[0];
  return lines.OrderBy(x=>x.Time).ToArray();
 }
 internal static int Current(Line[] lines,double ms){
  int lo=0,hi=lines.Length;
  while(lo<hi){
   int mid=lo+(hi-lo)/2;
   if(lines[mid].Time<=ms)lo=mid+1;else hi=mid;
  }
  return lo-1;
 }
 static string Clean(string s){
  return Regex.Replace((s??"").Trim().ToLowerInvariant(),@"[\s\p{Pd}]+"," ");
 }
 internal static Line[] MatchSong(string json,string title,string artist,double seconds){
  var rows=new JavaScriptSerializer().DeserializeObject(json) as object[];
  if(rows==null)return new Line[0];
  var best=new Line[0];double distance=2.1;
  foreach(var row in rows.OfType<Map>()){
   object duration;
   if(!row.TryGetValue("duration",out duration)||duration==null)continue;
   double durationSeconds;
   if(!double.TryParse(Convert.ToString(duration,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out durationSeconds)
      ||double.IsNaN(durationSeconds)||double.IsInfinity(durationSeconds)||durationSeconds<=0)continue;
   double delta=Math.Abs(durationSeconds-seconds);
   if(delta>=distance||Clean(Profile.Get(row,"trackName"))!=Clean(title)||Clean(Profile.Get(row,"artistName"))!=Clean(artist))continue;
   var parsed=Parse(Profile.Get(row,"syncedLyrics"));
   if(parsed.Length>0&&parsed[0].Time<seconds*1000){best=parsed;distance=delta;}
  }
  return best;
 }
 static readonly Lazy<HttpClient> client=new Lazy<HttpClient>(()=>{
  var http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate}){
   Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=1048576};
  http.DefaultRequestHeaders.UserAgent.ParseAdd("VeloraBar/"+UpdatePackage.CurrentVersion+" (+https://github.com/Lerch4ik/VeloraBar)");
  return http;
 });
 internal static async Task<Line[]> Load(string title,string artist,double seconds,CancellationToken cancel){
  await Task.Delay(350,cancel).ConfigureAwait(false);
  string url="https://lrclib.net/api/search?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(artist);
  using(var response=await client.Value.GetAsync(url,cancel).ConfigureAwait(false)){
   response.EnsureSuccessStatusCode();
   var json=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
   cancel.ThrowIfCancellationRequested();
   return MatchSong(json,title,artist,seconds);
  }
 }
}
