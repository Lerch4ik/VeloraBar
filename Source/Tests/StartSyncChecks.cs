using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 static void CheckVirtualExplorer(string root,Entry appId,Action<bool,string> check){
  // Some Windows Server installations omit the desktop AppsFolder entry.
  // Where it exists, persist its real shell item, without opening Explorer.
  IntPtr item=IntPtr.Zero;
  try{
   uint attributes;
   if(SHParseDisplayName(appId.path,IntPtr.Zero,out item,0,out attributes)!=0||item==IntPtr.Zero)return;
   var link=(IStartLink)(object)new ShellLinkObject();
   string file=Path.Combine(root,"Explorer namespace.lnk");
   try{
    link.SetIDList(item);
    ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(file,true);
   }finally{ReleaseStartObject(link);}
   var pin=ReadStartFile(file);
   check(pin!=null&&SameApp(pin,appId),"виртуальный ярлык Проводника из AppsFolder");
   Console.WriteLine("PASS: native Windows Explorer AppsFolder shortcut");
  }finally{if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);}
 }
 void CheckStartAliases(string root,Action<bool,string> check){
  Func<string,string,string,Entry> link=(name,exe,args)=>{
   string file=Path.Combine(root,name+".lnk");
   var shell=(IStartLink)(object)new ShellLinkObject();
   try{
    shell.SetPath(exe);shell.SetArguments(args);shell.SetWorkingDirectory(root);
    ((System.Runtime.InteropServices.ComTypes.IPersistFile)shell).Save(file,true);
   }finally{ReleaseStartObject(shell);}
   return ReadStartFile(file);
  };
  var exePin=new Entry{path=ExplorerExecutable,title="explorer"};
  var shortcut=link("File Explorer",ExplorerExecutable,"");
  var appId=new Entry{path=@"shell:AppsFolder\Microsoft.Windows.Explorer",title="File Explorer"};
  var packaged=new Entry{path=@"shell:AppsFolder\Microsoft.Windows.Explorer_cw5n1h2txyewy!App",title="Проводник"};
  var custom=link("Мои файлы",ExplorerExecutable,"");
  CheckVirtualExplorer(root,appId,check);
  var aliases=new[]{exePin,shortcut,appId,packaged,custom};
  check(aliases.All(x=>SameApp(x,exePin))&&StartTitle(custom)=="Мои файлы","ярлык и имена Проводника");
  foreach(string query in new[]{"","проводник","explorer","FILE EXPLORER","Мои файлы"})
   check(StartTitle(StartApps(aliases,query).Single())=="Проводник","один результат поиска "+query);
  var folder=link("Документы",ExplorerExecutable,@"C:\Documents");
  var selection=link("Выделить",ExplorerExecutable,@"/select,C:\Documents\a.txt");
  var application=new Entry{path=@"shell:AppsFolder\Vendor.App_123!Main",title="Игры"};
  var activation=link("Издатель",ExplorerExecutable,"\""+application.path+"\"");
  var game=new Entry{path=@"D:\Games\explorer.exe",title="explorer"};
  const string appShell=@"shell:::{4234D49B-0245-4DF3-B780-3893943456E1}\Vendor.App_123!Main";
  check(StartTarget(ExplorerExecutable,appShell)==application.target&&StartTarget(ExplorerExecutable,appShell+" -s")!=application.target,"путь AppsFolder в оболочке");
  check(AppParsingPath(@"::{20D04FE0-3AEA-1069-A2D8-08002B30309D}")=="","виртуальная папка не является приложением");
  check(StartTarget(ExplorerExecutable,"Microsoft.Windows.Explorer")!=ExplorerTarget,"параметр с именем папки не является AppID");
  check(SameApp(activation,application)&&!SameApp(activation,exePin),"запуск другого приложения через Explorer");
  check(StartApps(new[]{exePin,folder,selection,activation,application,game},"").Count()==5,"папка, /select, пакет и одноимённая игра");
  check(!SameApp(new Entry{path=@"D:\Games\app-1.0\game.exe"},new Entry{path=@"D:\Games\app-2.0\game.exe"}),"разные версии игры");
  var client=Path.Combine(Environment.SystemDirectory,"notepad.exe");
  var one=link("Блокнот",client,"");
  var two=link("Редактор",client,"");
  var profile=link("Профиль",client,"--profile=Game");
  var second=link("Другой профиль",client,"--profile=game");
  var admin=AdminCommand(profile);
  check(admin!=null&&admin.UseShellExecute&&admin.Verb=="runas"&&admin.Arguments=="--profile=Game"&&
   String.Equals(admin.FileName,client,StringComparison.OrdinalIgnoreCase)&&String.Equals(admin.WorkingDirectory,root,StringComparison.OrdinalIgnoreCase),
   "запуск от имени администратора с параметрами ярлыка");
  check(AdminCommand(activation)==null&&AdminCommand(application)==null&&AdminCommand(new Entry{path=client,missing=true})==null&&
   AdminCommand(new Entry{path=@"C:\Фото.jpg"})==null&&AdminCommand(new Entry{path=@"C:\Игра.url"})==null,
   "повышение прав доступно только для программ");
  check(StartApps(new[]{one,two,profile,second},"").Count()==3&&StartApps(new[]{one,two},"Редактор").Single()==one,"ярлыки одной программы и разные аргументы");
  check(RunningPin(new List<Entry>{folder},new List<Entry>(),Profile.Id(ExplorerExecutable),ExplorerExecutable,"explorer",x=>Profile.Id(ExplorerExecutable)).path==ExplorerExecutable,"окно Проводника не берёт путь папки");

  // This is the old profile format. No target on the EXE, a Windows-owned
  // shortcut and a local AppsFolder pin. No export or manual refresh required.
  var host=new Aura{checking=true,demo=true,p=new Profile("{}"),launchIndex=new StartIndex()};
  host.p.options["StartSync"]=false;
  host.launchIndex.Add(ReadStartFile(ExplorerExecutable),false);
  host.launchIndex.Add(shortcut,true);
  host.launchIndex.Add(appId,false);
  host.launchIndex.Add(folder,true);
  host.launchIndex.Add(one,true);
  host.p.data["launcherPins"]=new[]{
   new Map{{"path",exePin.path},{"name",exePin.title}},
   StoreEntry(one),new Map{{"path",shortcut.path},{"name","File Explorer"},{"windowsPin",shortcut.path}},
   StoreEntry(folder),new Map{{"path",appId.path},{"name",appId.title},{"folder","Windows"}}};
  var pins=SavedStart(host.p.Copy());
  var folders=new List<string>{"Windows"};
  var order=new List<string>{LaunchKey(exePin),LaunchKey(one),"F:Windows",LaunchKey(shortcut),LaunchKey(folder),LaunchKey(appId)};
  SyncOrder(order,pins,folders);
  check(host.ReconcileStart(pins,order,folders)&&pins.Count==3&&pins.Single(x=>SameApp(x,exePin)).folder=="Windows","устранение дублей в старом профиле");
  check(order.SequenceEqual(new[]{LaunchKey(one),"F:Windows",LaunchKey(folder),LaunchKey(appId)}),"расположение соседних плиток");
  pins=SavedStart(host.p.Copy());
  check(pins.Count==3&&!host.ReconcileStart(pins,order,folders),"перезапуск без новых дублей и повторной записи");
  check(File.Exists(shortcut.path)&&File.Exists(folder.path),"оригиналы ярлыков сохранены");
  host.recentApps.AddRange(new[]{appId.path,exePin.path,shortcut.path,folder.path});
  var recent=host.RecentTiles(pins);
  check(recent.Count==2&&recent[0].path==appId.path&&recent[1].path==folder.path&&host.recentApps.Count==2,"история независимо от закреплений");
  // Before the scan, the old hash still points to Explorer. The user has
  // since changed the shortcut to launch a different program.
  host.launchIndex=null;
  var stale=one.CopyPin();stale.target=exePin.target;
  var cold=new List<Entry>{exePin.CopyPin(),stale};
  var coldOrder=cold.Select(LaunchKey).ToList();
  host.StoreStart(cold,coldOrder,new List<string>());
  check(host.VisibleStartPins(cold).Count==1&&SavedStart(host.p.Copy()).Count==2,"сначала сверить старый ярлык");
  host.launchIndex=new StartIndex();
  host.launchIndex.Add(one,true);host.launchIndex.Add(ReadStartFile(ExplorerExecutable),false);
  host.ReconcileStart(cold,coldOrder,new List<string>());
  check(host.VisibleStartPins(cold).Count==2&&cold[1].target==one.target,"изменённый до запуска ярлык сохранён");
  var manual=exePin.CopyPin();
  var imported=shortcut.CopyPin();imported.windowsPin=shortcut.path;
  pins=new List<Entry>{imported,one,manual};
  order=pins.Select(LaunchKey).ToList();
  check(CollapseStartPins(pins,order)&&pins.SequenceEqual(new[]{one,manual})&&order[1]==LaunchKey(manual),"приоритет ручной позиции");
  manual.folder="Windows";manual.missing=true;
  pins.Add(imported);order.Add(LaunchKey(imported));
  check(CollapseStartPins(pins,order)&&manual.path==shortcut.path&&manual.folder=="Windows"&&!manual.missing&&manual.windowsPin=="","восстановление отсутствующего закрепления");
  var layout=new WindowsLayout();
  var fromId=appId.CopyPin();fromId.windowsPin="id:Microsoft.Windows.Explorer";
  layout.pins.AddRange(new[]{fromId,imported});
  var cfg=new Profile("{}");
  order.Clear();pins.Clear();
  check(MergeWindowsPins(cfg,pins,order,layout,null)&&pins.Count==1,"первый экспорт двух вариантов");
  layout.pins.Reverse();
  check(!MergeWindowsPins(cfg,pins,order,layout,null)&&pins.Count==1&&pins[0].path==appId.path,"повторный импорт в другом порядке");
  AssignFolder(pins,shortcut,"Windows");
  MergeWindowsPins(cfg,pins,order,layout,null);
  check(pins.Count==1&&pins[0].folder=="Windows"&&pins[0].windowsPin=="","перемещение через другой ярлык");
  pins.Clear();order.Clear();
  layout.pins.Clear();
  var alt=packaged.CopyPin();alt.windowsPin="id:Microsoft.Windows.Explorer_cw5n1h2txyewy!App";
  layout.pins.Add(alt);
  MergeWindowsPins(cfg,pins,order,layout,null);
  check(pins.Count==0,"локально откреплённое не возвращается под новым именем");
  MergeWindowsPins(cfg,pins,order,new WindowsLayout(),null);
  MergeWindowsPins(cfg,pins,order,layout,null);
  check(pins.Count==1,"новое закрепление после открепления в Windows");
  Console.WriteLine("PASS: Explorer EXE, shell IDs, Unicode shortcuts, pin migration, order, local ownership, reimport, search, recents and distinct arguments");
 }
 void CheckStartSync(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · "+name);};
  var root=Path.Combine(Path.GetTempPath(),"velora-start-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   string first=Path.Combine(root,"Игра.lnk");
   string folder=Directory.CreateDirectory(Path.Combine(root,"Игры")).FullName;
   string other=Path.Combine(folder,"Игра.lnk");
   string renamed=Path.Combine(folder,"Новое имя.lnk");
   Action<string,string> shortcut=(file,arguments)=>{
    var link=(IStartLink)(object)new ShellLinkObject();
    try{
     link.SetPath(Path.Combine(Environment.SystemDirectory,"notepad.exe"));
     link.SetArguments(arguments);
     ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(file,true);
    }finally{ReleaseStartObject(link);}
   };
   shortcut(first,"-game 123");shortcut(other,"-game 456");
   var before=new StartIndex();
   ScanStartFolder(before,root,true,true,null);
   check(before.apps.Count==2&&!SameApp(before.files[first],before.files[other]),"разные игры с одним названием");
   check(before.files[first].fileId!=""&&before.files[first].target!="","идентификатор файла");
   var cfg=new Profile("{}");
   var pins=new List<Entry>();
   var folders=new List<string>{"Мои игры"};
   var order=new List<string>();
   cfg.data["pins"]=new[]{new Map{{"path",first},{"folder",folders[0]},{"name","Игра"}}};
   cfg.data["layoutOrder"]=new[]{"sep:one",Profile.Id(first)};
   SyncTaskLinks(cfg,null,before);
   cfg=cfg.Copy();
   AssignFolder(pins,before.files[first],folders[0]);
   AssignFolder(pins,before.files[other],"");
   SyncOrder(order,pins,folders);
   var pin=pins.Single(x=>x.path==first);
   int pos=order.IndexOf(LaunchKey(pin));
   cfg.data["launcherPins"]=pins.Select(StoreEntry).ToArray();
   pins=SavedStart(cfg.Copy());pin=pins.Single(x=>x.path==first);
   indexDirty=false;
   WatchStartFolder(root,true,false);
   try{
    File.Move(first,renamed);
    var timer=System.Diagnostics.Stopwatch.StartNew();
    while(!indexDirty&&timer.ElapsedMilliseconds<2500){
     System.Threading.Thread.Sleep(15);
     ui.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
    }
    check(indexDirty,"уведомление Проводника");
   }finally{StopStartObservers();}
   var after=new StartIndex();ScanStartFolder(after,root,true,true,before);
   var taskPin=Profile.List(cfg.data,"pins").Cast<Map>().Single();
   check(SyncTaskLinks(cfg,null,after)&&Profile.Get(taskPin,"path")==renamed&&
    Profile.Get(taskPin,"name")=="Новое имя"&&Profile.Get(taskPin,"folder")==folders[0]&&
    Profile.List(cfg.data,"layoutOrder").SequenceEqual(new[]{"sep:one",Profile.Id(renamed)}),"переименование ярлыка на панели");
   check(!SyncTaskLinks(cfg,after,after),"стабильность ярлыка панели");
   check(RefreshStartEntry(pin,after,order)&&pin.title=="Новое имя"&&pin.path==renamed&&
    pin.folder==folders[0]&&order[pos]==LaunchKey(pin),"перенос и переименование после перезапуска");
   check(!RefreshStartEntry(pin,after,order),"повторная синхронизация");
   string replacement=Path.Combine(root,"Обновление.lnk");
   shortcut(replacement,"-game 123");
   File.Delete(renamed);
   var updated=new StartIndex();ScanStartFolder(updated,root,true,true,null);
   check(!SyncTaskLinks(cfg,after,updated)&&Profile.Get(taskPin,"path")==renamed,"чужой ярлык с тем же EXE");
   check(RefreshStartEntry(pin,updated,order)&&pin.path==replacement,"новый ярлык того же приложения");
   var ambiguous=new StartIndex();
   ambiguous.Add(before.files[first],true);
   ambiguous.Add(updated.files[replacement],true);
   check(ambiguous.Match(new Entry{path=renamed,target=pin.target})==null,"неоднозначный ярлык");
   var missing=new StartIndex();missing.checkedPaths.Add(pin.path);
   check(RefreshStartEntry(pin,missing,order)&&pin.missing&&pin.folder==folders[0],"удалённый ярлык");
   check(RefreshStartEntry(pin,updated,order)&&!pin.missing&&order[pos]==LaunchKey(pin),"возврат после переустановки");
   string game=Path.Combine(root,"Steam.url");
   File.WriteAllText(game,"[InternetShortcut]\r\nURL=steam://rungameid/100");
   check(ReadStartFile(game).title=="Steam"&&GameAddress(game)=="steam://rungameid/100","Steam");
   File.WriteAllText(game,"[InternetShortcut]\r\nURL=file:///test.exe");
   check(ReadStartFile(game)==null&&!GameLink(@"\\server\bad.url"),"отказ от посторонних URL");
   string json=Profile.Json.Serialize(new{pinnedList=new object[]{new{desktopAppLink=other},new{desktopAppLink=replacement},new{packagedAppId="Vendor.App_123!App"}}});
   var layout=ReadWindowsLayout(json,id=>new Entry{path=@"shell:AppsFolder\"+id,title="Приложение"});
   check(layout.complete&&layout.pins.Count==3,"чтение экспорта");
   pins.Clear();order.Clear();
   MergeWindowsPins(cfg,pins,order,layout,updated);SyncOrder(order,pins,folders);
   check(pins.Count==3&&pins[0].path==other&&pins[1].path==replacement,"импорт без потери одноимённых приложений");
   var legacy=new Profile("{}");
   legacy.data["windowsStartSeen"]=layout.pins.Select(x=>x.path.ToLowerInvariant()).ToArray();
   var hidden=new List<Entry>();
   MergeWindowsPins(legacy,hidden,new List<string>(),layout,updated);
   check(hidden.Count==0,"локальное открепление в старой версии");
   layout.pins.Reverse();layout.pins[0].title="Обновлено";
   MergeWindowsPins(cfg,pins,order,layout,updated);SyncOrder(order,pins,folders);
   check(pins[0].title=="Обновлено"&&pins[2].path==other,"порядок Windows и имя приложения");
   check(!MergeWindowsPins(cfg,pins,order,layout,updated),"без повторного импорта");
   AssignFolder(pins,pins[1],folders[0]);
   pins.RemoveAt(2);
   MergeWindowsPins(cfg,pins,order,layout,updated);
   check(pins.Count==2,"локальное открепление");
   var partial=ReadWindowsLayout("{\"pinnedList\":[{\"desktopAppId\":\"unknown\"}]}",id=>null);
   MergeWindowsPins(cfg,pins,order,partial,updated);
   check(!partial.complete&&pins.Count==2,"неполный экспорт");
   MergeWindowsPins(cfg,pins,order,new WindowsLayout(),updated);
   check(pins.Count==1&&pins[0].folder==folders[0],"открепление Windows сохраняет личную папку");
   MergeWindowsPins(cfg,pins,order,layout,updated);
   check(pins.Count==3&&pins.Count(x=>x.folder==folders[0])==1,"повторное закрепление Windows");
   CheckStartAliases(root,check);
  }finally{
   Directory.Delete(root,true);
  }
 }
}
