using System;
using System.IO;

internal sealed partial class Aura {
 void CheckProfileRoundTrip(){
  var cfg=new Profile("{}");
  foreach(string key in new[]{"Economy","WindowSnap","ExtraScreens","ExtHideNative","MirrorClock","PlayerWheel","WheelVolume","GameMode"})
   cfg.options[key]=false;
  cfg.options["CenterTrim"]=-3;cfg.options["DiscordButtons"]=3;
  cfg.studio["QuietGame"]=false;cfg.studio["Info"]=true;cfg.studio["alert:device:alpha"]=20;
  string local=Profile.Json.Serialize(cfg.data);

  cfg.options["Skin"]=2;cfg.options["SeeWeather"]=false;cfg.options["ExtWeather"]=true;
  cfg.options["BaseHex"]="#010203";cfg.options["AccentHex"]="#405060";
  cfg.studio["main:Quick:alpha"]=11;cfg.studio["main:Center:radius"]=24;
  const string second=@"\\.\DISPLAY2";
  cfg.studio[second+":Tray:alpha"]=57;cfg.studio[second+":hue"]=4;
  cfg.Move("Weather",1,0);
  string layout=cfg.Zones;
  var exported=cfg.Appearance().Copy();
  if(exported.options.Count!=5||exported.studio.Count!=4)throw new InvalidDataException("Экспорт общих настроек вместе с оформлением");
  cfg.ResetAppearance();
  if(Profile.Json.Serialize(cfg.data)!=local)throw new InvalidDataException("Сброс оформления изменил общие настройки");

  // Old exports could include preferences specific to the other computer.
  exported.options["Economy"]=true;exported.options["CenterTrim"]=6;exported.studio["QuietGame"]=true;
  cfg.ApplyAppearance(exported);
  cfg=cfg.Copy();
  if(cfg.N("Skin",1,0,5)!=2||cfg.Widget(true,"Weather")||!cfg.Widget(false,"Weather")||cfg.Zones!=layout||
     cfg.Density("main","Quick","",false)!=.11||cfg.Density(second,"Tray","",false)!=.57||
     Profile.Get(cfg.options,"BaseHex")!="#010203"||Profile.Get(cfg.options,"AccentHex")!="#405060")
   throw new InvalidDataException("Восстановление оформления и виджетов двух экранов");

  cfg.ApplyAppearance(new Profile(@"{""theme"":""Ocean"",""alpha"":0.72,""studio"":{""main:Quick:alpha"":18}}"));
  if(cfg.DefaultDensity!=72||cfg.Density("main","Quick","",false)!=.18||cfg.Density(second,"Tray","",false)!=.72||
     Profile.Number(cfg.studio,"main:Center:radius",0,0,32)!=24||Profile.Number(cfg.studio,second+":hue",0,0,5)!=4||
     cfg.options.ContainsKey("BaseHex")||cfg.options.ContainsKey("AccentHex")||
     Profile.ThemeSurface(Profile.Get(cfg.data,"theme"))!="#10232E")
   throw new InvalidDataException("Прозрачность и цвета старого оформления перекрыты прежними настройками");
  cfg.RestoreDensity("main");
  cfg=cfg.Copy();
  if(cfg.Density("main","Quick","",false)!=.6||cfg.Density(second,"Tray","",false)!=.72)
   throw new InvalidDataException("Сброс прозрачности выбранного монитора");
  cfg.ApplyAppearance(new Profile(@"{""opacity"":0.67}"));
  if(cfg.Density("main","Center","",false)!=.67)throw new InvalidDataException("Повторный импорт прозрачности");
  string style=Profile.Json.Serialize(cfg.data);
  foreach(string invalid in new[]{@"{""appearanceVersion"":2}",@"{""appearanceVersion"":1,""opacity"":""?""}",@"{""appearanceVersion"":1,""studio"":[]}"}){
   bool rejected=false;
   try{cfg.ApplyAppearance(new Profile(invalid));}catch(InvalidDataException){rejected=true;}
   if(!rejected||Profile.Json.Serialize(cfg.data)!=style)throw new InvalidDataException("Ошибочный импорт изменил оформление");
  }
  cfg.ResetAppearance();
  if(Profile.Json.Serialize(cfg.data)!=local)throw new InvalidDataException("Импорт оформления изменил общие настройки");
  Console.WriteLine("PASS: appearance round trip across two screens, legacy overrides, local preferences and invalid imports");
 }
}
