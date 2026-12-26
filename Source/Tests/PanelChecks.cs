using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 void CheckSettingsCommit(){
  var original=p;
  var before=draft.Copy();
  try{
   p=p.Copy();
   draft.options["ClockSeconds"]=true;
   var save=Inspect<Button>(settings).Single(x=>x.ToolTip as string=="Сохранить без закрытия окна (Ctrl + S)");
   save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   draft.options["ClockSeconds"]=false;
   if(!settings.IsVisible||ReferenceEquals(p,draft)||!p.On("ClockSeconds",false)||C.On("ClockSeconds",true))
    throw new InvalidDataException("Сохранение настроек и независимость черновика");
  }finally{p=original;draft=before;}
 }
 void CheckPanelProfile(){
  string previous=@"C:\Downloads\VeloraBar.exe",current=@"C:\Portable\Новая\VeloraBar.exe",installed=@"C:\Installed\VeloraBar.exe";
  var cfg=new Profile("{}");
  cfg.data["launcherFolders"]=new[]{"Игры"};
  cfg.data["launcherPins"]=new[]{new Map{{"path",previous},{"folder","Игры"},{"fileId","old"}}};
  cfg.data["launcherOrder"]=new[]{"F:Игры","A:"+previous.ToUpperInvariant()};
  cfg.data["pins"]=new[]{new Map{{"path",previous}},new Map{{"path",installed}}};
  cfg.data["layoutOrder"]=new[]{Profile.Id(previous),"sep:one",Profile.Id(installed)};
  cfg.data["location"]=new Map{{"label","private"}};
  cfg.data["WeatherProvider"]=2;
  cfg.options["RecentApps"]=false;cfg.options["StartSync"]=false;
  cfg.studio["Folders"]="Игры";cfg.studio["alert:controller"]=16;
  string retained=Profile.Json.Serialize(cfg.data);
  var defaults=cfg.Appearance().Copy();
  cfg.data["theme"]="Rose";cfg.options["Skin"]=5;cfg.studio["main:Quick:alpha"]=51;
  var style=cfg.Appearance().Copy();
  if(style.data.ContainsKey("launcherPins")||style.data.ContainsKey("WeatherProvider")||style.options.ContainsKey("RecentApps")||
     style.studio.ContainsKey("Folders")||style.studio.ContainsKey("alert:controller"))
   throw new InvalidDataException("Экспорт личных настроек");
  cfg.ResetAppearance();
  if(Profile.Json.Serialize(cfg.data)!=retained)throw new InvalidDataException("Сброс оформления изменил профиль");
  cfg.ApplyAppearance(style);
  cfg.ApplyAppearance(new Profile(@"{""theme"":""Ocean"",""options"":{""StartSync"":true}}"));
  if(cfg.N("Skin",1,0,5)!=5||cfg.On("StartSync")||Profile.Get(cfg.data,"theme")!="Ocean")
   throw new InvalidDataException("Частичный импорт оформления");
  cfg.ApplyAppearance(defaults);
  if(Profile.Json.Serialize(cfg.data)!=retained)throw new InvalidDataException("Возврат к исходному оформлению");
  if(!MigratePortablePins(cfg,previous.ToUpperInvariant(),current)||MigratePortablePins(cfg,previous,current))
   throw new InvalidDataException("Повторный перенос версии");
  var start=Profile.List(cfg.data,"launcherPins").Cast<Map>().Single();
  if(Profile.Get(start,"folder")!="Игры"||Profile.Get(start,"path")!=current||start.ContainsKey("fileId")||
     Profile.Get(start,"target")!=DirectStartTarget(current)||
     !Profile.List(cfg.data,"launcherOrder").SequenceEqual(new[]{"F:Игры","A:"+current.ToUpperInvariant()})||
     !Profile.List(cfg.data,"layoutOrder").SequenceEqual(new[]{Profile.Id(current),"sep:one",Profile.Id(installed)})||
     !Profile.List(cfg.data,"pins").Cast<Map>().Select(x=>Profile.Get(x,"path")).SequenceEqual(new[]{current,installed}))
   throw new InvalidDataException("Обновление закреплений переносной версии");
  var pending=cfg.Copy();
  cfg.data["pins"]=new[]{new Map{{"path",current},{"folder","Личное"}}};
  cfg.data["layoutOrder"]=new[]{"sep:two",Profile.Id(current)};
  importedPins.Add(new Map{{"path",current}});
  importedPins.Add(new Map{{"path",ExplorerExecutable}});
  MergeTaskbarPins(cfg,pending);
  importedPins.Clear();
  var result=Profile.List(pending.data,"pins").Cast<Map>().ToArray();
  if(result.Length!=2||Profile.Get(result[0],"folder")!="Личное"||Profile.Get(result[1],"path")!=ExplorerExecutable||
     !Profile.List(pending.data,"layoutOrder").SequenceEqual(new[]{"sep:two",Profile.Id(current)}))
   throw new InvalidDataException("Параллельное редактирование панели и импорт");
  CheckRecentArguments();
  CheckProfileRecovery();
  Console.WriteLine("PASS: profile backups, appearance reset, imports during editing, direct portable pins and separate recent launches");
 }
 void CheckProfileRecovery(){
  string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
  try{
   var current=Path.Combine(dir,Path.GetFileName(Profile.FileName));
   var prior=Path.Combine(dir,"settings"+(UpdatePackage.Build-1)+".json");
   File.WriteAllText(Path.Combine(dir,"settings.json"),@"{""theme"":""Legacy""}");
   File.WriteAllText(Path.Combine(dir,"settings"+(UpdatePackage.Build+1)+".json"),@"{""theme"":""Future""}");
   if(Profile.Get(Profile.LoadFrom(dir).data,"theme")!="Legacy")throw new InvalidDataException("Старая версия профиля");
   File.WriteAllText(prior,@"{""theme"":""Old""}");
   File.WriteAllText(current,"{");
   if(Profile.Get(Profile.LoadFrom(dir).data,"theme")!="Old")throw new InvalidDataException("Перенос настроек после обновления");
   File.WriteAllText(current+".bak",@"{""theme"":""Backup""}");
   if(Profile.Get(Profile.LoadFrom(dir).data,"theme")!="Backup")throw new InvalidDataException("Резервная копия профиля");
   File.WriteAllText(current,@"{""theme"":""New""}");
   if(Profile.Get(Profile.LoadFrom(dir).data,"theme")!="New")throw new InvalidDataException("Актуальная версия профиля");
  }finally{Directory.Delete(dir,true);}
 }
 void CheckRecentArguments(){
  var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
  var prior=launchIndex;
  var loaded=recentLoaded;
  var history=recentApps.ToArray();
  string a=Path.Combine(root.FullName,"one.lnk"),b=Path.Combine(root.FullName,"two.lnk");
  try{
   launchIndex=new StartIndex();
   foreach(string path in new[]{a,b}){
    File.WriteAllText(path,"");
    paths[path]=Exe;
    launchIndex.Add(new Entry{path=path,target=StartTarget(Exe,"--profile "+Path.GetFileName(path))},true);
   }
   ClearRecent();
   RememberApp(a);RememberApp(b);RememberApp(Exe);
   if(!recentApps.SequenceEqual(new[]{b,a}))throw new InvalidDataException("Разные профили в недавно открытых приложениях");
  }finally{
   launchIndex=prior;recentLoaded=loaded;recentApps.Clear();recentApps.AddRange(history);
   paths.Remove(a);paths.Remove(b);root.Delete(true);
  }
 }
}
