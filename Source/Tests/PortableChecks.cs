using System;
using System.IO;
using System.Linq;
using System.Text;
using IPersistFile=System.Runtime.InteropServices.ComTypes.IPersistFile;

internal sealed partial class Aura {
 void CheckPortableLinks(){
  string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"velora-links-"+Guid.NewGuid().ToString("N"))).FullName;
  try{
   Func<string,string> folder=name=>Directory.CreateDirectory(Path.Combine(root,name)).FullName;
   Func<string,string> exe=name=>{
    string path=Path.Combine(folder(name),"VeloraBar.exe");
    File.WriteAllText(path,"");return path;
   };
   string source=exe("Старая сборка"),target=exe("Обновление"),installed=exe("Installed"),other=exe("Другая копия");
   string programs=folder("Programs"),desktop=folder("Рабочий стол"),downloads=folder("Загрузки");
   string icon=Path.Combine(Environment.SystemDirectory,"shell32.dll");
   const string arguments="-Demo \"проверка аргументов\"";
   Action<string,string,string,string> create=(file,path,work,image)=>{
    var link=(IStartLink)(object)new ShellLinkObject();
    try{
     link.SetPath(path);link.SetWorkingDirectory(work);link.SetArguments(arguments);link.SetIconLocation(image,3);
     ((IPersistFile)link).Save(file,true);
    }finally{ReleaseStartObject(link);}
   };
   Action<string,string,string> verify=(file,work,image)=>{
    string args;
    if(!MatchesShortcut(ReadLinkTarget(file,out args),target)||args!=arguments)
     throw new InvalidDataException("Путь или аргументы ярлыка "+file);
    var link=(IStartLink)(object)new ShellLinkObject();
    try{
     ((IPersistFile)link).Load(file,0);
     var text=new StringBuilder(2048);int index;
     link.GetIconLocation(text,text.Capacity,out index);
     if(!String.Equals(Environment.ExpandEnvironmentVariables(text.ToString()),image,StringComparison.OrdinalIgnoreCase)||index!=3)
      throw new InvalidDataException("Значок ярлыка "+file);
     text.Clear();link.GetWorkingDirectory(text,text.Capacity);
     if(!String.Equals(text.ToString(),work,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("Рабочая папка ярлыка "+file);
    }finally{ReleaseStartObject(link);}
   };
   string main=Path.Combine(programs,"VeloraBar.lnk"),copy=Path.Combine(programs,"VeloraBar (Portable).lnk");
   string custom=Path.Combine(desktop,"Мой запуск.lnk"),old=Path.Combine(downloads,"Версия ZIP.lnk");
   create(main,installed,programs,icon);create(copy,other,programs,icon);
   var before=File.ReadAllBytes(main);var second=File.ReadAllBytes(copy);
   create(custom,source,desktop,icon);create(old,source,Path.GetDirectoryName(source),source);
   for(int i=0;i<2;i++)UpdatePortableLinks(source,target,programs,desktop,downloads);
   string unused;
   if(!before.SequenceEqual(File.ReadAllBytes(main))||!second.SequenceEqual(File.ReadAllBytes(copy))||
      Directory.GetFiles(programs,"*.lnk").Length!=3||
      !MatchesShortcut(ReadLinkTarget(Path.Combine(programs,"VeloraBar (Portable 2).lnk"),out unused),target))
    throw new InvalidDataException("Конфликт ярлыков установленной и переносных копий");
   verify(custom,desktop,icon);verify(old,Path.GetDirectoryName(target),target);
   string legacy=folder("До обновления"),existing=Path.Combine(legacy,"VeloraBar.lnk");
   create(existing,source,desktop,icon);
   UpdatePortableLinks(source,target,legacy);
   verify(existing,desktop,icon);
   if(Directory.GetFiles(legacy,"*.lnk").Length!=1)throw new InvalidDataException("Дублирование старого ярлыка");
   Console.WriteLine("PASS: portable updates preserve installed and unrelated links, custom icons, working folders and Unicode arguments");
  }finally{Directory.Delete(root,true);}
 }
}
