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
  Console.WriteLine("PASS: Start search, RU/EN layouts, typos, ranking and shortcut aliases");
 }
}
