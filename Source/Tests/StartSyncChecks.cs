using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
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
   check(RefreshStartEntry(pin,after,order)&&pin.title=="Новое имя"&&pin.path==renamed&&
    pin.folder==folders[0]&&order[pos]==LaunchKey(pin),"перенос и переименование после перезапуска");
   check(!RefreshStartEntry(pin,after,order),"повторная синхронизация");
   string replacement=Path.Combine(root,"Обновление.lnk");
   shortcut(replacement,"-game 123");
   File.Delete(renamed);
   var updated=new StartIndex();ScanStartFolder(updated,root,true,true,null);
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
  }finally{
   Directory.Delete(root,true);
  }
 }
}
