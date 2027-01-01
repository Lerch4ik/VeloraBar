using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

internal sealed partial class Aura {
 // A view over the existing index, never a set of pins or directories on disk.
 // Avoid opening shell links on the UI thread. A package ID or file name can
 // still identify an app when Windows presents a localized display name.
 sealed class AppCategory {
  internal readonly string Name,Glyph,Color;
  readonly string[] aliases;
  AppCategory(string name,string glyph,string color,string words){
   Name=name;Glyph=glyph;Color=color;
   aliases=words.Split('|').Select(x=>" "+x+" ").ToArray();
  }
  static readonly AppCategory system=new AppCategory("Система","\uE713","#B1C2E8",
   "проводник|параметры|настройки|панель управления|диспетчер|администрирование|система|калькулятор|часы|безопасность|ножницы|экранная клавиатура|карты|settings|control panel|task manager|device manager|windows tools|administrative tools|windows security|calculator|windowscalculator|windowsalarms|clock|snipping tool|screensketch|regedit|windows store|windowsstore|microsoft store|защитник");
  static readonly AppCategory other=new AppCategory("Другие","\uE8B7","#BEC1D1","");
  static readonly AppCategory[] categories={
   new AppCategory("Браузеры","\uE774","#81C9FF",
    "браузер|браузеры|chrome|googlechrome|chromium|firefox|mozillafirefox|opera|vivaldi|brave|safari|tor browser|msedge|microsoft edge|microsoftedge|yandex browser|yandexbrowser|waterfox|librewolf|zen browser|arc browser|internet explorer"),
   new AppCategory("Общение","\uE8F2","#BDA8FF",
    "telegram|telegramdesktop|телеграм|discord|discordcanary|discordptb|whatsapp|whatsappdesktop|viber|skype|zoom|teams|msteams|slack|signal|messenger|vk|вайбер|скайп|почта|mail|outlook|outlookforwindows|thunderbird|chatgpt"),
   new AppCategory("Музыка и видео","\uE8D6","#FFA8BE",
    "музыка|яндексмузыка|медиаплеер|кино|видео|проигрыватель|диктофон|spotify|spotifymusic|vlc|aimp|foobar2000|winamp|media player|wmplayer|itunes|music|movies|youtube|netflix|zunemusic|zunevideo|audacity|soundcloud|deezer|кинопоиск"),
   new AppCategory("Фото и дизайн","\uE8B9","#FFBF95",
    "фото|фотографии|фоторедактор|photos|photoshop|illustrator|figma|inkscape|gimp|krita|blender|lightroom|premiere|after effects|davinci resolve|clipchamp|canva|paint|mspaint|камера|camera|windowscamera|coreldraw|autocad"),
   new AppCategory("Разработка","\uE943","#8DE2C5",
    "visual studio|visualstudio|vscode|код|notepad++|pycharm|intellij|webstorm|jetbrains|rider|android studio|sublime text|github|githubdesktop|git|gitlab|docker|node|python|idle|powershell|terminal|windowsterminal|командная строка|терминал|postman|eclipse|delphi"),
   new AppCategory("Документы и работа","\uE8A5","#FFCD82",
    "office|microsoft 365|word|winword|wordpad|excel|powerpoint|powerpnt|onenote|onenotem|publisher|access|visio|libreoffice|openoffice|onlyoffice|wps|acrobat|pdf|foxit|notion|todo|trello|календарь|заметки|блокнот|notepad|windowsnotepad|sticky notes|microsoftstickynotes|calendar|obsidian|evernote"),
   new AppCategory("Утилиты","\uE90F","#A1DBF3",
    "архиватор|7 zip|7zfm|winrar|winzip|onedrive|google drive|диск|dropbox|total commander|powertoys|anydesk|teamviewer|remote desktop|vpn|antivirus|антивирус|nvidia|radeon|amd|intel|geforce|obs|sharex|hwinfo|cpuz|gpu z"),
   system
  };
  static readonly Regex separators=new Regex(@"[^\p{L}\p{N}+]+");
  static AppCategory Lookup(string text){
   if(String.IsNullOrWhiteSpace(text))return null;
   string key=" "+separators.Replace(text.ToLowerInvariant()," ")+" ";
   foreach(var category in categories)
    foreach(string alias in category.aliases)
     if(key.IndexOf(alias,StringComparison.Ordinal)>=0)return category;
   return null;
  }
  internal static AppCategory For(Entry entry){
   if(entry.target==ExplorerTarget||WindowsTool.Find(entry.path)!=null)return system;
   string path=entry.path??"";
   return Lookup(entry.title)??Lookup(path.Substring(path.LastIndexOf('\\')+1))??other;
  }
  internal static int Order(AppCategory category){return category==other?categories.Length:Array.IndexOf(categories,category);}
 }

