using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed class Profile {
 internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraDesktop");
 internal static readonly string FileName=Path.Combine(Home,"settings"+UpdatePackage.Build+".json");
 internal static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=2097152,RecursionLimit=24};
 internal Map data,options,studio;
 internal static Map Sub(Map m,string key){
  object o;if(m.TryGetValue(key,out o)&&o is Map)return (Map)o;
  var child=new Map();m[key]=child;return child;
 }
 internal static string Get(Map m,string key,string def=""){
  object o;return m!=null&&m.TryGetValue(key,out o)&&o is string?(string)o:def;
 }
 internal static object[] List(Map m,string key){
  object o;if(m.TryGetValue(key,out o) && o is object[])return (object[])o;
  return new object[0];
 }
 internal static int Number(Map m,string key,int def,int min,int max){
  object v;if(!m.TryGetValue(key,out v)||!(v is int||v is long||v is double||v is decimal))return def;
  return (int)Math.Max(min,Math.Min(max,Convert.ToDouble(v)));
 }
 internal static bool Flag(Map m,string key,bool def){object v;return m.TryGetValue(key,out v)&&v is bool?(bool)v:def;}
 internal bool On(string key,bool def=true){return Flag(options,key,def);}
 internal bool Rule(string key,bool def=false){return Flag(studio,key,def);}
 internal int N(string key,int def,int min,int max){return Number(options,key,def,min,max);}
 internal int Skin{get{return N("Skin",1,0,5);}}
 // Compact and full heights are independent. Linked displays continue to
 // resolve the main values until a local style is enabled.
 internal struct ScreenStyle {
  readonly Profile profile;
  internal readonly Map Values;
  internal readonly string Prefix;
  internal ScreenStyle(Profile p,string screen){
   profile=p;
   bool local=screen!="main"&&p.Rule(screen+":independent");
   Prefix=local?screen+":look:":"";
   Values=local?p.studio:p.options;
  }
  internal int N(string key,int def,int min,int max){return Number(Values,Prefix+key,def,min,max);}
  internal bool On(string key){return Flag(Values,Prefix+key,false);}
  internal int Skin{get{return N("Skin",1,0,5);}}
  internal string HeightKey{get{return Prefix+(Skin==3?"CompactHeight":"BarHeight");}}
  internal int Height{get{return Number(Values,HeightKey,Skin==3?48:64,48,76);}}
  internal int BlockHeight{get{return Math.Max(46,Height-6);}}
  internal int Radius{get{return profile.N("PanelRadius",Skin==4?32:17,0,32);}}
  internal bool Merge{get{return profile.Rule(Prefix+"Merge",true);}}
  internal int Material{get{return Skin==2?N("Material",0,0,2):0;}}
 }
 internal ScreenStyle Look(string screen){return new ScreenStyle(this,screen);}
 internal int BarHeight{get{return Look("main").Height;}}
 internal void InitializeScreen(string screen){
  var look=Look(screen);
  if(look.Prefix==""||look.Values.ContainsKey(look.Prefix+"Skin"))return;
  look.Values[look.Prefix+"Skin"]=Skin;
  foreach(string key in new[]{"BarHeight","CompactHeight","BottomGap","Dynamic","Material","Strength","Saturation"})
   if(options.ContainsKey(key))look.Values[look.Prefix+key]=options[key];
  studio[look.Prefix+"Merge"]=Rule("Merge",true);
 }
 internal static int StyleDensity(int skin){
  switch(skin){
   case 0:return 94;
   case 2:return 60;
   case 3:return 96;
   case 4:return 90;
   default:return 82;
  }
 }
 internal int DefaultDensity{
  get{
   object v;
   if(!data.TryGetValue("opacity",out v)||!(v is double||v is decimal||v is int||v is long))return StyleDensity(Skin);
   double value=Convert.ToDouble(v);
   return (int)Math.Round(Math.Min(100,Math.Max(0,value<=1?value*100:value)));
  }
 }
 internal int ScreenDensity(string screen){
  return Rule(screen+":styleOpacity")||!data.ContainsKey("opacity")?StyleDensity(Look(screen).Skin):DefaultDensity;
 }
 internal void RestoreDensity(string screen){
  foreach(string id in new[]{"Shell","Quick","Center","Tray"})studio.Remove(screen+":"+id+":alpha");
  // A legacy global opacity may still be in use on the other screens.
  if(data.ContainsKey("opacity"))studio[screen+":styleOpacity"]=true;
 }
 internal static bool SeparateBlocks(int skin,bool merged,bool maximized){
  return skin!=0&&skin!=3&&!merged&&!(skin==5&&maximized);
 }
 internal double Density(string screen,string part,string scene,bool bright){
  double value=Number(studio,screen+":"+part+":alpha",ScreenDensity(screen),0,100)/100d;
  // Keep the entire slider range usable in every scene, including 0 and 100.
  if(Rule("Desktop")&&scene=="Desktop")value-=.32*value*(1-value);
  if(Rule("Browser")&&scene=="Browser")value+=.55*value*(1-value);
  if(Rule("Adaptive")&&bright)value+=.35*value*(1-value);
  return value;
 }
 internal static bool SuppliedByWindows(string id){
  switch(id){
   case "Apps":case "Start":case "TrayArrow":case "Add":case "Language":
   case "Sound":case "CalendarButton":case "PowerBox":case "Network":return true;
   default:return false;
  }
 }
 internal bool WindowsPanel{get{return Flag(data,"WindowsPanel",false);}}
 internal static string WidgetKey(bool primary,string id){
  return (primary?"See":"Ext")+(id=="PlayerCapsule"?"Media":id);
 }
 internal bool WidgetDefault(bool primary,string id,string screen="main"){
  if(Look(screen).Skin==3&&(id=="Stats"||id=="Add"||id=="Recycle"||id=="PlayerCapsule"))return false;
  return primary?id!="Add"&&id!="Stats"&&id!="Recycle":
   id=="Weather"||id=="Start"||id=="Apps"||id=="Language"||id=="CalendarButton"||id=="Devices"||id=="Settings";
 }
 internal bool Widget(bool primary,string id,string screen="main"){
  return (primary&&id=="Settings")||On(WidgetKey(primary,id),WidgetDefault(primary,id,screen));
 }
 internal static int WheelSteps(ref int remainder,int delta){
  remainder+=delta;
  int steps=remainder/120;
  remainder%=120;
  return steps;
 }
 internal bool PlayerVisible(bool primary,bool song,string screen="main"){
  return Widget(primary,"PlayerCapsule",screen)&&(song||!On("SmartMedia")||!Widget(primary,"Weather",screen));
 }
 internal static string ThemeSurface(string theme){
  return theme=="Ocean"?"#10232E":theme=="Rose"?"#271C29":"#171A25";
 }
 // Presentation can travel between computers. Launch history, data sources,
 // local folders and hardware-specific choices must stay with this profile.
 static readonly string[] appearanceKeys={"theme","iconSize","motion","opacity","zones"};
 static bool LocalOption(string key){
  switch(key){
   case "City":case "RecentApps":case "SmartFolders":case "StartSync":case "AutoArt":
   case "AuraStart":case "WinLauncher":case "LowAlerts":case "AutoUpdates":
   case "IdleSavings":case "TestReleases":case "CleanVersions":case "Economy":case "WindowSnap":case "CenterTrim":case "GameMode":
   case "ExtraScreens":case "ExtHideNative":case "MirrorClock":
   case "WheelVolume":case "PlayerWheel":case "DiscordButtons":return true;
  }
  return false;
 }
 static bool LocalStudio(string key){
  return key=="App"||key=="Folders"||key=="AutoIcons"||key=="Idle"||key=="QuietGame"||
         key=="Info"||key.StartsWith("alert:",StringComparison.Ordinal);
 }
 internal void ResetAppearance(){
  foreach(string key in appearanceKeys)data.Remove(key);
  foreach(string key in options.Keys.Where(k=>!LocalOption(k)).ToArray())options.Remove(key);
  foreach(string key in studio.Keys.Where(k=>!LocalStudio(k)).ToArray())studio.Remove(key);
 }
 internal Profile Appearance(){
  var copy=Copy();
  foreach(string k in copy.data.Keys.Where(x=>!appearanceKeys.Contains(x)&&x!="studio"&&x!="options").ToArray())copy.data.Remove(k);
  foreach(string k in copy.options.Keys.Where(LocalOption).ToArray())copy.options.Remove(k);
  foreach(string k in copy.studio.Keys.Where(LocalStudio).ToArray())copy.studio.Remove(k);
  // A full export must also restore defaults for options that were never set.
  copy.data["appearanceVersion"]=1;
  return copy;
 }
 internal void ApplyAppearance(Profile other){
  object version;
  bool full=other.data.TryGetValue("appearanceVersion",out version);
  if(full&&!Equals(version,1))throw new InvalidDataException("Неподдерживаемая версия оформления.");
  foreach(string key in appearanceKeys.Concat(new[]{"alpha","icons"})){
   object v;
   if(!other.data.TryGetValue(key,out v))continue;
   bool valid=key=="theme"||key=="zones"?v is string:key=="motion"?v is bool:
              v is int||v is long||v is double||v is decimal;
   if(!valid)throw new InvalidDataException("Некорректное значение в оформлении — "+key);
  }
  if(full)ResetAppearance();
  else{
   // Global values in legacy presets replace stale overrides. Explicit block
   // values and custom colours from the same file take precedence below.
   if(other.data.ContainsKey("opacity")||other.data.ContainsKey("alpha"))
    foreach(string k in studio.Keys.Where(k=>!LocalStudio(k)&&(k.EndsWith(":alpha",StringComparison.Ordinal)||k.EndsWith(":styleOpacity",StringComparison.Ordinal))).ToArray())studio.Remove(k);
   if(other.data.ContainsKey("theme")){options.Remove("AccentHex");options.Remove("BaseHex");}
  }
  foreach(string k in new[]{"icons","alpha"})if(other.data.ContainsKey(k))data[k=="icons"?"iconSize":"opacity"]=other.data[k];
  foreach(string k in appearanceKeys)if(other.data.ContainsKey(k))data[k]=other.data[k];
  foreach(var pair in other.options)if(!LocalOption(pair.Key)&&(pair.Value is int||pair.Value is bool||pair.Key.EndsWith("Hex")&&pair.Value is string))options[pair.Key]=pair.Value;
  foreach(var pair in other.studio)if(!LocalStudio(pair.Key)&&(pair.Value is int||pair.Value is bool))studio[pair.Key]=pair.Value;
 }
 internal string Zones{get{return SafeZones(Get(data,"zones"));}set{data["zones"]=SafeZones(value);}}
 internal const string Normal="Hub,Stats,PlayerCapsule,Weather|Add|TrayArrow,Language,Privacy,Network,Devices,Recycle,CalendarButton,DesktopIcons,Settings";
 internal static string SafeZones(string s){
  // Legacy layouts placed the three indicators separately. Keep the network anchor.
  if(s.Split(',','|').Contains("PowerBox"))
   s=String.Join("|",s.Split('|').Select(row=>String.Join(",",row.Split(',').Where(id=>id!="PowerBox"&&id!="Sound"))));
  // Retain every existing placement when adding the activity indicator.
  if(!s.Split(',','|').Contains("Privacy"))s=s.Replace("Network","Privacy,Network");
  string[] a=s.Split('|'),ids=Normal.Split(',','|');
  var tokens=s.Split(new[]{',','|'},StringSplitOptions.RemoveEmptyEntries);
  return a.Length==3&&tokens.Length==ids.Length&&ids.All(k=>tokens.Contains(k))?s:Normal;
 }
 internal void Move(string widget,int lane,int index){
  if(lane<0||lane>2||!Normal.Split(',','|').Contains(widget))return;
  var rows=Zones.Split('|').Select(s=>s.Split(',').Where(x=>x!=""&&x!=widget).ToList()).ToArray();
  rows[lane].Insert(Math.Max(0,Math.Min(index,rows[lane].Count)),widget);
  Zones=String.Join("|",rows.Select(r=>String.Join(",",r)));
 }
 const string Explorer="aura:file-explorer",Radeon="aura:radeon-software";
 internal static string Id(string path){
  string p=(path??"").Trim().Trim('"').Replace('/','\\').ToLowerInvariant();
  if(p.StartsWith(@"\\?\"))p=p.Substring(4);
  if(p.StartsWith("aura:squirrel:"))p=p.Substring("aura:squirrel:".Length);
  if(p.StartsWith("aura:")||p.StartsWith("sep:"))return p;
  if(p=="explorer"||p=="explorer.exe"||p.EndsWith(@"\explorer.exe")||
     Regex.IsMatch(p,@"^shell:appsfolder\\microsoft\.windows\.explorer($|[_!])"))return Explorer;
  if(Regex.IsMatch(p,@"^shell:appsfolder\\(?:advancedmicrodevicesinc(?:-\d+)?\.|amd\.)[^!]*radeonsoftware[^!]*!")||
     Regex.IsMatch(p,@"\\(?:amd|ati technologies|windowsapps\\advancedmicrodevicesinc(?:-\d+)?\.[^\\]*radeonsoftware[^\\]*)\\(?:[^\\]+\\)*(?:radeonsoftware(?:launcher)?|radeonsettings|amdsoftware|cnext|cncmd)\.exe$"))return Radeon;
  // Shell links exported by Windows sometimes have no filesystem target.
  if(p.EndsWith(".lnk")&&p.Contains(@"\user pinned\taskbar\")){
   string name=p.Substring(p.LastIndexOf('\\')+1);
   var voice=Regex.Match(name,@"^(discord(?: ?ptb| ?canary| ?development)?)(?: \(\d+\))?\.lnk$");
   if(voice.Success)return "aura:"+voice.Groups[1].Value.Replace(" ","");
   if(Regex.IsMatch(name,@"^(?:проводник(?: windows)?|file explorer|windows explorer|eksplorator plików|explorer)(?: \(\d+\))?\.lnk$"))return Explorer;
   if(Regex.IsMatch(name,@"^(?:amd (?:software|radeon software|radeon settings)|radeon software)\b")&&
      !Regex.IsMatch(name,@"ryzen|chipset|installer|install manager|bug report|cleanup|driver"))return Radeon;
  }
  var d=Regex.Match(p,@"(?:\\|com\.squirrel\.)(discord(?:ptb|canary|development)?)(?:\\(?:update|(?:(?:app|phoenix)-[\d.]+\\)?\1)\.exe|\.\1)$");
  if(d.Success)return "aura:"+d.Groups[1].Value;
  // Steam windows belong to its embedded browser, while pins point at steam.exe.
  p=Regex.Replace(p,@"\\bin\\cef\\(?:[^\\]+\\)*steamwebhelper\.exe$",@"\steam.exe");
  return Regex.Replace(p,@"\\(?:app|phoenix)-\d+(?:\.\d+)+\\",@"\");
 }
 internal static string LinkTarget(string target,string args){
  if(Id(target)==Explorer){
   var match=Regex.Match(args??"",@"^\s*""?(shell:appsfolder\\[\w.\-!]+)""?\s*$",RegexOptions.IgnoreCase);
   if(match.Success)return match.Groups[1].Value;
  }
  if(target!=null&&target.EndsWith(@"\Update.exe",StringComparison.OrdinalIgnoreCase)){
   var exe=Regex.Match(args??"",@"(?:^|\s)--processStart(?:AndWait)?(?:\s+|=)""?([\w. -]+\.exe)""?(?:\s|$)",RegexOptions.IgnoreCase);
   if(exe.Success&&exe.Groups[1].Value.IndexOf("..",StringComparison.Ordinal)<0)
    return target.Substring(0,target.LastIndexOf('\\')+1)+exe.Groups[1].Value;
  }
  return target;
 }
 // A shortcut without a readable target is matched to a window by its file name.
 internal static string ShortcutMatch(string windowId,IEnumerable<string> pinIds){
  if(!windowId.EndsWith(".exe"))return null;
  string name=windowId.Substring(windowId.LastIndexOf('\\')+1);
  name=name.Substring(0,name.Length-4);
  foreach(string pin in pinIds){
   if(!pin.EndsWith(".lnk"))continue;
   string label=pin.Substring(pin.LastIndexOf('\\')+1);
   if(Regex.Replace(label,@"(?: \(\d+\))?\.lnk$","")==name)return pin;
  }
  return null;
 }
 internal static string PinId(string launch,string target){
  string id=Id(target);
  if(id==""||id.EndsWith(".lnk"))return Id(launch);
  string label=Id(launch);
  if(label==Radeon&&(id==Explorer||id.EndsWith(@"\rsxruntime.exe")||id.EndsWith(@"\radeonsoftware.exe")))return Radeon;
  if(label==Explorer&&!id.EndsWith(".exe")&&!id.StartsWith("shell:"))return Explorer;
  return id;
 }
 internal static string WindowId(string path,string app,string cls,long handle,Func<string,bool> pinned){
  if(cls=="CabinetWClass"||cls=="ExploreWClass")return Explorer;
  string id=Id(path),package=String.IsNullOrEmpty(app)?"":Id(@"shell:AppsFolder\"+app);
  if(package==Explorer||package==Radeon)return package;
  if(id==Explorer||id==Radeon)return id;
  if(package!=""&&pinned(package))return package;
  if(id!=""&&!id.EndsWith(@"\applicationframehost.exe")&&id!="applicationframehost.exe"&&(package==""||pinned(id)))return id;
  return package!=""?package:"window:"+handle;
 }
 internal static IEnumerable<string> Order(IEnumerable<string> source,Dictionary<string,string> aliases){
  var seen=new HashSet<string>();
  foreach(string key in source){
   string id;if(!aliases.TryGetValue(key,out id))id=Id(key);
   if(seen.Add(id))yield return id;
  }
 }
 internal static Profile Load(){return LoadFrom(Home);}
 internal static Profile LoadFrom(string home){
  // Read only this build and older profiles. Prefer each build's backup
  // over older settings, then try the original unversioned files.
  for(int build=UpdatePackage.Build;build>=97;build--){
   string path=Path.Combine(home,build==97?"settings.json":"settings"+build+".json");
   foreach(string file in new[]{path,path+".bak"})
    if(File.Exists(file))try{return new Profile(File.ReadAllText(file));}catch{}
  }
  return new Profile("{}");
 }
 internal Profile(string text){
  data=Json.DeserializeObject(text) as Map;
  if(data==null||data.ContainsKey("options")&&!(data["options"] is Map)||data.ContainsKey("studio")&&!(data["studio"] is Map))
   throw new InvalidDataException("Профиль повреждён");
  options=Sub(data,"options");studio=Sub(data,"studio");
 }
 internal Profile Copy(){return new Profile(Json.Serialize(data));}
 internal void Save(){
  Directory.CreateDirectory(Home);
  string temp=FileName+".new";
  File.WriteAllText(temp,Json.Serialize(data));
  if(File.Exists(FileName))File.Replace(temp,FileName,FileName+".bak");else File.Move(temp,FileName);
 }
 // The outer button stays still. Reserve an inset for the stroke and for DPI rounding.
 internal static double MotionScale(double width,double height,double contentWidth,double contentHeight,
                                   double lift,double angle,double requested){
  if(width<=0||height<=0||contentWidth<=0||contentHeight<=0)return requested;
  double sine=Math.Abs(Math.Sin(angle*Math.PI/180));
  double x=(width-4)/(contentWidth+sine*contentHeight);
  double y=(height-4-2*Math.Abs(lift))/(contentHeight+sine*contentWidth);
  return Math.Min(requested,Math.Max(0,Math.Min(x,y)));
 }
 internal static bool IsNight(int hour){return hour>=22||hour<7;}
 internal static string DurationText(double seconds){
  if(Double.IsNaN(seconds)||Double.IsInfinity(seconds)||seconds<0)return "0:00";
  long t=(long)Math.Floor(Math.Min(seconds,Int32.MaxValue));
  return (t>=3600?t/3600+":"+(t/60%60).ToString("00"):(t/60).ToString())+":"+(t%60).ToString("00");
 }
 internal static double Fraction(double now,double start,double end){return end>start?Math.Max(0,Math.Min(1,(now-start)/(end-start))):0;}
 internal static int Threshold(Map s,string id){return Number(s,"alert:"+id,15,5,50);}
 internal static bool SafePin(string path){
  return !String.IsNullOrWhiteSpace(path)&&path.Length<1024&&
   (Regex.IsMatch(path,@"^shell:appsfolder\\[\w.\-!]+$",RegexOptions.IgnoreCase)||
    Regex.IsMatch(path,@"^[A-Za-z]:\\[^""\r\n]*\.(exe|lnk)$",RegexOptions.IgnoreCase));
 }
}
internal sealed class Timing {
 public double Average,Max;public int Count;
 public void Add(double ms){Count++;Average+=(ms-Average)/Math.Min(Count,30);Max=Math.Max(ms,Max);}
}

