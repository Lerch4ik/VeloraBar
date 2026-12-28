using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 static void CheckStartDocuments(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Пуск · файлы · "+name);};
  foreach(var ext in new[]{"TXT","md","pdf","docx","xlsx","pptx","odt","jpg","mp3","mp4"}){
   string path=@"D:\Моя папка\План 1."+ext;
   check(StartDocument(path)&&!StartPath(path)&&!Profile.SafePin(path)&&!AvailableRecent(path),ext);
  }
  foreach(var path in new[]{null,"","note.txt",@"C:note.txt",@"\note.txt",@"\\server\share\note.txt",
    @"\\?\C:\note.txt","file:///C:/note.txt","https://example.com/note.pdf",@"shell:AppsFolder\note.txt",
    @"C:\..\note.txt",@"C:\$Recycle.Bin\note.txt",@"C:\NUL.txt",@"C:\note.exe:stream.txt",
    "C:\\note\r\n.txt","C:\\tool.exe\" \"note.txt",@"C:\note.txt.",@"C:\note.txt.exe",@"C:\note.lnk",
    @"C:\note.url",@"C:\note.cmd",@"C:\note.ps1",@"C:\note.bat",@"C:\note.vbs",@"C:\note.js",@"C:\note.hta"})
   check(!StartDocument(path)&&ReadStartDocument(path)==null,"отклонён путь "+path);

  string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"velora-doc-"+Guid.NewGuid().ToString("N"))).FullName;
  try{
   string path=Path.Combine(root,"Запись 1.txt");
   string other=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"Копии")).FullName,Path.GetFileName(path));
   File.WriteAllText(path,"1");File.WriteAllText(other,"2");
   var pin=ReadStartDocument(path);
   check(pin!=null&&pin.title==Path.GetFileName(path)&&pin.target==""&&ReadStartFile(path)==null,"отдельная плитка с расширением");
   check(!SameApp(pin,ReadStartDocument(other))&&SameApp(pin,pin.CopyPin()),"одинаковые имена из разных папок");
   pin.folder="Работа";
   var stored=StoreEntry(pin);
   stored["windowsPin"]="id:Wrong";stored["target"]=ExplorerTarget;
   var profile=new Profile("{}");
   profile.data["launcherPins"]=new[]{stored,new Map{{"path",other},{"name","Не выбирали"}},
    new Map{{"path",@"C:\tool.exe"},{"name","Подмена"},{"document",true}}};
   var pins=SavedStart(profile.Copy());
   pin=pins.Single();
   check(pin.path==path&&pin.folder=="Работа"&&pin.windowsPin==""&&pin.target=="","профиль и локальное владение");
   check(!StartApps(pins,"").Any()&&StartApps(pins,"Запись").Single()==pin,"поиск отдельно от списка приложений");
   var layout=ReadWindowsLayout(Profile.Json.Serialize(new{pinnedList=new[]{new{desktopAppLink=path}}}),id=>null);
   check(!layout.complete&&layout.pins.Count==0,"Windows не добавляет документы");
   var order=new List<string>{"F:Работа",LaunchKey(pin)};
   MergeWindowsPins(profile,pins,order,new WindowsLayout(),null);
   check(pins.Single()==pin,"синхронизация сохранила файл");

   var watch=new List<KeyValuePair<string,bool>>();
   var index=new StartIndex();
   ScanStartFolder(index,root,true,true,null);
   check(index.files.Count==0,"каталог не собирает документы");
   IndexStartDocument(index,pin,watch);
   check(index.files.Keys.Single()==path&&index.apps.Count==0&&watch.Single().Key==root,"проверяется только выбранный файл");
   var renamed=Path.Combine(root,"Новая запись.txt");
   File.Move(path,renamed);
   var moved=new StartIndex();
   IndexStartDocument(moved,pin,watch);
   if(new DriveInfo(path.Substring(0,3)).DriveFormat=="NTFS")
    check(moved.files.ContainsKey(renamed),"поиск переименованного файла по идентификатору");
   if(moved.files.Count>0){
    check(RefreshStartEntry(pin,moved,order)&&pin.path==renamed&&pin.folder=="Работа"&&
     order[1]==LaunchKey(pin)&&!RefreshStartEntry(pin,moved,order),"сохранение позиции после переименования");
   }else RenameStart(pin,ReadStartDocument(renamed),order);
   var missing=new StartIndex();
   File.Move(renamed,Path.Combine(root,"Смена типа.exe"));
   IndexStartDocument(missing,pin,watch);
   missing.Add(new Entry{path=@"C:\other.exe",fileId=pin.fileId,title="Программа"},true);
   check(RefreshStartEntry(pin,missing,order)&&pin.missing&&pin.path==renamed,"смена типа не подменяет документ программой");
   RenameStart(pin,ReadStartDocument(other),order);
   check(!pin.missing&&pin.path==other&&pin.folder=="Работа"&&order[1]==LaunchKey(pin),"ручное восстановление");
   Console.WriteLine("PASS: explicit local Start document pins, path checks, persistence, search, rename and repair");
  }finally{Directory.Delete(root,true);}
 }
}
