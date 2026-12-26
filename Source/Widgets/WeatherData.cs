using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed class WeatherData {
 internal string Temperature,Feels,Wind,Humidity,Source="Open-Meteo",Error;
 internal enum Sky {Unknown,Clear,Partly,Cloud,Fog,Drizzle,Rain,Snow,Storm,Sleet}
 internal Sky Condition;
 internal bool Night;
 internal sealed class Period {
  internal DateTime Time;
  internal double Low,High;
  internal Sky Condition;
  internal bool Night;
 }
 internal readonly List<Period> Days=new List<Period>(),Hours=new List<Period>();
 static Sky Wmo(object raw){
  double value;
  if(!Number(raw,0,99,out value)||value!=Math.Truncate(value))return Sky.Unknown;
  switch((int)value){
   case 0:return Sky.Clear;
   case 1:case 2:return Sky.Partly;
   case 3:return Sky.Cloud;
   case 45:case 48:return Sky.Fog;
   case 51:case 53:case 55:case 56:case 57:return Sky.Drizzle;
   case 61:case 63:case 65:case 66:case 67:case 80:case 81:case 82:return Sky.Rain;
   case 71:case 73:case 75:case 77:case 85:case 86:return Sky.Snow;
   case 95:case 96:case 99:return Sky.Storm;
   default:return Sky.Unknown;
  }
 }
 static Sky MetSky(Map row,out bool night){
  string code=Profile.Get(Child(Child(row,"next_1_hours"),"summary"),"symbol_code");
  if(code=="")code=Profile.Get(Child(Child(row,"next_6_hours"),"summary"),"symbol_code");
  night=code.EndsWith("_night")||code.EndsWith("_polartwilight");
  if(code.Contains("thunder"))return Sky.Storm;
  if(code.Contains("snow"))return Sky.Snow;
  if(code.Contains("sleet"))return Sky.Sleet;
  if(code.Contains("rain"))return Sky.Rain;
  switch(code.Split('_')[0]){
   case "clearsky":return Sky.Clear;
   case "fair":case "partlycloudy":return Sky.Partly;
   case "cloudy":return Sky.Cloud;
   case "fog":return Sky.Fog;
   default:return Sky.Unknown;
  }
 }
 internal static string MetUrl(string coords){
  // MET requests a maximum of four decimal places. Two are enough for a city.
  string[] parts=coords.Split('=','&');
  return "https://api.met.no/weatherapi/locationforecast/2.0/compact?lat="+
   Double.Parse(parts[1],inv).ToString("0.##",inv)+"&lon="+Double.Parse(parts[3],inv).ToString("0.##",inv);
 }
 static Map Child(Map item,string key){
  object o;return item!=null&&item.TryGetValue(key,out o)?o as Map:null;
 }
 internal static WeatherData ParseMet(Map response,DateTime utc){
  Map properties=Child(response,"properties");
  if(properties==null)return null;
  Map units=Child(Child(properties,"meta"),"units");
  if(Profile.Get(units,"air_temperature","celsius")!="celsius")return null;
  var readings=new List<Tuple<DateTime,double,Map,Map>>();
  foreach(var row in Profile.List(properties,"timeseries").OfType<Map>()){
   DateTime time;double value;
   var details=Child(Child(Child(row,"data"),"instant"),"details");
   if(details==null||!DateTime.TryParse(Profile.Get(row,"time"),inv,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time)||
      !Field(details,"air_temperature",-120,90,out value))continue;
   readings.Add(Tuple.Create(time,value,details,Child(row,"data")));
  }
  var now=readings.OrderBy(r=>Math.Abs((r.Item1-utc).TotalMinutes)).FirstOrDefault();
  if(now==null||Math.Abs((now.Item1-utc).TotalHours)>3)return null;
  var current=new Map{{"temperature_2m",now.Item2}};
  double n;
  if(Field(now.Item3,"relative_humidity",0,100,out n))current["relative_humidity_2m"]=n;
  if(Profile.Get(units,"wind_speed","m/s")=="m/s"&&Field(now.Item3,"wind_speed",0,150,out n))current["wind_speed_10m"]=n*3.6;
  var data=Parse(new Map{{"current",current}});
  data.Source="MET Norway";
  data.Condition=MetSky(now.Item4,out data.Night);
  // MET timestamps are UTC. Keep the same PC-local day boundaries for both views.
  foreach(var next in readings.Where(r=>r.Item1>utc).OrderBy(r=>r.Item1)){
   var period=new Period{Time=next.Item1.ToLocalTime(),Low=next.Item2,High=next.Item2};
   period.Condition=MetSky(next.Item4,out period.Night);
   data.Hours.Add(period);
  }
  foreach(var group in data.Hours.GroupBy(h=>h.Time.Date).Take(5)){
   var midday=group.Where(h=>h.Condition!=Sky.Unknown).OrderBy(h=>Math.Abs(h.Time.Hour-12)).FirstOrDefault();
   data.Days.Add(new Period{Time=group.Key,Low=group.Min(h=>h.Low),High=group.Max(h=>h.High),
    Condition=midday==null?Sky.Unknown:midday.Condition});
  }
  data.Hours.RemoveAll(h=>h.Time.Date>utc.ToLocalTime().Date.AddDays(4));
  return data;
 }
 internal static IEnumerable<Map> Cities(Map response,bool photon){
  if(response==null)yield break;
  foreach(var row in Profile.List(response,photon?"features":"results").OfType<Map>()){
   var item=photon?Child(row,"properties"):row;
   if(item==null)continue;
   string name=Profile.Get(item,"name");
   if(String.IsNullOrWhiteSpace(name))continue;
   object a,b;
   if(photon){
    Map geometry=Child(row,"geometry");
    if(geometry==null||Profile.Get(geometry,"type")!="Point")continue;
    var pair=Profile.List(geometry,"coordinates");if(pair.Length<2)continue;
    a=pair[1];b=pair[0];
   }else if(!item.TryGetValue("latitude",out a)||!item.TryGetValue("longitude",out b))continue;
   string label=String.Join(", ",new[]{name,Profile.Get(item,photon?"state":"admin1"),Profile.Get(item,"country")}.Where(v=>v.Length>0).Distinct());
   var place=new Map{{"label",label},{"latitude",a},{"longitude",b}};
   if(Coordinates(place)!="")yield return place;
  }
 }
 internal static string Failure(Exception error){
  for(var e=error;e!=null;e=e.InnerException){
   var http=e as WeatherHttpError;
   if(http!=null)return "HTTP "+http.Code+(http.Code==429?" (лимит запросов)":http.Code==403?" (доступ запрещён)":"");
   if(e is OperationCanceledException)return "истекло время ожидания";
   if(e is System.Security.Authentication.AuthenticationException)return "ошибка защищённого соединения";
   var web=e as System.Net.WebException;
   if(web!=null)switch(web.Status){
    case System.Net.WebExceptionStatus.NameResolutionFailure:return "ошибка DNS";
    case System.Net.WebExceptionStatus.ProxyNameResolutionFailure:return "недоступен прокси";
    case System.Net.WebExceptionStatus.ConnectFailure:return "не удалось соединиться";
    case System.Net.WebExceptionStatus.Timeout:return "истекло время ожидания";
    case System.Net.WebExceptionStatus.TrustFailure:return "ошибка сертификата";
    case System.Net.WebExceptionStatus.SecureChannelFailure:return "ошибка TLS";
   }
  }
  return error is ArgumentException||error is InvalidOperationException?"неверный формат ответа":"сбой подключения";
 }
 internal static async Task<WeatherData> Fetch(string coords,int mode,Func<string,Task<Map>> request,Func<bool> valid){
  var errors=new List<string>();
  WeatherData partial=null;
  if(mode!=2){
   foreach(bool simple in new[]{false,true}){
    if(!valid())return null;
    try{
     var data=Parse(await request(Url(coords,simple)));
     if(data!=null){
      // A current-only response is usable but has no forecast. In auto mode
      // try the backup before accepting it, without mixing cities or providers.
      if(mode==1||data.Days.Count>0&&data.Hours.Count>0)return data;
      partial=data;break;
     }
     if(simple)errors.Add("Open-Meteo · нет температуры");
    }catch(Exception e){
     var status=e as WeatherHttpError;
     if(!simple&&status!=null&&status.Code==400)continue;
     errors.Add("Open-Meteo · "+Failure(e));break;
    }
   }
  }
  if(mode!=1&&valid()){
   try{
    var data=ParseMet(await request(MetUrl(coords)),DateTime.UtcNow);
    if(data!=null){
     if(partial==null||data.Days.Count>0&&data.Hours.Count>0)return data;
    }else errors.Add("MET Norway · нет актуальной температуры");
   }catch(Exception e){errors.Add("MET Norway · "+Failure(e));}
  }
  if(partial!=null)return partial;
  return new WeatherData{Error=String.Join("\r\n",errors)};
 }
 static readonly CultureInfo inv=CultureInfo.InvariantCulture,ru=CultureInfo.GetCultureInfo("ru-RU");
 static bool Number(object input,double min,double max,out double value){
  value=0;
  if(input==null||input is bool)return false;
  string text=Convert.ToString(input,inv).Trim().Replace(',','.');
  return Double.TryParse(text,NumberStyles.Float,inv,out value)&&value>=min&&value<=max;
 }
 internal static string Coordinates(Map city){
  object lat,lon;double a,b;
  if(city==null||(!city.TryGetValue("latitude",out lat)&&!city.TryGetValue("lat",out lat))||
     (!city.TryGetValue("longitude",out lon)&&!city.TryGetValue("lon",out lon))||
     !Number(lat,-90,90,out a)||!Number(lon,-180,180,out b))return "";
  return "latitude="+a.ToString("0.######",inv)+"&longitude="+b.ToString("0.######",inv);
 }
 internal static string Url(string coords,bool simple){
  return "https://api.open-meteo.com/v1/forecast?"+coords+(simple?"&current_weather=true":
   "&current=temperature_2m,apparent_temperature,wind_speed_10m,relative_humidity_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min,weather_code&timezone=auto&forecast_days=5");
 }
 static bool Field(Map item,string key,double min,double max,out double value){
  object raw;item.TryGetValue(key,out raw);return Number(raw,min,max,out value);
 }
 internal static WeatherData Parse(Map response){
  if(response==null)return null;
  Map current=Profile.Sub(response,"current");double t,x;
  if(!Field(current,"temperature_2m",-120,90,out t)){
   current=Profile.Sub(response,"current_weather");
   if(!Field(current,"temperature",-120,90,out t))return null;
  }
  var data=new WeatherData{Temperature=Math.Round(t,MidpointRounding.AwayFromZero).ToString("0",ru)+"°C"};
  object code;
  if(current.TryGetValue("weather_code",out code)||current.TryGetValue("weathercode",out code))data.Condition=Wmo(code);
  data.Night=Field(current,"is_day",0,1,out x)&&x==0;
  if(Field(current,"apparent_temperature",-150,150,out x))data.Feels=x.ToString("0.#",ru)+"°";
  if(Field(current,"relative_humidity_2m",0,100,out x))data.Humidity=x.ToString("0",ru)+"%";
  if(Field(current,"wind_speed_10m",0,550,out x)||Field(current,"windspeed",0,550,out x))data.Wind=x.ToString("0.#",ru)+" км/ч";
  var hourly=Profile.Sub(response,"hourly");
  var times=Profile.List(hourly,"time");var temperatures=Profile.List(hourly,"temperature_2m");
  var icons=Profile.List(hourly,"weather_code");var light=Profile.List(hourly,"is_day");
  DateTime localNow;
  // Open-Meteo returns both timestamps in the selected city's time zone.
  if(DateTime.TryParse(Profile.Get(current,"time"),inv,DateTimeStyles.None,out localNow)){
   for(int i=0;i<times.Length&&i<temperatures.Length;i++){
    DateTime time;double value;
    if(!DateTime.TryParse(times[i] as string,inv,DateTimeStyles.None,out time)||time<=localNow||
       !Number(temperatures[i],-120,90,out value))continue;
    data.Hours.Add(new Period{Time=time,Low=value,High=value,Condition=i<icons.Length?Wmo(icons[i]):Sky.Unknown,
     Night=i<light.Length&&Number(light[i],0,1,out x)&&x==0});
   }
  }
  var daily=Profile.Sub(response,"daily");
  var lo=Profile.List(daily,"temperature_2m_min");var hi=Profile.List(daily,"temperature_2m_max");
  var days=Profile.List(daily,"time");var codes=Profile.List(daily,"weather_code");
  for(int i=0;i<5&&i<days.Length&&i<lo.Length&&i<hi.Length;i++){
   double a,b;DateTime day;
   if(!DateTime.TryParseExact(days[i] as string,"yyyy-MM-dd",inv,DateTimeStyles.None,out day)||
      !Number(lo[i],-120,90,out a)||!Number(hi[i],-120,90,out b)||a>b)continue;
   data.Days.Add(new Period{Time=day,Low=a,High=b,Condition=i<codes.Length?Wmo(codes[i]):Sky.Unknown});
  }
  return data;
 }
}

internal sealed class WeatherHttpError:Exception {
 internal readonly int Code;
 internal WeatherHttpError(int code){Code=code;}
}
