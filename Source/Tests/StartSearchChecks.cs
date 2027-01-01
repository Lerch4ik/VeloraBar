using System;
using System.IO;
using System.Linq;

internal sealed partial class Aura {
 static void CheckStartSearch(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · поиск · "+name);};
  Func<string,Entry> app=name=>new Entry{title=name,path=@"C:\Search\"+name+".lnk"};
  var steam=app("Steam");
  var editor=app("Блокнот");
  var chrome=app("Google Chrome");
  var telegram=app("Telegram Desktop");
  var apps=new[]{steam,editor,chrome,telegram};
  foreach(string query in new[]{"Steam","team","ыеуфь","ЫЕУ","ыеeam","stean","stem","steeam","staem","ыефуь"})
   check(StartApps(apps,query).SequenceEqual(new[]{steam}),query);
  foreach(string query in new[]{",kjryjn","<KJRYJN","блокнто"})
   check(StartApps(apps,query).SequenceEqual(new[]{editor}),query);
  check(StartApps(apps,"chorme").Single()==chrome&&StartApps(apps,"telagramm").Single()==telegram,
   "перестановка во втором слове и две опечатки в длинном слове");
  check(!StartApps(apps,"sxe").Any()&&!StartApps(apps,"stxxm").Any()&&!StartApps(apps,new string('x',100)).Any(),
   "короткие, слишком далёкие и длинные запросы");

  var ordered=new[]{steam,app("ыеуфь"),app("Steam Tools"),app("A Steam"),app("Asteam"),app("Stean")};
  check(StartApps(ordered.Reverse(),"steam").SequenceEqual(ordered)&&StartApps(ordered,"ыеуфь").First()==ordered[1],
   "точное совпадение, раскладка, начало, слово, подстрока, опечатка");
  var other=app("Steam");
  other.path=@"D:\Steam.lnk";
  check(StartApps(new[]{other,steam},"steam").SequenceEqual(new[]{steam,other}),"стабильный порядок одинаковых названий");

  var renamed=app("Z Games");
  steam.target=renamed.target=StartTarget(@"C:\Games\Steam.exe","");
  var missing=app("Steam Offline");missing.missing=true;
  check(StartApps(new[]{renamed,steam,missing},"ыеуфь").SequenceEqual(new[]{renamed}),"переименованный ярлык без дублей");
  check(StartApps(new[]{renamed,steam,app("Steam Tools")},"staem").First()==renamed,
   "исправленное имя целиком важнее начала названия другой программы");
  var files=app("Мои файлы");
  var explorer=app("File Explorer");
  files.target=explorer.target=ExplorerTarget;
  foreach(string query in new[]{"ghjdjlybr","провдник","учздщкук","file explroer"})
   check(StartApps(new[]{files,explorer},query).SequenceEqual(new[]{files}),"Проводник · "+query);
  var index=new StartIndex();
  WindowsTool.Index(index);
  var manager=WindowsTool.Find(Path.Combine(Environment.SystemDirectory,"devmgmt.msc"));
  check(manager!=null&&index.files.ContainsKey(manager.FilePath),"наличие Диспетчера устройств");
  var device=index.files[manager.FilePath];
  foreach(string query in new[]{"Диспетчер устройств","диспетчер устр","Device Manager","devmgmt","DEVMGMT.MSC","lbcgtnxth ecnhjqcnd"})
   check(StartApps(index.apps,query).FirstOrDefault()==device,query);
  foreach(var path in index.checkedPaths){
   var tool=WindowsTool.Find(path);
   check(index.files.ContainsKey(path)==(File.Exists(path)&&(tool.Host==null||File.Exists(tool.Host))),path);
  }
  foreach(var item in index.apps){
   var tool=WindowsTool.Find(item.path);
   check(StartApps(index.apps,Path.GetFileName(item.path)).FirstOrDefault()==item,item.title);
   var pin=SavedStartPin(StoreEntry(item));
   check(pin!=null&&SameApp(item,pin)&&pin.title==item.title&&AppCategory.For(pin).Name=="Система","закрепление "+item.title);
   if(tool.Host==null)continue;
   var admin=AdminCommand(item);
   check(admin!=null&&admin.FileName==tool.Host&&admin.Arguments=="\""+item.path+"\""&&admin.Verb=="runas","запуск "+item.title);
   var link=app("Другой ярлык");
   link.target=StartTarget(tool.Host,tool.Arguments);
   check(link.target==item.target&&StartApps(new[]{link,item},Path.GetFileName(item.path)).Single()==link,"дубль "+item.title);
   check(StartTarget(tool.Host,tool.Arguments+" /a")!=item.target,"дополнительные аргументы");
  }
  check(!StartPath(@"D:\Search\devmgmt.msc")&&!StartPath(@"D:\Search\appwiz.cpl")&&
   !StartPath(Path.Combine(Environment.SystemDirectory,"unknown-tool.msc"))&&!Profile.SafePin(device.path),"только системные пути");
  Console.WriteLine("PASS: Windows tool search, aliases, pins and launch commands, installed: "+index.apps.Count);
  Console.WriteLine("PASS: Start search, RU/EN layouts, typos, ranking and shortcut aliases");
 }
}
