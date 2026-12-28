using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

internal sealed partial class Aura {
 void CheckSmartFolders(){
  Action<bool,string> check=(ok,message)=>{if(!ok)throw new InvalidDataException("Категории «Пуска» · "+message);};
  var config=new Profile("{}");
  check(!UseStartCategories(config,true,0,"",false),"выключены по умолчанию");
  config.options["SmartFolders"]=true;
  check(UseStartCategories(config,true,0,"",false)&&UseStartCategories(config,false,1,"",false)&&
   !UseStartCategories(config,true,1,"word",false)&&!UseStartCategories(config,true,0,"",true)&&
   !UseStartCategories(config,false,0,"",false),"полный список и домашний раздел, без поиска и выбора");
  var browser=new Entry{path=@"C:\Apps\Chrome.exe",title="Рабочий профиль",folder="Работа"};
  var apps=new List<Entry>{
   browser,new Entry{path=@"shell:AppsFolder\SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",title="Плейлист"},
   new Entry{path=@"C:\Apps\Telegram.lnk",title="Telegram Desktop"},
   new Entry{path=@"C:\Apps\Text.lnk",title="Microsoft Word"},
   new Entry{path=ExplorerExecutable,title="Мои файлы"},
   new Entry{path=@"C:\Apps\Unknown.lnk",title="Swordplay"}
  };
  check(apps.Select(x=>AppCategory.For(x).Name).SequenceEqual(new[]{"Браузеры","Музыка и видео","Общение","Документы и работа","Система","Другие"}),
   "ярлык, пакет, Проводник и целые слова");
  for(int i=0;i<25;i++)apps.Add(new Entry{path=@"C:\Apps\Firefox"+i+".lnk",title="Firefox "+i.ToString("00")});
  var host=new StackPanel();
  var expanded=new Dictionary<string,int>();
  var created=new List<Entry>();
  Action draw=()=>{
   host.Children.Clear();created.Clear();
   SmartDirectory(host,StartApps(apps,""),2,expanded,(parent,item,wide)=>{check(wide,"вид плитки");created.Add(item);});
  };
  draw();
  var group=(StackPanel)host.Children[0];
  var toggle=(Button)group.Children[0];
  Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(created.Count==0&&host.Children.Count==6&&AutomationProperties.GetName(toggle)=="Браузеры · 26","отложенное создание");
  click(toggle);check(created.Count==24,"первая страница");
  var grid=(StackPanel)group.Children[1];click((Button)grid.Children[1]);
  check(created.Count==26&&created.Contains(browser)&&browser.folder=="Работа","подгрузка и пользовательская папка");
  click(toggle);check(grid.Visibility==Visibility.Collapsed&&expanded.Count==0,"сворачивание");
  click(toggle);check(created.Count==26,"повторное открытие без дубликатов");
  draw();check(created.Count==26,"обновление каталога сохраняет раскрытую категорию");
  Console.WriteLine("PASS: optional Start categories, local labels and packages, lazy paging and preserved manual folders");
 }
}