 static bool UseStartCategories(Profile profile,bool all,int homeSection,string query,bool choosing){
  return !choosing&&query.Length==0&&(all||homeSection==1)&&profile.On("SmartFolders",false);
 }

 void SmartDirectory(Panel host,IEnumerable<Entry> source,int columns,Dictionary<string,int> expanded,Action<Panel,Entry,bool> add){
  // StartApps has already deduplicated and sorted the input. Preserve that order
  // inside each group, and materialize app tiles only on first expansion.
  var groups=source.GroupBy(AppCategory.For).OrderBy(g=>AppCategory.Order(g.Key)).ToList();
  if(groups.Count==0){Label(host,indexing?"Загрузка приложений…":"Приложения не найдены",14);return;}
  foreach(var group in groups){
   var category=group.Key;
   var entries=group.ToList();
   var box=Child(host,new StackPanel{Margin=new Thickness(3,2,3,3)});
   var header=Child(box,new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(12,9,13,9),Margin=new Thickness(0)});
   AutomationProperties.SetName(header,category.Name+" · "+entries.Count);
   var row=new DockPanel();header.Content=row;
   var mark=Child(row,new Border{Background=Paint(category.Color,.13),Width=36,Height=36,CornerRadius=new CornerRadius(11),Margin=new Thickness(0,0,12,0)});
   var icon=Glyph(category.Glyph,17);icon.Foreground=Paint(category.Color);mark.Child=icon;
   var arrow=Child(row,Glyph("",11));DockPanel.SetDock(arrow,Dock.Right);arrow.Foreground=Paint("#D7D8EC");
   var count=Single(row,entries.Count.ToString(),13,true);count.Margin=new Thickness(8,0,14,0);
   DockPanel.SetDock(count,Dock.Right);count.Foreground=Paint(category.Color);
   var titles=Child(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
   Single(titles,category.Name,14,true);
   var sample=Single(titles,String.Join("  ·  ",entries.Take(3).Select(StartTitle)),12);
   sample.Foreground=Paint("#DADDED",.72);sample.Margin=new Thickness(0,2,0,0);
   var body=Child(box,new StackPanel{Margin=new Thickness(0,3,0,5)});
   var grid=Child(body,new UniformGrid{Columns=columns});
   int shown=0,limit;
   Button more=null;
   Action<int> append=total=>{
    int end=Math.Min(total,entries.Count);
    while(shown<end)add(grid,entries[shown++],true);
    more.Visibility=V(shown<entries.Count);
    expanded[category.Name]=shown;
   };
   more=ActionButton(body,"Показать ещё",()=>append(shown+24));
   Action<bool> toggle=open=>{
    header.Background=Paint(open?category.Color:"#FFFFFF",open?.11:.055);
    arrow.Text=open?"\uE70E":"\uE70D";
    body.Visibility=V(open);
    if(open)append(expanded.TryGetValue(category.Name,out limit)?limit:Math.Max(shown,24));
    else expanded.Remove(category.Name);
   };
   toggle(expanded.ContainsKey(category.Name));
   header.Click+=delegate{toggle(body.Visibility!=Visibility.Visible);};
  }
 }
}
