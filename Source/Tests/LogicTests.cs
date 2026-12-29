using System;
using System.Linq;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;
internal static class LogicTests {
 static void Check(bool good,string name){
  if(!good)throw new Exception("Test failed: "+name);
 }
 public static void Run(){
  PowerModeChecks.Run();
  var win=new WinGesture();
  foreach(int key in new[]{0x5B,0x5C}){
   Check(!win.Update(key,true,false)&&!win.Update(key,true,false)&&win.Update(key,false,false)&&!win.Update(key,false,false),"Win toggles once on release");
   Check(!win.Update(key,true,false)&&!win.Update(0x45,true,false)&&!win.Update(0x45,false,false)&&!win.Update(key,false,false),"preserve Win+E");
   Check(!win.Update(key,true,true)&&!win.Update(key,false,false),"preserve modified Win");
  }
  var p=new Profile(@"{""theme"":""Night"",""opacity"":0.82,""options"":{""SeeAdd"":false,""BarHeight"":64},""studio"":{""alert:A"":25,""main:Tray:alpha"":90},""pins"":[{""path"":""C:\\Windows\\explorer.exe""}]}");
  Check(AuraAudio.MatchesBluetooth("BTHENUM#DEV_AABBCCDDEEFF#","aabbccddeeff")&&
   !AuraAudio.MatchesBluetooth("BTHENUM#DEV_AABBCCDDEEFF#","AABBCCDDEE00")&&
   !AuraAudio.MatchesBluetooth("USB#AABBCCDDEEFF","AABBCCDDEEFF")&&
   !AuraAudio.MatchesBluetooth("BTH#000000000000","000000000000"),"Bluetooth adapter identity");
  Check(Aura.BatteryAddress("00:AB:cd:01:02:03")=="00abcd010203"&&Aura.BatteryAddress("invalid")==null&&
   Aura.BatteryAddress("000000000000")==null,"Bluetooth battery address");
  Check(Aura.BatteryKind(null,"VXE R1")=="mouse"&&Aura.BatteryKind(null,"GameSir")=="pad"&&
   Aura.BatteryKind(null,"Клавиатура")=="keyboard"&&Aura.BatteryKind(null,"Sound Buds")=="audio"&&
   Aura.BatteryKind("mouse","MX")=="mouse"&&Aura.BatteryKind(null,"Test")=="battery","battery categories");
  var landscape=new byte[120*80*4];
  Check(AuraRidge.Find(landscape,120,80,40)==null,"uniform background");
  for(int col=0;col<120;col++)
   for(int row=30+Math.Abs(col-60)/3;row<80;row++)
    for(int channel=0;channel<3;channel++)landscape[(row*120+col)*4+channel]=220;
  var contour=AuraRidge.Find(landscape,120,80,30,60);
  Check(contour!=null&&contour[60]==30&&Math.Abs(contour[15]-45)<=1,"mountain outline");
  var ridgeAnchor=AuraRidge.Find(landscape,120,80,34,60);
  Check(ridgeAnchor!=null&&ridgeAnchor[60]==34,"manual contour anchor");
  foreach(int pixels in new[]{1366,1920,2256,2560}){
   double ratio=pixels/1200.0;
   var box=AuraClockLayout.Pixels(-pixels,0,pixels,1080,120.4,245.9,360,200,ratio);
   Check(Math.Abs(box[1]-245.9*ratio)<=.5&&Math.Abs(box[0]+pixels-120.4*ratio)<=.5,"clock position");
  }
  Check(Aura.RecentWifi(TimeSpan.FromSeconds(10))&&!Aura.RecentWifi(TimeSpan.FromSeconds(31))&&!Aura.RecentWifi(TimeSpan.FromSeconds(-1)),"wifi report age");
  Check(AuraDepth.Position(15.237)==15.24&&AuraDepth.Position(-1)==0&&AuraDepth.Position(110)==100,"clock precision");
  int wheel=0;
  Check(Profile.WheelSteps(ref wheel,60)==0&&Profile.WheelSteps(ref wheel,60)==1&&Profile.WheelSteps(ref wheel,-240)==-2&&wheel==0,"wheel notches");
  Check(Profile.SafeZones(Profile.Normal.Replace("Network","Network,Sound,PowerBox"))==Profile.Normal,"legacy quick group");
  Check(Aura.MatchesShortcut(@"C:\Downloads\VELORABAR.exe",@"c:\downloads\VeloraBar.exe")&&!Aura.MatchesShortcut(@"C:\Games\VeloraBar.exe",@"C:\Downloads\VeloraBar.exe"),"shortcut identity");
  var timed=Lyrics.Parse("[offset:100]\n[00:02.30][00:09.2]Первая\n[00:03.005]Вторая\n[00:06.00]\n[00:68]Ошибка");
  Check(timed.Length==4&&Lyrics.Current(timed,2199)==-1&&Lyrics.Current(timed,2200)==0&&timed[1].Time==2905&&timed[2].Text==""&&timed[3].Time==9100,"LRC timing and repeated timestamps");
  Check(Lyrics.Current(timed,9500)==3&&Lyrics.Current(timed,3100)==1,"lyrics rewind");
  string songJson="[{\"trackName\":\"Song\",\"artistName\":\"Artist\",\"duration\":180,\"syncedLyrics\":\"[00:01.00]Test\"}]";
  Check(Lyrics.MatchSong(songJson,"song","ARTIST",180.4).Length==1&&Lyrics.MatchSong(songJson,"Song","Artist",200).Length==0&&Lyrics.MatchSong(songJson,"Song","Other",180).Length==0,"lyrics version matching");
  Check(AuraSystemBattery.HasBattery(2,1,100)&&AuraSystemBattery.HasBattery(2,8,42)&&AuraSystemBattery.HasBattery(8,4,0),"mobile battery on AC, charging, empty tablet");
  Check(!AuraSystemBattery.HasBattery(1,1,95)&&!AuraSystemBattery.HasBattery(2,128,100)&&!AuraSystemBattery.HasBattery(0,255,22)&&!AuraSystemBattery.HasBattery(2,1,255),"desktop UPS, missing and unknown battery");
  Check(ControllerBattery.Percent(315,500)==63&&ControllerBattery.Percent(0,500)==0&&ControllerBattery.Percent(500,500)==100,"controller capacity");
  Check(ControllerBattery.Percent(1,0)==null&&ControllerBattery.Percent(null,1)==null&&ControllerBattery.Percent(101,100)==null,"unknown controller capacity");
  Check(ControllerBattery.Level(1,3)==null&&ControllerBattery.Level(0,0)==null&&ControllerBattery.Level(2,2)=="Средний"&&ControllerBattery.Level(3,4)==null,"XInput level without fake percent");
  var pads=new List<ControllerBattery.Pad>{new ControllerBattery.Pad{Name="GameSir",Details="USB"}};
  var slots=new List<ControllerBattery.Pad>{new ControllerBattery.Pad{Level="Низкий",Details="XInput"}};
  Check(ControllerBattery.Merge(pads,slots).Single().Level=="Низкий"&&!pads[0].Percent.HasValue,"one wireless receiver");
  var xbox=new ControllerBattery.Pad{Name="Контроллер Xbox 360 для Windows",Percent=100};
  var hid=new ControllerBattery.Pad{Name="HID",Hardware="vid_0079&pid_0006"};
  var pair=new List<ControllerBattery.Pad>{hid,xbox};
  Check(ControllerBattery.Merge(pair,slots).Count==2&&xbox.Percent==null&&xbox.Level=="Низкий"&&hid.Level==null,"Xbox 360 plus second HID");
  Check(hid.Matches(@"HID\VID_0079&PID_0006&MI_00")&&!hid.Matches(@"HID\VID_045E&PID_028E"),"HID identity");
  var wired=new List<ControllerBattery.Pad>{new ControllerBattery.Pad{Wired=true}};
  xbox.Percent=100;
  ControllerBattery.Merge(pair,wired);
  Check(xbox.Wired&&xbox.Percent==null&&xbox.Level==null,"receiver emulating wired Xbox");
  hid.Percent=100;
  ControllerBattery.Merge(pair,slots);
  Check(hid.Percent==100,"unrelated full HID");
  const string receiver=@"hid\vid_3537&pid_1098&mi_02&col03\test";
  Check(AuraBatteryHid.GameSirInterface(receiver,0xff7a,1,65,65)&&
   !AuraBatteryHid.GameSirInterface(receiver,1,5,65,65)&&
   !AuraBatteryHid.GameSirInterface(receiver.Replace("1098","10c6"),0xff7a,1,65,65)&&
   !AuraBatteryHid.GameSirInterface(receiver,0xff7a,1,65,64),"GameSir receiver guard");
  var gameSirFrame=new byte[65];var gameSirReading=new AuraBatteryHid.Reading();
  gameSirFrame[1]=gameSirFrame[2]=1;
  Check(!AuraBatteryHid.DecodeGameSir(gameSirFrame,gameSirReading),"GameSir echo");
  Array.Copy(new byte[]{0,1,0xc1,0x77,0xab,0x55,3,1,0,0,0,0x28,0,0,0,0,0,4,2,0x16,0},gameSirFrame,21);
  Check(AuraBatteryHid.DecodeGameSir(gameSirFrame,gameSirReading)&&gameSirReading.Percent==22&&!gameSirReading.Charging,"GameSir 22 percent");
  gameSirFrame[19]=255;gameSirFrame[11]=0x31;
  Check(AuraBatteryHid.DecodeGameSir(gameSirFrame,gameSirReading)&&gameSirReading.Charging&&gameSirReading.Percent==null,"GameSir charge sentinel");
  string cable=receiver.Replace("1098","100F");
  Check(AuraBatteryHid.GameSirInterface(cable,0xff7a,1,65,65)&&
   !AuraBatteryHid.GameSirInterface(cable,1,5,65,65)&&!AuraBatteryHid.NovaCable(receiver)&&
   !AuraBatteryHid.NovaCable(cable.Replace("100F","100FF")),"Nova USB interface guard");
  var hostFrame=new byte[65];
  Array.Copy(new byte[]{0,0x24,1,5,0x52,0x7c},hostFrame,6);
  Check(AuraBatteryHid.DecodeGameSirHost(hostFrame,gameSirReading)&&gameSirReading.Percent==82&&
   gameSirReading.Charging,"USB host info after charge sentinel");
  hostFrame[5]++;
  Check(!AuraBatteryHid.DecodeGameSirHost(hostFrame,gameSirReading),"bad USB checksum");
  hostFrame[4]=101;hostFrame[5]=143;
  Check(!AuraBatteryHid.DecodeGameSirHost(hostFrame,gameSirReading),"USB invalid level");
  hostFrame[3]=4;hostFrame[4]=0x29;
  Check(!AuraBatteryHid.DecodeGameSirHost(hostFrame,gameSirReading)&&
   !AuraBatteryHid.DecodeGameSirHost(new byte[5],gameSirReading),"USB echo and short reply");
  var usbPad=new ControllerBattery.Pad{Hardware="VID_3537&PID_100F",Name="Xbox 360",Percent=100};
  ControllerBattery.Merge(new List<ControllerBattery.Pad>{usbPad},wired);
  Check(usbPad.Wired&&!usbPad.Percent.HasValue&&usbPad.Name.Contains("GameSir"),"synthetic wired 100");
  gameSirFrame[19]=101;
  Check(!AuraBatteryHid.DecodeGameSir(gameSirFrame,gameSirReading),"GameSir invalid");
  gameSirFrame[19]=0;gameSirFrame[0]=0xf4;
  Check(!AuraBatteryHid.DecodeGameSir(gameSirFrame,gameSirReading),"GameSir input frame");
  for(int threshold=5;threshold<=50;threshold++){
   Check(AuraSystemBattery.Low(threshold,threshold,false)&&!AuraSystemBattery.Low(threshold,threshold,true)&&!AuraSystemBattery.Low(threshold+1,threshold,false),"alert threshold and external power");
   Check(!AuraSystemBattery.Rearm(threshold+1,threshold)&&AuraSystemBattery.Rearm(threshold+2,threshold)&&!AuraSystemBattery.Rearm(0,threshold),"alert hysteresis");
  }
  var draft=p.Copy();draft.options["SeeAdd"]=true;
  Check(!p.On("SeeAdd")&&draft.On("SeeAdd")&&p.N("BarHeight",45,48,76)==64,"profile copy");
  Check(Profile.List(draft.data,"pins").Length==1,"pin migration");
  Check(Profile.Number(p.studio,"main:Tray:alpha",20,20,100)==90,"opacity");
  Check(Profile.Threshold(p.studio,"A")==25&&Profile.Threshold(p.studio,"B")==15,"thresholds");
  var oldLayout=Profile.Normal.Replace("Hub,Stats","Stats,Hub");
  Check(Profile.SafeZones(oldLayout.Replace("Privacy,",""))==oldLayout,"privacy layout migration");
  Check(Profile.SafeZones("|||")==Profile.Normal&&Profile.SafeZones("A||B")==Profile.Normal,"invalid zones");
  string[] names=Profile.Normal.Split(',','|');
  for(int n=0;n<150;n++){
   draft.Move(names[n%names.Length],n%3,n%8-1);
   Check(draft.Zones.Split('|').Length==3&&draft.Zones.Split(',','|').Where(x=>x!="").OrderBy(x=>x).SequenceEqual(names.OrderBy(x=>x)),"widget identity");
  }
  draft.Move("Weather",1,0);Check(draft.Zones.Split('|')[1].StartsWith("Weather")&&p.Zones==Profile.Normal,"draft isolation");
  IntPtr layoutA=new IntPtr(0x409),layoutB=new IntPtr(0x419);
  Check(AuraNative.NextLayout(new[]{layoutA,layoutB},layoutB)==layoutA,"cycle keyboard languages");
  Check(AuraNative.NextLayout(new[]{layoutA},layoutA)==IntPtr.Zero,"single keyboard language");
  Check(AuraNative.CanRetryLayout(true,true,false,layoutA,layoutA,layoutB),"accepted shortcut without a switch");
  Check(!AuraNative.CanRetryLayout(true,true,false,layoutA,layoutB,layoutB)&&
   !AuraNative.CanRetryLayout(false,true,false,layoutA,layoutA,layoutB)&&
   !AuraNative.CanRetryLayout(true,false,false,layoutA,layoutA,layoutB)&&
   !AuraNative.CanRetryLayout(true,true,true,layoutA,layoutA,layoutB),"no repeat or retargeting");
  var paint=new Profile(@"{""opacity"":0.66}");
  Check(paint.DefaultDensity==66&&paint.Density("main","Shell","",false)==.66,"legacy opacity");
  paint.studio["Browser"]=paint.studio["Desktop"]=paint.studio["Adaptive"]=true;
  foreach(string scene in new[]{"","Desktop","Browser"})foreach(bool bright in new[]{true,false}){
   double last=-1;
   for(int value=0;value<=100;value++){
    paint.studio["main:Center:alpha"]=value;
    double density=paint.Density("main","Center",scene,bright);
    Check(density>last&&density<=1&&(value!=0||density==0)&&(value!=100||density==1),"density strictly increasing");
    last=density;
   }
  }
  Check(paint.Density("main","Shell","",false)==.66&&paint.Density("second","Center","",false)==.66,"independent backgrounds");
  foreach(int skin in Enumerable.Range(0,6)){
   Check(Profile.SeparateBlocks(skin,false,false)==(skin!=0&&skin!=3),"independent blocks");
   Check(!Profile.SeparateBlocks(skin,true,false),"merged background");
  }
  Check(!Profile.SeparateBlocks(5,false,true),"maximized window style");
  Check(Profile.SuppliedByWindows("Language")&&Profile.SuppliedByWindows("Apps")&&Profile.SuppliedByWindows("TrayArrow")&&
   !Profile.SuppliedByWindows("Settings")&&!Profile.SuppliedByWindows("PlayerCapsule"),"avoid duplicating native controls");
  paint.data["WindowsPanel"]=true;
  Check(paint.Copy().WindowsPanel&&!paint.Appearance().WindowsPanel,"taskbar mode stays local");
  Console.WriteLine("PASS: keyboard language selection, retry guards, native widgets and 606 density values in 6 scene combinations");
  Check(AuraAudio.SessionKey(false,10,@"C:\Discord\Discord.exe")==AuraAudio.SessionKey(false,55,@"c:\discord\DISCORD.EXE"),"merge audio process paths");
  Check(AuraAudio.SessionKey(false,10,@"C:\a\discord.exe")!=AuraAudio.SessionKey(false,55,@"C:\b\discord.exe"),"different executables");
  Check(AuraAudio.SessionKey(false,10,"")!=AuraAudio.SessionKey(false,55,"")&&AuraAudio.SessionKey(true,2,"")=="system","unresolved sessions and system");
  Check(Profile.DurationText(0)=="0:00"&&Profile.DurationText(123.8)=="2:03"&&Profile.DurationText(3701)=="1:01:41"&&Profile.DurationText(double.NaN)=="0:00","music timing");
  Check(AuraShell.OverflowWidth(228,62,120,228,1920)==260&&AuraShell.OverflowWidth(182,48,96,182,1366)==208&&AuraShell.OverflowWidth(274,72,144,274,1920)==312,"tray partial last column");
  Check(AuraShell.OverflowWidth(228,62,120,262,1920)==262&&AuraShell.OverflowWidth(228,62,120,262,240)==228,"use XAML width within monitor");
  Check(AuraShell.OverflowWidth(210,62,120,210,1920)==210&&AuraShell.OverflowWidth(228,86,120,228,1920)==228&&AuraShell.OverflowWidth(260,60,120,260,1920)==260,"keep full columns and unknown grids");
  var laptopTray=AuraShell.OverflowBounds(260,62,1820,1000,0,0,1920,1080);
  Check(laptopTray.Right==1920&&laptopTray.Left==1660&&laptopTray.Bottom==1000,"reanchor expanded tray at right edge");
  Check(AuraShell.IconWidth(228,61,6,206,50,1920)==262&&AuraShell.IconWidth(262,61,6,206,50,1920)==262,"measured clipped fifth button and stable full width");
  Check(AuraShell.SingleRowWidth(228,61,120,1920)==261&&AuraShell.SingleRowWidth(228,62,120,1920)==262&&AuraShell.SingleRowWidth(212,62,120,1920)==212,"account for window border");
  Check(AuraShell.IconWidth(228,61,6,206,50,240)==228&&AuraShell.IconWidth(228,61,6,206,0,1920)==228,"invalid cell or insufficient space");
  var trayLayout=new AuraShell.OverflowLayout();
  Check(!trayLayout.Settled(208,88,0)&&!trayLayout.Settled(208,101,160)&&!trayLayout.Settled(208,101,260)&&trayLayout.Settled(208,101,360),"wait for tray animation");
  Check(AuraShell.OverflowHeight(208,101,96,101,800)==128&&AuraShell.OverflowHeight(260,126,120,126,800)==160&&AuraShell.OverflowHeight(312,152,144,152,800)==192,"clipped third row at 100/125/150 percent");
  Check(AuraShell.OverflowHeight(208,88,96,88,800)==88&&AuraShell.OverflowHeight(208,128,96,128,800)==128&&AuraShell.OverflowHeight(208,101,96,101,110)==101&&AuraShell.OverflowHeight(235,101,96,101,800)==101,"preserve full rows, constrained screens and unknown layouts");
  Check(AuraShell.OverflowHeight(235,110,96,134,800)==134,"child exceeds popup");
  var bounds=AuraShell.OverflowBounds(208,128,-30,-70,-1920,-1080,0,0);
  Check(bounds.Right==0&&bounds.Bottom==-70&&bounds.Top==-198,"secondary monitor above and left");
  Check(AuraShell.IsChevron("SystemTray.ChevronIconView","","")&&AuraShell.IsChevron("","HiddenIconsButton","")&&
   AuraShell.IsChevron("","","Меню скрытых значков")&&AuraShell.IsChevron("","","Show hidden icons (Win+B)"),"native chevron");
  Check(AuraShell.IsChevron("SystemTray.IconView","SystemTrayIcon","Меню скрытых значков")&&
   AuraShell.IsChevron("SystemTray.IconView","SystemTrayIcon","Hidden icons menu (Win+B)")&&
   AuraShell.IsChevron("Custom","SystemTrayChevronButton","")&&
   !AuraShell.IsChevron("SystemTray.IconView","SystemTrayIcon","Spotify")&&
   !AuraShell.IsChevron("SystemTray.IconView","AnotherApp","Меню скрытых значков"),"Windows 11 chevron wrapper");
  Check(!AuraShell.IsChevron("SystemTray.NotifyIconView","SystemTrayIcon","Show hidden icons")&&
   !AuraShell.IsChevron("","SystemTrayIcon","Spotify")&&!AuraShell.IsChevron("","ChevronOther","Search"),"non-tray controls");
  Console.WriteLine("PASS: audio session grouping, player time labels, stock chevron identity and non-target rejection");
  string localFile;int iconIndex;
  Check(AuraNative.LocalIcon(@"@C:\Windows\system32\shell32.dll,-154",out localFile,out iconIndex)&&iconIndex==-154&&localFile.EndsWith("shell32.dll"),"session icon resource");
  Check(AuraNative.LocalIcon("\"C:\\App\\test icon.ico\"",out localFile,out iconIndex)&&iconIndex==0,"session icon file");
  Check(!AuraNative.LocalIcon(@"\\server\share\a.dll",out localFile,out iconIndex)&&!AuraNative.LocalIcon("https://example.com/a.ico",out localFile,out iconIndex),"remote artwork rejected");
  Check(AuraUsage.UsePrivate(130,100,2,2)&&!AuraUsage.UsePrivate(-1,100,2,2)&&!AuraUsage.UsePrivate(100,100,1,2),"consistent RAM metric");
  Check(AuraUsage.CpuPercent(2,1,8)==25&&AuraUsage.CpuPercent(8,1,8)==100&&AuraUsage.CpuPercent(0,1,8)==0&&AuraUsage.CpuPercent(1,0,8)==-1,"normalized CPU");
  Check(WeatherData.Coordinates(new Map{{"latitude","-33,5"},{"longitude",151.2}})=="latitude=-33.5&longitude=151.2","localized coordinates");
  Check(WeatherData.Coordinates(new Map{{"latitude","NaN"},{"longitude",0}})==""&&WeatherData.Coordinates(new Map{{"lat",10},{"lon",-181}})=="","invalid coordinates");
  var sample=WeatherData.Parse(new Map{{"current",new Map{{"temperature_2m",-1.5}}}});
  Check(sample!=null&&sample.Temperature=="-2°C","partial current conditions");
  Check(WeatherData.Parse(new Map{{"current",new Map{{"temperature_2m",null}}}})==null,"no invented temperature");
  var forecast=WeatherData.Parse(new Profile(@"{""current"":{""temperature_2m"":0,""is_day"":0,""weather_code"":71,""relative_humidity_2m"":0},""daily"":{""time"":[""2026-02-01"",""2026-02-02"",""2026-02-03""],""temperature_2m_min"":[-7,1,2],""temperature_2m_max"":[0,0,2],""weather_code"":[95]}}").data);
  Check(forecast.Night&&forecast.Condition==WeatherData.Sky.Snow&&forecast.Humidity=="0%"&&forecast.Feels==null,"night and partial metrics");
  Check(forecast.Days.Count==2&&forecast.Days[0].Condition==WeatherData.Sky.Storm&&forecast.Days[1].Condition==WeatherData.Sky.Unknown,"invalid range and short weather code array");
  var hours=WeatherData.Parse(new Profile(@"{""current"":{""temperature_2m"":0,""time"":""2026-01-01T22:15""},""hourly"":{""time"":[""2026-01-01T22:00"",""2026-01-01T23:00"",""2026-01-02T00:00""],""temperature_2m"":[1,2,3],""is_day"":[0,0,0]}}").data);
  Check(hours.Hours.Count==2&&hours.Hours[0].Night&&hours.Hours[1].Time.Day==2,"city time across midnight");
  var backup=WeatherData.Parse(new Map{{"current_weather",new Map{{"temperature",0},{"windspeed",15}}}});
  Check(backup!=null&&backup.Temperature=="0°C"&&backup.Wind=="15 км/ч","simple weather endpoint");
  Console.WriteLine("PASS: audio icon resources, CPU normalization, memory counter selection, localized, partial and missing weather");
  Check(WeatherData.MetUrl("latitude=-33.51321&longitude=151.2503").EndsWith("lat=-33.51&lon=151.25"),"city precision");
  Check(WeatherData.Failure(new WeatherHttpError(429)).Contains("429")&&
   WeatherData.Failure(new Exception("",new System.Net.WebException("",System.Net.WebExceptionStatus.NameResolutionFailure))).Contains("DNS"),"weather errors");
  var at=new DateTime(2026,1,1,12,0,0,DateTimeKind.Utc);
  var met=new Profile(@"{""properties"":{""timeseries"":[{""time"":""2026-01-01T12:00:00Z"",""data"":{""instant"":{""details"":{""air_temperature"":0,""wind_speed"":5}}}}]}}");
  var reading=WeatherData.ParseMet(met.data,at);
  Check(reading!=null&&reading.Temperature=="0°C"&&reading.Wind=="18 км/ч"&&WeatherData.ParseMet(met.data,at.AddHours(5))==null,"MET units and stale data");
  Console.WriteLine("PASS: alternate source coordinates, DNS vs HTTP diagnostics, MET units and stale conditions");
  var hourly=WeatherData.ParseMet(new Profile(@"{""properties"":{""timeseries"":[{""time"":""2026-01-01T12:00:00Z"",""data"":{""instant"":{""details"":{""air_temperature"":0}},""next_1_hours"":{""summary"":{""symbol_code"":""partlycloudy_night""}}}},{""time"":""2026-01-01T15:00:00Z"",""data"":{""instant"":{""details"":{""air_temperature"":5}},""next_1_hours"":{""summary"":{""symbol_code"":""rainshowersandthunder_day""}}}}]}}").data,at);
  Check(hourly.Days.Count==1&&hourly.Days[0].High==5,"MET daily forecast");
  Check(hourly.Night&&hourly.Condition==WeatherData.Sky.Partly&&hourly.Hours.Count==1&&hourly.Hours[0].Condition==WeatherData.Sky.Storm,"MET hourly conditions");
  var cfg=new Profile("{}");
  foreach(int skin in Enumerable.Range(0,6)){
   cfg.options["Skin"]=skin;
   Check(cfg.Widget(true,"Devices")&&cfg.Widget(false,"Devices"),"battery visible by default");
   foreach(bool main in new[]{true,false})foreach(var name in names.Concat(new[]{"Start","Apps"})){
    string key=Profile.WidgetKey(main,name);
    foreach(bool value in new[]{false,true}){
     cfg.options[key]=value;
     Check(cfg.Widget(main,name)==(value||(main&&name=="Settings")),"widget "+key+" "+skin);
    }
    cfg.options.Remove(key);
   }
  }
  cfg.options["Skin"]=3;cfg.options["SeeMedia"]=true;
  Check(cfg.PlayerVisible(true,true)&&!cfg.PlayerVisible(true,false)&&!cfg.PlayerVisible(false,true),"compact player visibility and independence");
  cfg.options["SeeWeather"]=false;
  Check(cfg.PlayerVisible(true,false),"player when weather is off");
  cfg.data["location"]=new Map{{"label","city"}};cfg.data["pins"]=new object[]{"local"};
  cfg.studio["App"]="example";cfg.studio["alert:mouse"]=24;
  cfg.options["City"]="city";cfg.studio["main:Quick:alpha"]=61;cfg.data["theme"]="Rose";cfg.options["HoverWait"]=740;
  var exported=cfg.Appearance().Copy();
  Check(!exported.data.ContainsKey("location")&&!exported.data.ContainsKey("pins")&&!exported.options.ContainsKey("City")&&!exported.studio.ContainsKey("App")&&!exported.studio.ContainsKey("alert:mouse"),"profile privacy");
  var loaded=new Profile("{}");loaded.studio["App"]="test";loaded.ApplyAppearance(exported);
  Check(Profile.Get(loaded.studio,"App")=="test"&&Profile.Get(loaded.data,"theme")=="Rose"&&loaded.N("HoverWait",300,100,1200)==740&&Profile.Number(loaded.studio,"main:Quick:alpha",20,20,100)==61,"settings export/import");
  loaded.ApplyAppearance(new Profile(@"{""alpha"":0.72,""icons"":28}"));
  Check(Profile.Number(loaded.data,"iconSize",25,20,30)==28&&Convert.ToDouble(loaded.data["opacity"])==.72,"legacy style");
  foreach(int left in new[]{-2560,0,1920})foreach(int dpi in new[]{96,120,144,168,192,240}){
   int width=244*dpi/96,pad=6*dpi/96,right=left+1920;
   foreach(int x in new[]{left-1,left+959,right-1}){
    int pos=AuraDesk.Fit(x-width/2,width,left+pad,right-pad);
    Check(pos>=left+pad&&pos+width<=right-pad,"popup clamped on monitor");
   }
   int center=left+960;
   int anchored=AuraDesk.Fit(center-width/2,width,left+pad,right-pad);
   Check(anchored+width/2==center&&AuraDesk.Intersects(anchored,680,width,168,left+620,130,left+1320,930),"Start overlap stays centered");
  }
  Console.WriteLine("PASS: 6 styles, 17 widgets, both monitor scopes, profile round trip, privacy, preview edges and anchored Start overlap at 6 scales");
  Check(Profile.Id(@"C:\Windows\Explorer.exe")==Profile.Id("explorer.exe"),"Explorer");
  Check(Profile.Id(@"D:\Discord\Update.exe")==Profile.Id(@"D:\Discord\app-1.0.17\discord.exe"),"Discord");
  foreach(double dpi in new[]{1,1.25,1.5,1.75,2,2.5}){
   foreach(double width in new[]{28d,36,40,72,80})foreach(double height in new[]{36d,40}){
    foreach(double angle in new[]{0d,-3,-9})foreach(double lift in new[]{0d,-2,-5}){
     double w=Math.Ceiling((width-6)*dpi)/dpi,h=Math.Ceiling(22*dpi)/dpi;
     double f=Profile.MotionScale(width,height,w,h,lift,angle,1.24);
     double rad=angle*Math.PI/180,cos=Math.Cos(rad),sin=Math.Abs(Math.Sin(rad));
     Check(f>0&&f<=1.24&&(w*cos+h*sin)*f<=width-3.999&&
      (h*cos+w*sin)*f+2*Math.Abs(lift)<=height-3.999,"hover stroke clearance");
    }
   }
   Check(AuraDesk.Intersects(-1050,940,244,160,-1400,350,-500,1150),"negative screen overlap");
   Check(!AuraDesk.Intersects(800,700,244,160,0,0,800,1080),"touching edge");
   Check(AuraDesk.Intersects(799,700,244,160,0,0,800,1080),"one pixel overlap");
  }
  Console.WriteLine("PASS: button clearance during zoom, lift and tilt at 6 scales and Start overlap geometry");
  int cases=0;
  foreach(int bottom in new[]{-120,0,1080,1440,2520})
  foreach(int dpi in new[]{96,120,144,168,192,240})
  foreach(int gap in new[]{0,8,32})foreach(int offset in new[]{0,2,48,72,160}){
   int size=(int)Math.Round((64+gap)*dpi/96d),cap=(int)Math.Round(20*dpi/96d);
   int shell=bottom-offset;
   int edge=AuraDesk.PanelTop(bottom,shell,size,true);
   Check(edge-cap+size+cap==bottom,"secondary actual bottom");
   Check(AuraDesk.PanelTop(bottom,shell,size,false)+size==shell,"retain visible Windows taskbar");
   foreach(int reserve in new[]{2,size}){
    int top=AuraShell.ReserveTop(bottom,shell,reserve,true);
    Check(top==bottom-Math.Max(reserve,offset+1),"avoid doubled work area");
    Check(AuraShell.ReserveTop(bottom,shell,reserve,false)==shell-reserve,"widgets above Windows");
    cases++;
   }
  }
  Check(AuraDesk.Intersects(-200,200,40,50,-161,249,0,400)&&
   !AuraDesk.Intersects(-200,200,40,50,-160,249,0,400),"partial Start overlap");
  Console.WriteLine("PASS: "+cases+" monitor edge cases at 100-250% scale, stacked screens, hidden/native bars, bottom gaps and auto-hide");
  string pinRoot=@"C:\Test\User Pinned\TaskBar\";
  string explorer=@"C:\Windows\Explorer.exe",amd=@"C:\Program Files\AMD\CNext\CNext\RadeonSoftware.exe";
  string amdLink=pinRoot+"AMD Software.lnk",folderLink=pinRoot+"File Explorer.lnk";
  string package="AdvancedMicroDevicesInc-2.AMDRadeonSoftware_abc!App";
  var pins=new[]{folderLink,amdLink,explorer,amd,pinRoot+"Проводник (2).lnk",pinRoot+"AMD Software Adrenalin Edition.lnk"};
  var ids=pins.Select(path=>Profile.PinId(path,path)).Distinct().ToList();
  Check(ids.SequenceEqual(new[]{"aura:file-explorer","aura:radeon-software"}),"collapse imported pins");
  Check(Profile.Id(@"shell:AppsFolder\Microsoft.Windows.Explorer_abc!App")==ids[0]&&Profile.Id("explorer")==ids[0],"Explorer aliases");
  Check(Profile.WindowId("","","CabinetWClass",12,ids.Contains)==ids[0]&&Profile.WindowId(explorer,"","ExploreWClass",15,ids.Contains)==ids[0],"Explorer windows on two monitors");
  Check(Profile.WindowId(amd,"","",13,ids.Contains)==ids[1]&&Profile.WindowId("",package,"",14,ids.Contains)==ids[1],"AMD exe and package");
  Check(Profile.Id(@"C:\Program Files\AMD\CNext\CNext\RadeonSoftwareLauncher.exe")==ids[1],"AMD launcher");
  Check(Profile.Id(@"C:\Program Files\WindowsApps\AdvancedMicroDevicesInc-2.AMDRadeonSoftware_abc\CNext\RadeonSoftware.exe")==ids[1],"AMD package folder");
  Check(Profile.Id(@"C:\AMD\RyzenMaster\RyzenMaster.exe")!=ids[1]&&Profile.Id(pinRoot+"AMD Software Installer.lnk")!=ids[1]&&Profile.Id(@"D:\Games\cnext.exe")!=ids[1],"unrelated applications");
  var order=new[]{explorer,amdLink,"sep:A","other","sep:B",folderLink,amd,"explorer"};
  var aliases=new Dictionary<string,string>{{folderLink,ids[0]},{amdLink,ids[1]}};
  var ordered=Profile.Order(order,aliases).ToList();
  Check(ordered.SequenceEqual(new[]{ids[0],ids[1],"sep:a","other","sep:b"})&&Profile.Order(ordered,aliases).SequenceEqual(ordered),"stable divider order");
  string custom=Profile.LinkTarget(explorer,@"""shell:AppsFolder\Test.App_123!App""");
  Check(Profile.PinId(pinRoot+"Other.lnk",custom)=="shell:appsfolder\\test.app_123!app","package launched by Explorer");
  Check(Profile.WindowId("","Test.App_123!App","",22,ids.Contains)==Profile.Id(custom),"package with unknown path");
  Check(Profile.WindowId("","","",23,ids.Contains)!=Profile.WindowId("","","",24,ids.Contains),"unknown windows kept separate");
  Check(Profile.Id(Profile.LinkTarget(@"D:\Client\Update.exe",@"--processStart ""Client.exe"""))==Profile.Id(@"D:\Client\app-1.0.17\Client.exe"),"versioned application");
  Check(Profile.Id(@"D:\Steam\bin\cef\cef.win64\steamwebhelper.exe")==Profile.Id(@"D:\Steam\steam.exe"),"Steam helper");
  Check(Profile.ShortcutMatch(@"d:\apps\tool.exe",new[]{@"c:\pins\tool (2).lnk"})==@"c:\pins\tool (2).lnk"&&
   Profile.ShortcutMatch(@"d:\apps\other.exe",new[]{@"c:\pins\tool.lnk"})==null,"unresolved shortcut");
  Check(Profile.Id(@"D:\Discord\phoenix-2.0.101989\Discord.exe")==Profile.Id(@"D:\Discord\Discord.exe"),"Discord phoenix folder");
  Check(Profile.Id(pinRoot+"Discord PTB.lnk")!=Profile.Id(@"D:\Discord\Update.exe"),"Discord variants");
  Check(AuraShell.IsTaskbarClass("Shell_TrayWnd")&&AuraShell.IsTaskbarClass("Shell_SecondaryTrayWnd")&&!AuraShell.IsTaskbarClass("TopLevelWindowForOverflowXamlIsland")&&!AuraShell.IsTaskbarClass("NotifyIconOverflowWindow")&&!AuraShell.IsTaskbarClass("Windows.UI.Core.CoreWindow"),"tray popup and Start excluded");
  Console.WriteLine("PASS: Explorer, Radeon, package and launcher aliases, divider order, taskbar classes and tray exclusions");
  Check(Profile.SafePin(@"D:\My App\Game.exe")&&!Profile.SafePin(@"\\remote\bad.exe")&&!Profile.SafePin("file.bat"),"shortcut validation");
  Check(!Profile.IsNight(21)&&Profile.IsNight(22)&&Profile.IsNight(6)&&!Profile.IsNight(7),"night boundaries");
  Check(Profile.Fraction(30,10,110)==.2&&Profile.Fraction(-1,0,10)==0&&Profile.Fraction(120,1,1)==0&&Profile.Fraction(215,0,100)==1,"timeline");
  Check(AuraNative.DiscordThumbCommand(3,"Mic")!=0&&AuraNative.DiscordThumbCommand(3,"Camera")==0,"voice controls");
  Check(AuraDesk.MapAxis(10,0,1920,500,-1920,1920)==-1910,"negative display origin");
  Check(AuraDesk.CoversMonitor(0,0,1920,1080,0,0,1920,1080)&&!AuraDesk.CoversMonitor(0,0,1920,1032,0,0,1920,1080),"monitor coverage");
  Check(AuraDesk.ShiftedClient(0,-62,1920,1080,0,0,1920,1080)==62&&
        AuraDesk.ShiftedClient(-2560,-430,2560,1440,-2560,-340,2560,1440)==90,
        "shifted full-size game on primary or negative-origin monitor");
  Check(AuraDesk.ShiftedClient(0,0,1920,1018,0,0,1920,1080)<0&&
        AuraDesk.ShiftedClient(0,-62,1920,1018,0,0,1920,1080)<0&&
        AuraDesk.ShiftedClient(0,62,1920,1080,0,0,1920,1080)<0&&
        AuraDesk.ShiftedClient(-20,-62,1920,1080,0,0,1920,1080)<0&&
        AuraDesk.ShiftedClient(0,-480,1920,1080,0,0,1920,1080)<0,
        "ordinary, resized, translated and spanning windows are not shifted games");
  var t=new Timing();t.Add(2);t.Add(6);Check(t.Count==2&&t.Average==4&&t.Max==6,"diagnostics");
  Console.WriteLine("PASS: profile, pin identity, zones, scenarios, audio timeline, monitors and timing");
 }
}
