using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 sealed class Item {
  public string id,path,launch,name,folder,package;
  public Map pin;
  public bool group;
  public List<IntPtr> windows=new List<IntPtr>();
 }
 Dictionary<long,string> titles=new Dictionary<long,string>();
 readonly Dictionary<string,BitmapSource> icons=new Dictionary<string,BitmapSource>();
 readonly Dictionary<string,string> paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> pending=new HashSet<string>();
 readonly List<Item> items=new List<Item>();
 Item drag;
 string Link(string path){
  if(!path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))return path;
  string target;if(paths.TryGetValue(path,out target))return target;
  object desktop=null,folder=null,entry=null;
  try{
   string args;
   target=ReadLinkTarget(path,out args,true);
   if(!string.IsNullOrEmpty(target))return paths[path]=Profile.LinkTarget(target,args);
   desktop=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   folder=((dynamic)desktop).NameSpace(Path.GetDirectoryName(path));
   if(folder!=null)entry=((dynamic)folder).ParseName(Path.GetFileName(path));
   string app=entry==null?null:((dynamic)entry).ExtendedProperty("System.AppUserModel.ID") as string;
   if(!String.IsNullOrEmpty(app)&&app.Contains("!")&&Profile.SafePin(@"shell:AppsFolder\"+app))
    return paths[path]=@"shell:AppsFolder\"+app;
  }catch{}
  finally{ReleaseStartObject(entry);ReleaseStartObject(folder);ReleaseStartObject(desktop);}
  return paths[path]=path;
 }
 static void OpenTaskPin(string path){
  if(!Profile.SafePin(path))return;
  if(path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase))Open("explorer.exe",path);
  else Open(path);
 }
 // Broken or circular chains still have a real shortcut to select. Never
 // recurse into a user-controlled .lnk chain or keep following it indefinitely.
 string RevealPath(string launch){
  string path=launch??"";
  const string apps=@"shell:AppsFolder\";
  var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  while(path.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
   if(!visited.Add(path)||visited.Count>16)return launch;
   string target=Link(path);
   if(!target.StartsWith(apps,StringComparison.OrdinalIgnoreCase)&&!File.Exists(target)&&!Directory.Exists(target))break;
   path=target;
  }
  if(!path.StartsWith(apps,StringComparison.OrdinalIgnoreCase))return path;
  object shell=null,folder=null,entry=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   folder=((dynamic)shell).NameSpace("shell:AppsFolder");
   if(folder!=null)entry=((dynamic)folder).ParseName(path.Substring(apps.Length));
   if(entry==null)return null;
   path=((dynamic)entry).ExtendedProperty("System.Link.TargetParsingPath") as string;
   if(String.IsNullOrEmpty(path))path=((dynamic)entry).ExtendedProperty("System.AppUserModel.PackageInstallPath") as string;
   return path;
  }finally{ReleaseStartObject(entry);ReleaseStartObject(folder);ReleaseStartObject(shell);}
 }
 void Reveal(string launch){
  try{
   string path=RevealPath(launch);
   if(!String.IsNullOrEmpty(path)&&File.Exists(path))Open("explorer.exe","/select,\""+path+"\"");
   else if(!String.IsNullOrEmpty(path)&&Directory.Exists(path))Open("explorer.exe","\""+path+"\"");
   else Error("Windows не сообщает, где лежит это приложение.");
  }catch(Exception e){Log(e);Error("Не удалось открыть расположение приложения.");}
 }
 string PinKey(string path){return GameLink(path)?Profile.Id(path):Profile.SafePin(path)?Profile.PinId(path,Link(path)):"";}
 void Tasks(bool force){
  if(drag!=null)return;
  var changed=AuraNative.ChangedWindows(force);
  if(changed==null)return;
  titles=changed;
  var byId=new Dictionary<string,Item>();items.Clear();
  var aliases=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var pin in Profile.List(p.data,"pins").OfType<Map>()){
   string launch=Profile.Get(pin,"path");
   if(!Profile.SafePin(launch))continue;
   string path=Link(launch),id=Profile.PinId(launch,path);
   aliases[launch]=id;
   if(byId.ContainsKey(id))continue;
   // An update launcher can yield a virtual, version-independent key.
   // Use the real .lnk for its icon until the live process is available.
   string iconPath=launch.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)?launch:path;
   var it=new Item{pin=pin,launch=launch,path=iconPath,id=id,name=Profile.Get(pin,"name",Path.GetFileNameWithoutExtension(launch)),folder=Profile.Get(pin,"folder")};
   items.Add(it);byId[id]=it;
  }
  var taskbar=AuraShell.Taskbar();
  Func<string,bool> pinned=key=>byId.ContainsKey(key)&&byId[key].pin!=null;
  var current=new Dictionary<long,uint>();
  var opened=new Dictionary<long,Item>();
  foreach(var row in titles){
   IntPtr h=new IntPtr(row.Key);uint owner=AuraNative.ProcessId(h);
   if(owner==0||owner==Pid||h==taskbar)continue;
   string cls=AuraNative.WindowClass(h);
   if(AuraShell.IsTaskbarClass(cls))continue;
   string path=AuraNative.ProcessPath(h),app=AuraNative.AppId(h);
   string id=Profile.WindowId(path,app,cls,row.Key,pinned);
   Item it;
   if(!byId.ContainsKey(id))id=Profile.ShortcutMatch(id,byId.Keys)??id;
   if(!byId.TryGetValue(id,out it)){
    // An unpinned Steam tile must launch and show Steam itself, not its helper.
    if(id.EndsWith(@"\steam.exe")&&path.EndsWith(@"\steamwebhelper.exe",StringComparison.OrdinalIgnoreCase))path=id;
    // The frame host has only a generic icon; use the hosted app for icon and launch.
    if(app!=""&&path.EndsWith(@"\ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase))path=@"shell:AppsFolder\"+app;
    it=new Item{path=path,launch=path,package=app,id=id,name=row.Value,folder=""};items.Add(it);byId[id]=it;
   }
   if(it.windows.Count==0&&path!=""&&!path.EndsWith(@"\steamwebhelper.exe",StringComparison.OrdinalIgnoreCase)&&!path.EndsWith(@"\ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase))it.path=path;
   it.windows.Add(h);
   current[row.Key]=owner;
   opened[row.Key]=it;
  }
  TrackRecent(current,opened);
  var order=Profile.Order(Profile.List(p.data,"layoutOrder").OfType<string>(),aliases).ToList();
  foreach(var id in order.Where(x=>x.StartsWith("sep:")).Distinct().Take(48))items.Add(new Item{id=id,folder="",name=""});
  ArrangeFolders(order);
  if(peek!=null&&!peek.Valid()&&!byId.ContainsKey(peek.ItemId))CloseCard();
  if(icons.Count>80)foreach(string key in icons.Keys.Where(k=>!byId.ContainsKey(k)).ToArray())icons.Remove(key);
  foreach(var b in bars)b.Apps();
 }
 void ArrangeFolders(List<string> order){
  var rank=new Dictionary<string,int>();
  for(int n=0;n<order.Count;n++)rank[order[n]]=n;
  Func<Item,int> position=it=>{int value;return rank.TryGetValue(it.id,out value)?value:int.MaxValue;};
  var expanded=new List<Item>();
  var seen=new HashSet<string>();
  foreach(var it in items.OrderBy(position)){
   if(!String.IsNullOrWhiteSpace(it.folder)&&seen.Add(it.folder)){
    // An unsorted folder starts before its first member, then moves independently.
    var id="aura:folder:"+BitConverter.ToString(System.Text.Encoding.UTF8.GetBytes(it.folder)).ToLowerInvariant();
    if(!rank.ContainsKey(id))rank[id]=position(it);
    expanded.Add(new Item{id=id,group=true,name=it.folder,folder=""});
   }
   expanded.Add(it);
  }
  items.Clear();items.AddRange(seen.Count==0?expanded:expanded.OrderBy(position).AsEnumerable());
 }
 void CollectIcons(){
  AuraNative.IconResult r;
  while((r=AuraNative.NextIcon())!=null)using(r){
   pending.Remove(r.Key);
   try{
    var size=BitmapSizeOptions.FromWidthAndHeight(48,48);
    var bmp=r.Bitmap!=IntPtr.Zero?Imaging.CreateBitmapSourceFromHBitmap(r.Bitmap,IntPtr.Zero,Int32Rect.Empty,size):r.Icon!=IntPtr.Zero?Imaging.CreateBitmapSourceFromHIcon(r.Icon,Int32Rect.Empty,size):null;
    if(bmp==null){ArtworkUnavailable(r.Key);continue;}
    bmp.Freeze();
    if(r.Key.StartsWith("launch:")){LaunchIcon(r.Key,bmp);continue;}
    icons[r.Key]=bmp;
    Action<BitmapSource> render;
    if(mixerImages.TryGetValue(r.Key,out render))render(bmp);
    foreach(var bar in bars)bar.Icon(r.Key,bmp);
    if(peek!=null&&peek.ItemId==r.Key)peek.Icon(bmp);
   }catch(Exception e){ArtworkUnavailable(r.Key);Log(e);}
  }
 }
 void Pin(Item it,string folder=null){
  var pins=Profile.List(p.data,"pins").OfType<Map>().ToList();
  if(it.pin!=null&&folder==null)pins.RemoveAll(pin=>PinKey(Profile.Get(pin,"path"))==it.id);
  else if(it.pin!=null)it.pin["folder"]=folder;
  else if(Profile.SafePin(it.launch))pins.Add(new Map{{"path",it.launch},{"name",Path.GetFileNameWithoutExtension(it.launch)},{"folder",folder??""}});
  p.data["pins"]=pins.ToArray();Save();Tasks(true);
  if(it.pin==null&&StartShortcut(it.launch))StartChanged(false);
 }
 void ImportPins(Profile profile){
  var list=Profile.List(profile.data,"pins").OfType<Map>().ToList();
  string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
  if(Directory.Exists(root))foreach(string path in Directory.GetFiles(root,"*.lnk").Take(120)){
   if(!Profile.SafePin(path)||list.Any(x=>PinKey(Profile.Get(x,"path"))==PinKey(path)))continue;
   list.Add(new Map{{"path",path},{"name",Path.GetFileNameWithoutExtension(path)}});
  }
  profile.data["pins"]=list.ToArray();
 }
 void Divider(Item item,bool remove){
  var order=items.Select(i=>i.id).ToList();
  int index=item==null?order.Count:order.IndexOf(item.id);
  if(index<0||remove&&item==null)return;
  if(!remove&&order.Count(id=>id.StartsWith("sep:"))>=48){Error("На панели уже 48 разделителей.");return;}
  if(remove)order.RemoveAt(index);else order.Insert(index,"sep:"+Guid.NewGuid().ToString("N"));
  p.data["layoutOrder"]=order.ToArray();Save();Tasks(true);
 }
 void AddPin(){
  var pick=new Microsoft.Win32.OpenFileDialog{Filter="Программа или ярлык|*.exe;*.lnk",DereferenceLinks=false};
  if(pick.ShowDialog()==true&&!items.Any(it=>it.pin!=null&&it.id==PinKey(pick.FileName)))Pin(new Item{launch=pick.FileName});
 }
 int switchNumber;
 readonly Queue<string> switchHistory=new Queue<string>();
 void SwitchNote(string note){
  while(switchHistory.Count>=16)switchHistory.Dequeue();
  switchHistory.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"   "+note);
 }
 void Focus(IntPtr h,bool toggle,Bar bar,IntPtr pressed){
  int token=++switchNumber;
  uint owner=AuraNative.ProcessId(h);
  IntPtr target=AuraNative.ActivationTarget(h,owner);
  if(target==IntPtr.Zero||bar==null||bar.closed)return;
  var initial=AuraNative.GetForegroundWindow();
  bool start=AuraShell.LauncherVisible()||AuraNative.StartHost(initial)!=IntPtr.Zero||
   (pressed!=initial&&AuraNative.StartHost(pressed)!=IntPtr.Zero);
  bool fromLauncher=bar.ConsumeLauncher()||start;
  if(toggle&&!fromLauncher&&pressed==h&&(initial==bar.h||initial==h)&&!AuraNative.IsIconic(h)){
   AuraNative.ShowWindowAsync(h,6);SwitchNote("Свёрнуто активное окно");return;
  }
  bar.HoldPanel(420);
  var gameAtClick=bar.lastGame;uint gamePid=bar.lastGamePid;
  if(start)AuraShell.ToggleStart(bar.h,true,false);
  bool restore=AuraNative.IsIconic(h);
  if(restore)AuraNative.ShowWindowAsync(h,9);
  bool accepted=AuraNative.SetForegroundWindow(target);
  SwitchNote((fromLauncher?"Пуск · ":"")+(restore?"Восстановление":"Активация")+(accepted?" · запрос принят":" · запрос отклонён"));
  int step=0;
  Action verify=null;
  verify=()=>{
   if(ending||token!=switchNumber||bar.closed)return;
   target=AuraNative.ActivationTarget(h,owner);
   if(target==IntPtr.Zero){SwitchNote("Окно закрыто");return;}
   var fg=AuraNative.GetForegroundWindow();
   bool selected=AuraNative.IsChosenWindow(fg,h,owner);
   if(selected&&(!fromLauncher||step>=3||AuraNative.NewClick())){
    SwitchNote("Передний план подтверждён");UpdateActive();return;
   }
   if(!selected){
    bool shell=AuraNative.StartHost(fg)!=IntPtr.Zero;
    bool gameReturned=gameAtClick!=IntPtr.Zero&&fg==gameAtClick&&AuraNative.ProcessId(fg)==gamePid;
    if(AuraNative.NewClick()||!(fg==IntPtr.Zero||fg==initial||fg==bar.h||fg==pressed||fg==h||shell||gameReturned)){
     SwitchNote("Фокус изменён пользователем");return;
    }
    if(step>=3){SwitchNote("Windows не подтвердила активацию");return;}
    if(shell)AuraShell.ToggleStart(bar.h,true,false);
    if(AuraNative.IsIconic(h))AuraNative.ShowWindowAsync(h,9);
    if(AuraNative.GetForegroundWindow()==fg&&AuraNative.ProcessId(h)==owner){
     bool result=AuraNative.SetForegroundWindow(target);
     SwitchNote((gameReturned?"Фокус вернулся в игру":shell?"Фокус у Пуска":"Окно ещё не активно")+
      " · повтор "+(step+1)+(result?" принят":" отклонён"));
    }
   }
   step++;
   Defer("Проверка выбора",step==1?85:125,verify,true);
  };
  Defer("Проверка выбора",45,verify,true);
 }
 async void Move(IntPtr h,Bar bar){
  uint pid=AuraNative.ProcessId(h);
  bool zoom=AuraDesk.Maximized(h);
  if(zoom||AuraNative.IsIconic(h))AuraNative.ShowWindowAsync(h,9);
  for(int i=0;i<20&&!ending&&!bar.closed&&pid!=0&&AuraNative.ProcessId(h)==pid;i++){
   var d=bar.d;
   if(AuraDesk.MoveApplication(h,d.WorkLeft,d.WorkTop,d.WorkRight-d.WorkLeft,d.WorkBottom-d.WorkTop))break;
   await Task.Delay(35);
  }
  if(zoom&&pid!=0&&AuraNative.ProcessId(h)==pid)AuraNative.ShowWindowAsync(h,3);
  if(!ending)Tasks(true);
 }
 sealed partial class Bar {
  readonly Dictionary<string,Button> tiles=new Dictionary<string,Button>();
  readonly Dictionary<string,List<IntPtr>> handles=new Dictionary<string,List<IntPtr>>();
  int IconSize{get{return Profile.Number(c.data,"iconSize",25,20,30);}}
  internal void Icon(string id,BitmapSource bmp){
   Button button;if(!tiles.TryGetValue(id,out button))return;
   var size=IconSize;
   var image=button.Content as Image;
   if(image==null){image=new Image{Stretch=Stretch.Uniform};button.Content=image;}
   if(image.Source!=bmp)image.Source=bmp;
   if(image.Width!=size||image.Height!=size){image.Width=size;image.Height=size;}
  }
  void Folder(string name,Button source){
   var list=a.Card(source,name,336);
   if(list==null)return;
   foreach(var it in a.items.Where(i=>i.folder==name&&i.pin!=null)){
    var row=Child(list,new DockPanel());
    var remove=ActionButton(row,"−",()=>{a.CloseCard();a.Pin(it,"");});
    remove.ToolTip="Вернуть на панель";DockPanel.SetDock(remove,Dock.Right);
    var app=ActionButton(row,"",()=>{
     a.CloseCard();
     var current=a.items.FirstOrDefault(x=>x.id==it.id);
     if(current!=null&&current.windows.Any())a.Focus(current.windows.First(),false,this,IntPtr.Zero);
     else OpenTaskPin(it.launch);
    });
    app.Content=new TextBlock{Text=it.name,TextTrimming=TextTrimming.CharacterEllipsis};
    app.HorizontalContentAlignment=HorizontalAlignment.Left;
   }
  }
  IntPtr mouseOrigin,pressedWindow;
  int mouseTick;
  void Activate(Button btn){
   var it=btn.Tag as Item;List<IntPtr> list;
   if(it==null||!handles.TryGetValue(it.id,out list))return;
   if(list.Count==0&&Profile.SafePin(it.launch)){
    if(a.Effects&&SystemParameters.ClientAreaAnimation&&c.N("LaunchEffect",0,0,5)!=5){
     AuraIconMotion.Launch(btn,c.N("LaunchTime",200,100,800));
    }
    OpenTaskPin(it.launch);return;
   }
   if(list.Count==1)a.Focus(list[0],true,this,pressedWindow);else if(list.Count>1)a.Preview(btn,it,list);
  }
  [System.Runtime.InteropServices.DllImport("kernel32.dll",SetLastError=true)]
  static extern bool IsProcessCritical(IntPtr process,out bool critical);
  static void EndTask(IntPtr window,uint owner,long started){
   try{
    using(var process=System.Diagnostics.Process.GetProcessById((int)owner)){
     bool critical;
     if(owner==Pid||owner<=4||AuraNative.ProcessId(window)!=owner||
        process.StartTime.ToFileTimeUtc()!=started||process.HasExited){
      Error("Это окно уже закрыто или принадлежит другому процессу.");return;
     }
     if(!IsProcessCritical(process.Handle,out critical)||critical||
        new[]{"explorer","ApplicationFrameHost","ShellExperienceHost","StartMenuExperienceHost","VeloraGuard","dwm"}
         .Contains(process.ProcessName,StringComparer.OrdinalIgnoreCase)){
      Error("Этот процесс обслуживает интерфейс Windows. Используй «Закрыть» для отдельного окна.");return;
     }
     if(MessageBox.Show("Завершить "+process.ProcessName+".exe (PID "+owner+")?\nВсе окна этого процесса закроются. Несохранённые данные будут потеряны.",
        "Завершить задачу",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
     if(!process.HasExited&&AuraNative.ProcessId(window)==owner&&process.StartTime.ToFileTimeUtc()==started)process.Kill();
    }
   }catch(System.ComponentModel.Win32Exception){Error("Windows не разрешила завершить эту задачу.");}
   catch(ArgumentException){Error("Приложение уже закрыто.");}
   catch(InvalidOperationException){Error("Процесс больше недоступен.");}
  }
  void AppMenu(Button btn){
   var it=(Item)btn.Tag;var menu=new ContextMenu();
   if(Profile.SafePin(it.launch)){
    Menu(menu,"Открыть новое окно",()=>OpenTaskPin(it.launch));
    Menu(menu,"Открыть расположение",()=>a.Reveal(it.launch),"\uE838");
    Menu(menu,it.pin==null?"Закрепить":"Открепить",()=>a.Pin(it));
   }
   if(it.pin!=null){
    foreach(var folder in new[]{"","Работа","Игры","Личное"}.Concat(Profile.Get(c.studio,"Folders").Split(',')).Select(x=>x.Trim()).Distinct().Take(16)){
     if(it.folder!=folder)Menu(menu,folder==""?"Убрать из папки":"В папку «"+folder+"»",()=>a.Pin(it,folder));
    }
   }
   Menu(menu,"Добавить разделитель слева",()=>a.Divider(it,false),"\uE8A7");
   foreach(var target in a.bars.Where(bar=>bar!=this))foreach(var hnd in handles[it.id])
    Menu(menu,"Перенести на "+(target.primary?"основной экран":target.d.Name)+" · "+a.titles[hnd.ToInt64()],()=>a.Move(hnd,target));
   foreach(var ptr in handles[it.id]){
    var owner=AuraNative.ProcessId(ptr);Menu(menu,"Закрыть · "+a.titles[ptr.ToInt64()],()=>AuraDesk.CloseWindow(ptr,owner));
   }
   var tasks=handles[it.id].GroupBy(h=>AuraNative.ProcessId(h)).Where(g=>g.Key>4&&g.Key!=Pid).ToList();
   foreach(var task in tasks){
    var window=task.First();uint owner=task.Key;
    long started;
    try{using(var proc=System.Diagnostics.Process.GetProcessById((int)owner))started=proc.StartTime.ToFileTimeUtc();}
    catch(Exception){continue;}
    string suffix=tasks.Count==1?"":" · "+a.titles[window.ToInt64()]+" ("+owner+")";
    Menu(menu,"Завершить задачу"+suffix,()=>EndTask(window,owner,started),"\uE71A");
   }
   ShowMenu(menu,btn);
  }
  Button Tile(Item item){
   var b=new Button{Width=40,Height=40,Content=(item.name+"?").Substring(0,1),Focusable=false};
   b.Resources["MotionKey"]=item.id;
   AuraIconMotion.Attach(b);
   b.Click+=delegate{a.hoverToken++;if(a.preview)a.CloseCard();Activate(b);};
   b.MouseRightButtonUp+=(s,e)=>{e.Handled=true;a.hoverToken++;if(a.preview)a.CloseCard();AppMenu(b);};
   b.MouseEnter+=delegate{
    if(!c.On("Hover"))return;
    int ticket=++a.hoverToken;
    if(a.preview&&a.anchor==b)return;
    int wait=c.N("HoverWait",300,100,1200);
    a.Defer("Миниатюра",a.peek!=null&&a.peek.Offset?Math.Max(280,wait):a.preview?Math.Min(120,wait):wait,()=>{
     if(ticket!=a.hoverToken||!c.On("Hover")||!b.IsMouseOver||!b.IsLoaded||a.drag!=null||a.editing||
        (a.card!=null&&!a.preview)||closed||hidden||Mouse.LeftButton!=MouseButtonState.Released)return;
     var it=(Item)b.Tag;List<IntPtr> list;
     if(handles.TryGetValue(it.id,out list)&&list.Count!=0)a.Preview(b,it,list);
    },true);
   };
   b.MouseLeave+=delegate{if(a.anchor==b&&a.peek!=null)a.peek.StopLook();a.HidePreview(b);};
   DragSource(b);
   return b;
  }
  void DragSource(FrameworkElement b){
   Point start=new Point();
   b.PreviewMouseLeftButtonDown+=(s,e)=>{
    if(b is Border)b.CaptureMouse();
    start=e.GetPosition(b);a.switchNumber++;a.hoverToken++;
    var fg=AuraNative.GetForegroundWindow();
    pressedWindow=mouseOrigin!=IntPtr.Zero&&unchecked((uint)(Environment.TickCount-mouseTick))<250?mouseOrigin:fg;
    mouseOrigin=IntPtr.Zero;
    HoldPanel(450);
   };
   if(b is Border)b.PreviewMouseLeftButtonUp+=delegate{b.ReleaseMouseCapture();};
   b.PreviewMouseMove+=(s,e)=>{
    if(e.LeftButton!=MouseButtonState.Pressed||!b.IsMouseCaptured||a.drag!=null||(e.GetPosition(b)-start).Length<7)return;
    var source=b.Tag as Item;
    if(source==null||!a.items.Contains(source))return;
    b.ReleaseMouseCapture();a.CloseCard();a.drag=source;
    foreach(var bar in a.bars){bar.Show("ScreenDrop",bar!=this&&a.drag.windows.Count!=0);bar.Wings();}
    try{DragDrop.DoDragDrop(b,new DataObject("VeloraBar.Item",source.id),DragDropEffects.Move);}
    finally{
     a.drag=null;
     foreach(var bar in a.bars){bar.Show("DropLayer",false);bar.Show("ScreenDrop",false);bar.Wings();}
     a.Defer("После перетаскивания",40,a.UpdateActive,true);
     a.Tasks(true);
    }
   };
  }
  void WireInsertion(){
   var row=Find<StackPanel>("Apps");
   row.AllowDrop=true;
   Show("DragGhost",false);
   DragEventHandler handle=(sender,e)=>{
    if(a.drag==null||!e.Data.GetDataPresent("VeloraBar.Item"))return;
    bool drop=e.RoutedEvent==DragDrop.DropEvent;
    bool accepted=InsertAt(row,e.GetPosition(row).X,drop);
    e.Effects=accepted?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;
    if(drop||!accepted)Show("DropLayer",false);
   };
   row.DragEnter+=handle;row.DragOver+=handle;row.Drop+=handle;
   row.DragLeave+=delegate{Show("DropLayer",false);};
  }
  int InsertionSlot(StackPanel row,double x,out double edge){
   // Layout slots include margins and stay fixed during hover animations.
   Item anchor=null;edge=0;bool after=false;
   foreach(FrameworkElement child in row.Children){
    if(child.Visibility!=Visibility.Visible||!(child.Tag is Item))continue;
    var slot=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(child);
    anchor=(Item)child.Tag;after=x>=slot.Left+slot.Width/2;
    edge=after?slot.Right:slot.Left;
    if(!after)break;
   }
   int index=anchor==null?-1:a.items.IndexOf(anchor);
   return index<0?-1:index+(after?1:0);
  }
  internal bool InsertAt(StackPanel row,double x,bool drop){
   double edge;
   int to=InsertionSlot(row,x,out edge);
   if(to<0||a.drag==null)return false;
   if(!drop){
    var line=E("DropLine");var halo=E("DropHalo");
    edge=Math.Max(2,Math.Min(row.ActualWidth-2,edge));
    bool animate=c.Rule("Flow",true)&&a.Effects&&!a.checking&&E("DropLayer").IsVisible;
    AuraIconMotion.Marker(line,edge-line.Width/2,animate);Canvas.SetTop(line,(row.ActualHeight-line.Height)/2);
    AuraIconMotion.Marker(halo,edge-halo.Width/2,animate);Canvas.SetTop(halo,(row.ActualHeight-halo.Height)/2);
    Show("DropLayer",true);return true;
   }
   int from=a.items.IndexOf(a.drag);
   if(from<0)return false;
   if(from<to)to--;
   if(from!=to){
    a.items.RemoveAt(from);a.items.Insert(to,a.drag);
    a.p.data["layoutOrder"]=a.items.Select(i=>i.id).ToArray();a.Save();
   }
   return true;
  }
  static void ApplyTileRadius(Button button,CornerRadius radius){
   button.ApplyTemplate();
   var face=button.Template==null?null:button.Template.FindName("Tile",button) as Border;
   if(face!=null)face.CornerRadius=radius;
  }
  internal void Apps(){
   if(closed)return;
   var row=Find<StackPanel>("Apps");int index=0;
   handles.Clear();
   if(a.windowsPanel){row.Children.Clear();tiles.Clear();Fit();return;}
   foreach(var extra in row.Children.Cast<FrameworkElement>().Where(x=>!(x is Button)||!(x.Tag is Item)||((Item)x.Tag).group).ToArray())row.Children.Remove(extra);
   foreach(var it in a.items){
    if(it.id.StartsWith("sep:")){
     var rule=new Border{Width=1,Height=23,Background=Paint(a.Accent,.56),VerticalAlignment=VerticalAlignment.Center};
     var holder=new Border{Tag=it,Width=13,Height=36,Background=Brushes.Transparent,Child=rule,ToolTip="Правая кнопка — убрать разделитель"};
     holder.Resources["MotionKey"]=it.id;
     DragSource(holder);
     holder.MouseRightButtonUp+=(s,e)=>{e.Handled=true;var menu=new ContextMenu();Menu(menu,"Убрать разделитель",()=>a.Divider(it,true),"\uE74D");ShowMenu(menu,holder);};
     row.Children.Insert(index++,holder);continue;
    }
    if(it.group){
     if(!primary&&!c.On("ExtPins"))continue;
     var folder=new Button{Tag=it,Width=40,Height=40,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=IconSize-4,Content="\uE8B7",Foreground=Paint(a.Accent),ToolTip=it.name};
     folder.Click+=delegate{Folder(it.name,folder);};
     folder.MouseRightButtonUp+=(s,e)=>{
      e.Handled=true;var menu=new ContextMenu();
      Menu(menu,"Открыть папку",()=>Folder(it.name,folder),"\uE8B7");
      Menu(menu,"Добавить разделитель слева",()=>a.Divider(it,false),"\uE8A7");ShowMenu(menu,folder);
     };
     int space=c.N("Gap",2,0,10);folder.Margin=new Thickness(space,0,space,0);
     folder.Resources["MotionKey"]=it.id;
     DragSource(folder);AuraIconMotion.Attach(folder);row.Children.Insert(index++,folder);
     ApplyTileRadius(folder,new CornerRadius(c.N("TileRadius",10,0,20)));
     continue;
    }
    var list=it.windows.Where(x=>primary||c.On("ExtAll")||System.Windows.Forms.Screen.FromHandle(x).DeviceName==d.Name).ToList();
    if(list.Count==0&&(it.pin==null||!String.IsNullOrWhiteSpace(it.folder)||!primary&&!c.On("ExtPins")))continue;
    handles[it.id]=list;Button b;
    if(!tiles.TryGetValue(it.id,out b))tiles[it.id]=b=Tile(it);
    b.Tag=it;ToolTipService.SetIsEnabled(b,!c.On("Hover")||list.Count==0);b.ToolTip=(it.folder==""?"":it.folder+"   ·   ")+(list.Count==1?a.titles[list[0].ToInt64()]:it.name);
    var margin=c.N("Gap",2,0,10);
    b.Margin=new Thickness(margin,0,margin,0);b.FontSize=IconSize-8;
    BitmapSource bmp;
    if(a.icons.TryGetValue(it.id,out bmp))Icon(it.id,bmp);
    else if(a.pending.Add(it.id))AuraNative.QueueIcon(it.id,it.path,list.FirstOrDefault());
    if(row.Children.IndexOf(b)!=index){if(b.Parent==row)row.Children.Remove(b);row.Children.Insert(index,b);}index++;
   }
   foreach(var id in tiles.Keys.Where(x=>!handles.ContainsKey(x)).ToArray()){
    var old=tiles[id];
    if(old.Parent==row&&!a.checking)AuraIconMotion.LeaveTile(old,Find<Canvas>("LeavingIcons"),c.Rule("Flow",true)&&a.Effects);
    row.Children.Remove(old);tiles.Remove(id);
   }
   if(a.peek!=null&&a.peek.Owner==w){
    List<IntPtr> local;
    if(!handles.TryGetValue(a.peek.ItemId,out local)||local.Count==0)a.CloseCard();
    else a.peek.Sync(local);
   }
   AuraIconMotion.Reflow(row,c.Rule("Flow",true)&&a.Effects);Mark();Fit();
  }
  internal void Mark(){
   if(tiles.Count==0)return;
   var accent=Paint(a.Accent);var highlight=Paint(a.Accent,.3);
   var radius=new CornerRadius(c.N("TileRadius",10,0,20));
   int mode=c.N("MarkMode",0,0,3);
   foreach(var pair in tiles){
    var btn=pair.Value;var list=handles[pair.Key];bool on=list.Contains(a.active);
    btn.Background=on?highlight:Brushes.Transparent;btn.BorderBrush=accent;
    btn.BorderThickness=new Thickness(on&&c.On("TileOutline",false)?1:0);
    ApplyTileRadius(btn,radius);if(btn.Template==null)continue;
    var mark=btn.Template.FindName("RunningMark",btn) as Border;if(mark==null)continue;
    mark.Visibility=V(list.Count>0&&mode!=3&&(mode!=2||on));mark.Width=mode==1?4:on?c.N("MarkWidth",20,4,36):c.N("InactiveMarkWidth",6,4,36);
    mark.Height=mode==1?4:c.N("MarkHeight",2,1,5);
    mark.CornerRadius=new CornerRadius(mark.Height/2);
    mark.Background=on?accent:Brushes.LightSlateGray;
    var count=(TextBlock)btn.Template.FindName("WindowCount",btn);
    count.Text=list.Count.ToString();count.Visibility=V(list.Count>1&&c.On("Badges"));
    if(on&&btn.IsLoaded&&!btn.IsMouseOver&&!(btn.Resources["AuraActive"] is bool&&(bool)btn.Resources["AuraActive"]))btn.BringIntoView();
    if(on!=true.Equals(btn.Resources["AuraActive"]))btn.Resources["AuraActive"]=on;
   }
  }
 }
}
