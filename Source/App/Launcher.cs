using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 Window launcher;
 Bar launchBar;
 Action refreshLaunch,catalogReady;
 bool indexing;
 long indexed=-90000;
 List<Entry> catalog=new List<Entry>();
 readonly Dictionary<string,BitmapSource> launchIcons=new Dictionary<string,BitmapSource>();
 readonly Dictionary<string,List<Image>> launchImages=new Dictionary<string,List<Image>>();
 sealed class Entry {
  public bool recent,missing;
  public string title,path,key,appName,folder="",fileId="",windowsPin="";
  // Direct EXEs and shell activations may arrive without an indexed shortcut.
  string cachedTarget;
  public string target {
   get{return cachedTarget??(cachedTarget=DirectStartTarget(path));}
   set{cachedTarget=String.IsNullOrEmpty(value)?null:value;}
  }
  public long stamp;
  public Entry CopyPin(){return new Entry{title=title,path=path,fileId=fileId,target=target,stamp=stamp};}
  public IntPtr handle;
  public uint pid;
 }
 void LaunchIcon(string id,BitmapSource bmp){
  if(!launchIcons.ContainsKey(id)){
   while(iconOrder.Count>=240)launchIcons.Remove(iconOrder.Dequeue());
   iconOrder.Enqueue(id);
  }
  launchIcons[id]=bmp;
  List<Image> targets;
  if(launchImages.TryGetValue(id,out targets))foreach(var img in targets){
   img.Source=bmp;((Grid)img.Parent).Children[0].Visibility=Visibility.Hidden;
  }
 }
 readonly Queue<string> iconOrder=new Queue<string>();
 string LaunchIconKey(string path){
  Entry entry;
  long stamp=!String.IsNullOrEmpty(path)&&launchIndex!=null&&launchIndex.files.TryGetValue(path,out entry)?entry.stamp:0;
  return "launch:"+stamp+":"+path;
 }
 readonly Dictionary<string,string> failedArtwork=new Dictionary<string,string>();
 readonly HashSet<string> retriedArtwork=new HashSet<string>();
 void ArtworkUnavailable(string key){
  List<Image> images;
  if(!launchImages.TryGetValue(key,out images)||images.Count==0||!retriedArtwork.Add(key))return;
  failedArtwork[key]=(string)images[0].Tag;
  Defer("Повторная загрузка значков",900,RetryArtwork);
 }
 void RetryArtwork(){
  foreach(var pair in failedArtwork){
   List<Image> images;
   if(launchImages.TryGetValue(pair.Key,out images)&&images.Count!=0&&LaunchIconKey(pair.Value)==pair.Key)
    RequestLaunchIcon(pair.Value);
  }
  failedArtwork.Clear();
 }
 void RequestLaunchIcon(string path){
  string id=LaunchIconKey(path);
  if(!checking&&!launchIcons.ContainsKey(id)&&StartPath(path)&&pending.Add(id))AuraNative.QueueLauncher(id,path);
 }
 void LaunchImage(Grid box,Entry entry){
  if(StartDocument(entry.path)){DocumentIcon(box,entry.path);return;}
  string key=LaunchIconKey(entry.path);
  BitmapSource bmp;
  if((entry.key!=null&&icons.TryGetValue(entry.key,out bmp))||launchIcons.TryGetValue(key,out bmp)){
   Child(box,new Image{Source=bmp});return;
  }
  var letter=Child(box,new Border{Background=Paint(Accent,.14),CornerRadius=new CornerRadius(6)});
  letter.Child=new TextBlock{Text=StartTitle(entry).Substring(0,1).ToUpper(),FontSize=box.Width<20?10:16,Foreground=Paint(Accent),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  if(!checking&&!entry.missing&&StartPath(entry.path)){
   var img=Child(box,new Image());
   if(!launchImages.ContainsKey(key))launchImages[key]=new List<Image>();
   img.Tag=entry.path;launchImages[key].Add(img);RequestLaunchIcon(entry.path);
  }
 }
 ContextMenu LaunchMenu(Window w){
  var menu=new ContextMenu{Style=(Style)w.FindResource("LaunchMenu"),ItemContainerStyle=(Style)w.FindResource("LaunchAction")};
  menu.Resources["Accent"]=Paint(Accent);menu.Resources["Surface"]=Paint(Surface);menu.Resources["Tint"]=Paint(Accent,.2);
  return menu;
 }
 static void LaunchAction(ItemsControl menu,string glyph,string title,Action run){
  var opt=new MenuItem{Header=title,Tag=glyph,Style=menu.ItemContainerStyle};
  opt.Click+=delegate{try{run();}catch(Exception e){Log(e);Error(e.Message);}};
  menu.Items.Add(opt);
 }
 static void AssignFolder(List<Entry> pins,Entry app,string name){
  var old=pins.FirstOrDefault(x=>SameApp(app,x));
  if(old==null){old=app.CopyPin();pins.Insert(0,old);}
  old.windowsPin="";
  old.folder=name;
 }
 static void ChangeFolder(List<Entry> pins,List<string> names,string old,string name){
  if(old=="")names.Add(name);
  else{
   if(name=="")names.Remove(old);else names[names.IndexOf(old)]=name;
   foreach(var pin in pins.Where(x=>x.folder==old))pin.folder=name;
  }
 }
 static string LaunchKey(Entry item){
  return item.path==null?"F:"+item.title:"A:"+item.path.ToUpperInvariant();
 }
 static void SyncOrder(List<string> order,List<Entry> pins,List<string> names){
  var keys=names.Select(n=>"F:"+n).Concat(pins.Select(LaunchKey)).Distinct().ToList();
  var remaining=new HashSet<string>(keys);
  order.RemoveAll(k=>!remaining.Remove(k));
  order.AddRange(keys.Where(remaining.Contains));
  var rank=new Dictionary<string,int>();
  for(int i=0;i<order.Count;i++)rank[order[i]]=i;
  pins.Sort((a,b)=>rank[LaunchKey(a)].CompareTo(rank[LaunchKey(b)]));
 }
 // Side -1 / +1 inserts beside a tile. Zero groups apps or returns to the root.
 static bool PlaceTile(List<string> order,List<Entry> pins,List<string> names,Entry src,Entry dest,int side,string view){
  if(src.path!=null)src=pins.FirstOrDefault(x=>SameApp(x,src))??src;
  string key=LaunchKey(src),target=dest==null?null:LaunchKey(dest);
  if(key==target||target!=null&&!order.Contains(target))return false;
  if(src.path==null){
   if(!order.Contains(key)||view!=""||side==0)return false;
  }else{
   if(dest!=null&&side==0){
    if(view!="")return false;
    string name=dest.title;
    if(dest.path!=null){
     name="Новая папка";
     for(int i=2;names.Contains(name,StringComparer.CurrentCultureIgnoreCase);i++)name="Новая папка "+i;
     names.Add(name);
     order.Insert(order.IndexOf(target),"F:"+name);
     AssignFolder(pins,dest,name);
    }
    AssignFolder(pins,src,name);
    target=null;
   }else AssignFolder(pins,src,side==0?"":view);
  }
  order.Remove(key);
  order.Insert(target==null?order.Count:order.IndexOf(target)+(side>0?1:0),key);
  SyncOrder(order,pins,names);
  return true;
 }
 static string RunningPath(string shortcut,string package,string executable){
  if(Profile.SafePin(shortcut))return shortcut;
  string app=@"shell:AppsFolder\"+package;
  if(!String.IsNullOrEmpty(package)&&package.Contains("!")&&Profile.SafePin(app))return app;
  if(!Profile.SafePin(executable))return null;
  switch(executable.Substring(executable.LastIndexOf('\\')+1).ToLowerInvariant()){
   case "applicationframehost.exe":case "rundll32.exe":case "dllhost.exe":
   case "svchost.exe":case "conhost.exe":case "shellexperiencehost.exe":return null;
  }
  return executable;
 }
 static Entry RunningPin(List<Entry> pins,List<Entry> catalog,string id,string path,string label,Func<string,string> identify){
  if(!StartPath(path))return null;
  var known=catalog.FirstOrDefault(x=>String.Equals(x.path,path,StringComparison.OrdinalIgnoreCase));
  var request=known??new Entry{path=path};
  var existing=pins.FirstOrDefault(x=>SameApp(x,request));
  if(existing==null&&!String.IsNullOrEmpty(id)&&!id.StartsWith("window:")){
   // A process ID alone cannot distinguish games, browser profiles or
   // Explorer links to particular folders. Prefer a known launch target.
   var matches=pins.Where(x=>!x.missing&&(x.target==""||request.target=="")&&identify(x.path)==id).Take(2).ToList();
   if(matches.Count==1)existing=matches[0];
  }
  if(existing!=null)return existing;
  if(known!=null)return known;
  if(request.target!=""){
   var links=catalog.Where(x=>x.target==request.target).Take(2).ToArray();
   if(links.Length==1)return links[0];
  }
  if(String.IsNullOrWhiteSpace(label)){
   label=path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)
    ?path.Substring(path.LastIndexOf('\\')+1).Split('!')[0].Split('_')[0].Split('.').Last()
    :Path.GetFileNameWithoutExtension(path);
  }
  request.title=String.IsNullOrWhiteSpace(label)?"Приложение":label;
  return request;
 }
 void CloseLauncher(){if(launcher!=null)launcher.Close();}
 WinTap winTap;
 void ConfigureWin(){
  if(!Replacing||checking||!p.On("AuraStart")||!p.On("WinLauncher")){
   if(winTap!=null){winTap.Dispose();winTap=null;}
   return;
  }
  if(winTap!=null)return;
  var tap=winTap=new WinTap();
  tap.Start(()=>{
   long requested=life.ElapsedMilliseconds;
   Post(()=>{
    if(winTap!=tap||!Replacing||!p.On("AuraStart")||!p.On("WinLauncher"))return;
    if(launcher!=null){CloseLauncher();return;}
    var cursor=System.Windows.Forms.Cursor.Position;
    var bar=bars.FirstOrDefault(x=>!x.closed&&cursor.X>=x.d.Left&&cursor.X<x.d.Right&&cursor.Y>=x.d.Top&&cursor.Y<x.d.Bottom)
        ??bars.FirstOrDefault(x=>x.primary&&!x.closed);
    if(bar==null)return;
    bar.HoldPanel(650);
    // Reveal the target bar for positioning. Re-evaluate the other screens
    // through the normal foreground/hold callbacks once Start is visible.
    if(bar.hidden){bar.SetHidden(false);Defer("Плеер после Win",30,Progress,true);}
    ToggleLauncher(bar,requested);
   });
  });
 }
 // Place beside the visible part of the tile. On narrow displays prefer above/below.
 static double[] FolderBounds(double width,double height,double x,double y,double tw,double th,int count){
  double left=x-16,right=width-x-tw-16,above=y-16,below=height-y-th-16;
  bool beside=Math.Max(left,right)>=202;
  double fw=Math.Min(count<=2?222:316,beside?Math.Max(left,right):width-16);
  int cols=fw>=295?3:2;
  double fh=Math.Min(height-16,82+92*Math.Max(1,Math.Min(3,Math.Ceiling(count/(double)cols))));
  double px=x+(tw-fw)/2,py=y+(th-fh)/2;
  if(beside)px=right>=left?x+tw+8:x-fw-8;
  else if(Math.Max(above,below)>=174){
   fh=Math.Min(fh,Math.Max(above,below));
   py=below>=above?y+th+8:y-fh-8;
  }
  return new[]{Math.Max(8,Math.Min(width-8-fw,px)),Math.Max(8,Math.Min(height-8-fh,py)),fw,fh,(double)cols};
 }
 static void RevealStart(UIElement element,double distance,int duration){
  var shift=new TranslateTransform();
  element.RenderTransform=shift;
  var easing=new CubicEase{EasingMode=EasingMode.EaseOut};
  var time=TimeSpan.FromMilliseconds(duration);
  element.Opacity=1;
  element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,time){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop});
  shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(distance,0,time){EasingFunction=easing,FillBehavior=FillBehavior.Stop});
 }
 // Show a faint first frame immediately and keep the bottom-to-top reveal.
 static void FadeLauncher(FrameworkElement shell){
  var mask=new LinearGradientBrush{StartPoint=new Point(.5,1),EndPoint=new Point(.5,0)};
  shell.OpacityMask=mask;
  for(int i=0;i<=5;i++){
   var stop=new GradientStop(Color.FromArgb((byte)(40-6*i),255,255,255),i/5d);
   mask.GradientStops.Add(stop);
   var fade=new ColorAnimation(stop.Color,Colors.White,TimeSpan.FromMilliseconds(135)){
    BeginTime=TimeSpan.FromMilliseconds(i*5),
    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}
   };
   if(i==5)fade.Completed+=delegate{
    if(shell.OpacityMask==mask)shell.OpacityMask=null;
   };
   stop.BeginAnimation(GradientStop.ColorProperty,fade);
  }
  shell.Opacity=1;
 }
 static int[] StartBounds(int left,int right,int floor,int center,double width,double height,double dpi){
  int ww=(int)Math.Round(width*dpi),hh=(int)Math.Round(height*dpi);
  return new[]{AuraDesk.Fit(center-ww/2,ww,left+8,right-8),floor-hh,ww,hh};
 }
 string lastStartTiming="Пуск · ещё не открывался";
 void ToggleLauncher(Bar b,long requested=-1){
  long started=life.ElapsedMilliseconds;
  bool same=launchBar==b;
  CloseLauncher();CloseCard();
  if(same||ending||b.closed)return;
  var area=System.Windows.Forms.Screen.FromHandle(b.h).Bounds;
  double scale=PresentationSource.FromVisual(b.w).CompositionTarget.TransformToDevice.M11;
  int floor=(int)b.w.PointToScreen(new Point(0,20)).Y-(int)(10*scale);
  double width=Math.Min(640,(area.Width-24)/scale),height=Math.Min(602,(floor-area.Top-12)/scale);
  if(height<180||width<260)return;
  var w=launcher=Frame("Пуск VeloraBar",width,false);launchBar=b;b.Wings();
  b.Btn("Start").Background=Paint(Accent,.21);
  w.Owner=b.w;w.SizeToContent=SizeToContent.Manual;w.Height=height;
  var tint=(Color)ColorConverter.ConvertFromString(Accent);
  var wash=new LinearGradientBrush(Color.FromArgb(47,tint.R,tint.G,tint.B),Colors.Transparent,55);
  var frame=new Border{BorderBrush=Paint(Accent,.22),BorderThickness=new Thickness(1),Background=wash};
  bool smooth=UiMotion&&SystemParameters.ClientAreaAnimation&&!checking;
  w.AllowsTransparency=true;w.Background=Brushes.Transparent;w.Opacity=0;w.WindowStartupLocation=WindowStartupLocation.Manual;
  frame.CornerRadius=new CornerRadius(18);
  var shell=new Border{Child=frame,CornerRadius=new CornerRadius(18),Background=Paint(Surface),Opacity=smooth?0:1};
  shell.Clip=new RectangleGeometry(new Rect(0,0,width,height),18,18);
  w.Content=shell;
  var layers=new Grid();frame.Child=layers;var root=Child(layers,new DockPanel());
  var foot=Child(root,new Border{Background=Paint("#000000",.17),Padding=new Thickness(21,9,21,9)});
  DockPanel.SetDock(foot,Dock.Bottom);
  var footer=new DockPanel();foot.Child=footer;
  AddPowerButton(w,footer);
  Action<string,string,Action> link=(glyph,tip,go)=>{
   var btn=Mini(footer,glyph,tip,()=>{CloseLauncher();go();});
   btn.Width=35;btn.Height=34;btn.FontSize=16;btn.Background=Brushes.Transparent;DockPanel.SetDock(btn,Dock.Right);
  };
  link("\uE713","Настройки VeloraBar",()=>Settings(1,b));
  link("\uE770","Параметры Windows",()=>Open("ms-settings:"));
  link("\uE8B7","Проводник",()=>Open("explorer.exe"));
  var account=ActionButton(footer,"",()=>{});
  account.HorizontalAlignment=HorizontalAlignment.Left;account.Background=Brushes.Transparent;account.Padding=new Thickness(4,2,10,2);account.Margin=new Thickness(0);
  var accountFace=new DockPanel();account.Content=accountFace;
  var accountMenu=LaunchMenu(w);
  LaunchAction(accountMenu,"\uE77B","Моя учётная запись",()=>{CloseLauncher();Open("ms-settings:yourinfo");});
  LaunchAction(accountMenu,"\uE8B7","Папка пользователя",()=>{CloseLauncher();Open(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));});
  LaunchAction(accountMenu,"\uE8A5","Документы",()=>{CloseLauncher();Open(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));});
  LaunchAction(accountMenu,"\uE72E","Параметры входа",()=>{CloseLauncher();Open("ms-settings:signinoptions");});
  account.ContextMenu=accountMenu;account.ToolTip="Профиль и личные папки";
  account.Click+=delegate{accountMenu.PlacementTarget=account;accountMenu.Placement=PlacementMode.Top;accountMenu.IsOpen=true;};
  var avatar=Child(accountFace,new Border{Width=32,Height=32,CornerRadius=new CornerRadius(16),Background=Paint(Accent,.18)});
  avatar.Child=new TextBlock{Text=Environment.UserName.Substring(0,1).ToUpper(),Foreground=Paint(Accent),FontSize=15,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var up=Child(accountFace,new TextBlock{Text="\uE70E",FontFamily=new FontFamily("Segoe MDL2 Assets"),VerticalAlignment=VerticalAlignment.Center,FontSize=11,Foreground=Paint(Accent)});
  DockPanel.SetDock(up,Dock.Right);
  Child(accountFace,new TextBlock{Text=Environment.UserName,Margin=new Thickness(10,0,5,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13});
  var head=Child(root,new StackPanel{Margin=new Thickness(23,19,23,0)});DockPanel.SetDock(head,Dock.Top);
  var field=Child(head,new Border{CornerRadius=new CornerRadius(12),Background=Paint("#060815",.38),BorderBrush=Paint("#FFFFFF",.13),BorderThickness=new Thickness(1),Height=42,Cursor=Cursors.IBeam,SnapsToDevicePixels=true});
  var strip=new Grid{UseLayoutRounding=true};field.Child=strip;
  TextOptions.SetTextFormattingMode(strip,TextFormattingMode.Display);
  strip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44)});
  strip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  strip.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(44)});
  var lens=Child(strip,new System.Windows.Shapes.Path{Data=Geometry.Parse("M 14,8 A 6,6 0 1 1 2,8 A 6,6 0 1 1 14,8 M 12.4,12.4 L 18,18"),Stretch=Stretch.Uniform,Width=17,Height=17,StrokeThickness=1.6,StrokeEndLineCap=PenLineCap.Round,Stroke=Paint(Accent),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center});
  var input=Child(strip,new TextBox{Style=(Style)w.FindResource("LauncherSearch"),MaxLength=100,SelectionBrush=Paint(Accent)});
  Grid.SetColumn(input,1);
  System.Windows.Automation.AutomationProperties.SetName(input,"Поиск приложений");
  var clear=Mini(strip,"\uE711","Очистить поиск",()=>{input.Clear();input.Focus();});
  Grid.SetColumn(clear,2);clear.Width=30;clear.Height=30;clear.Margin=new Thickness(0);
  clear.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 1,1 L 11,11 M 1,11 L 11,1"),Width=12,Height=12,Stretch=Stretch.Uniform,Stroke=Paint("#D5D7E5"),StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  clear.HorizontalAlignment=HorizontalAlignment.Center;
  clear.VerticalAlignment=VerticalAlignment.Center;clear.Background=Brushes.Transparent;clear.Visibility=Visibility.Hidden;
  field.MouseLeftButtonDown+=(sender,e)=>{if(!clear.IsMouseOver)input.Focus();};
  Action searchState=()=>{
   bool active=input.IsKeyboardFocusWithin;
   field.BorderBrush=active?Paint(Accent,.40):Paint("#FFFFFF",field.IsMouseOver?.22:.13);
   field.Background=Paint("#060815",active?.46:.32);
   lens.Stroke=active?Paint(Accent):Paint("#DBDBF2",.75);
  };
  input.IsKeyboardFocusWithinChanged+=delegate{searchState();};
  field.MouseEnter+=delegate{searchState();};field.MouseLeave+=delegate{searchState();};
  searchState();
  var line=Child(head,new DockPanel{Margin=new Thickness(0,14,0,8)});
  int homeSection=p.N("StartSection",0,0,2);
  bool all=false;
  string folder="";
  var picked=new List<Entry>();
  bool choosing=false;
  Action finish=null;
  var mode=ActionButton(line,"Все приложения  ›",()=>{if(choosing){finish();return;}all=folder==""&&input.Text.Trim().Length==0&&!all;folder="";input.Clear();refreshLaunch();input.Focus();});
  mode.Padding=new Thickness(12,5,12,5);mode.FontSize=12;mode.MinHeight=28;DockPanel.SetDock(mode,Dock.Right);
  var create=Mini(line,"\uE8F4","Создать папку",()=>{});create.Width=33;create.Height=31;create.FontSize=16;DockPanel.SetDock(create,Dock.Right);
  var fileButton=Mini(line,"\uE8A5","Закрепить файл (Ctrl+O)",()=>{});
  fileButton.Width=33;fileButton.Height=31;fileButton.FontSize=16;DockPanel.SetDock(fileButton,Dock.Right);
  if(width>=464){
   fileButton.Width=74;
   var face=new StackPanel{Orientation=Orientation.Horizontal};fileButton.Content=face;
   Child(face,new TextBlock{Text="\uE8A5",FontSize=14,VerticalAlignment=VerticalAlignment.Center,Foreground=Paint(Accent)});
   Child(face,new TextBlock{Text="Файл",FontFamily=w.FontFamily,FontSize=12,Margin=new Thickness(6,0,0,0)});
  }
  var syncStatus=Child(head,new TextBlock{Visibility=Visibility.Collapsed,Margin=new Thickness(0,2,0,6),Foreground=Paint(Accent),TextWrapping=TextWrapping.Wrap,FontSize=12});
  Action rescan=()=>{
   if(checking)return;
   syncStatus.Visibility=Visibility.Visible;syncStatus.Text="Обновление ярлыков…";
   launchIcons.Clear();iconOrder.Clear();retriedArtwork.Clear();failedArtwork.Clear();
   syncMessage="";IndexLaunch(true);SyncWindowsStart(true);
  };
  var syncButton=Mini(line,"\uE72C","Обновить ярлыки и закрепления (F5)",rescan);
  syncButton.Width=31;syncButton.Height=31;DockPanel.SetDock(syncButton,Dock.Right);
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F5){e.Handled=true;rescan();}};
  var heading=Child(line,new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold,FontSize=18,VerticalAlignment=VerticalAlignment.Center});
  var scroll=Child(root,new ScrollViewer{Margin=new Thickness(16,0,12,8),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  var homeScroll=scroll;
  var flow=new StackPanel();scroll.Content=flow;
  Entry first=null;
  Action<Entry> run=entry=>{
   if(entry==null||checking)return;
   if(entry.missing){rescan();return;}
   if(StartDocument(entry.path)){
    if(ReadStartDocument(entry.path)==null){rescan();return;}
    CloseLauncher();Open(entry.path);return;
   }
   CloseLauncher();
   var tool=WindowsTool.Find(entry.path);
   if(entry.handle!=IntPtr.Zero){
    if(AuraNative.ProcessId(entry.handle)==entry.pid)Focus(entry.handle,false,b,IntPtr.Zero);
   }else if(GameLink(entry.path)){
    string address=GameAddress(entry.path);
    if(address==null)Error("Ярлык игры недоступен. Обнови список клавишей F5.");
    else if(Open(address))RememberApp(entry.path);
   }else if(tool!=null){
    if(Open(tool.Host??tool.FilePath,tool.Arguments))RememberApp(tool.FilePath);
   }else if(Profile.SafePin(entry.path)){
    if(entry.path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)?Open("explorer.exe",entry.path):Open(entry.path))RememberApp(entry.path);
   }
  };
  var saved=SavedStart(p);
  var folders=Profile.List(p.data,"launcherFolders").OfType<string>().Concat(saved.Select(x=>x.folder)).Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct().ToList();
  var order=Profile.List(p.data,"launcherOrder").OfType<string>().ToList();
  SyncOrder(order,saved,folders);
  if(!checking)ReconcileStart(saved,order,folders);
  if(!p.data.ContainsKey("launcherPins")){
   saved=items.Where(x=>x.pin!=null&&Profile.SafePin(x.launch)).Select(IndexedTaskPin).Where(x=>!x.missing)
    .GroupBy(StartKey).Select(g=>g.First()).Take(12).ToList();
   SyncOrder(order,saved,folders);
  }
  Action commit=()=>{
   foreach(var pin in saved)RefreshStartEntry(pin,launchIndex,order);
   StoreStart(saved,order,folders);
   if(launcher==w)refreshLaunch();
   if(saved.Any(x=>!x.path.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)&&x.fileId==""&&!x.missing))IndexLaunch(true);
  };
  bool repairing=false;
  const string fileFilter="Документы, изображения, музыка и видео|"+StartDocumentPattern;
  Action<string[],string> pinFiles=(paths,group)=>{
   if(launcher!=w||paths==null||paths.Length==0)return;
   if(paths.Length>32){Error("Выбери до 32 файлов за один раз.");return;}
   var added=new List<string>();
   int unavailable=0;
   foreach(var path in paths){
    var file=ReadStartDocument(path);
    if(file==null){unavailable++;continue;}
    if(saved.Any(x=>SameApp(x,file)))continue;
    AssignFolder(saved,file,group);added.Add(LaunchKey(file));
   }
   if(added.Count!=0){
    order.InsertRange(0,added);SyncOrder(order,saved,folders);
    all=false;input.Clear();commit();IndexLaunch(true);
    if(group==folder)scroll.ScrollToTop();
   }
   if(unavailable!=0)Error("Пропущено файлов — "+unavailable+". Выбери доступные локальные документы, изображения, музыку или видео.");
   else if(added.Count==0){
    syncStatus.Visibility=Visibility.Visible;syncStatus.Text="Уже закреплено в «Пуске»";
    Defer("Отчёт Пуска",2400,()=>{if(launcher==w)syncStatus.Visibility=Visibility.Collapsed;},true);
   }
  };
  Action<string> chooseFiles=group=>{
   if(repairing||choosing)return;
   repairing=true;
   try{
    var dialog=new Microsoft.Win32.OpenFileDialog{Title="Закрепить в "+(group==""?"«Пуске»":"папке «"+group+"»"),
     CheckFileExists=true,DereferenceLinks=false,Multiselect=true,Filter=fileFilter};
    if(dialog.ShowDialog(w)==true)pinFiles(dialog.FileNames,group);
   }finally{repairing=false;}
  };
  fileButton.Click+=delegate{chooseFiles("");};
  Action<Entry> repair=pin=>{
   repairing=true;
   try{
    bool doc=StartDocument(pin.path);
    var choose=new Microsoft.Win32.OpenFileDialog{
     Title=(doc?"Выбери файл для «":"Выбери ярлык для «")+pin.title+"»",CheckFileExists=true,DereferenceLinks=false,
     Filter=doc?fileFilter:"Программы и ярлыки|*.exe;*.lnk;*.url"
    };
    if(choose.ShowDialog(w)!=true||launcher!=w)return;
    var file=doc?ReadStartDocument(choose.FileName):ReadStartFile(choose.FileName);
    if(file==null){Error(doc?"Выбери доступный локальный файл.":"Выбери программу, ярлык Windows или поддерживаемый ярлык игры.");return;}
    if(saved.Any(x=>x!=pin&&SameApp(x,file))){Error(doc?"Этот файл уже закреплён.":"Это приложение уже закреплено.");return;}
    pin.windowsPin="";
    RenameStart(pin,file,order);
    commit();IndexLaunch(true);
   }finally{repairing=false;}
  };
  finish=()=>{
   foreach(var target in picked)AssignFolder(saved,target,folder);
   choosing=false;all=false;picked.Clear();input.Clear();commit();if(root.IsEnabled)input.Focus();
  };
  var editor=Child(head,new DockPanel{Margin=new Thickness(0,0,0,9),Visibility=Visibility.Collapsed});
  var cancel=Mini(editor,"\uE711","Отмена",()=>{editor.Visibility=Visibility.Collapsed;input.Focus();});cancel.Width=32;DockPanel.SetDock(cancel,Dock.Right);
  var accept=ActionButton(editor,"Создать",()=>{});DockPanel.SetDock(accept,Dock.Right);
  var nameBox=Child(editor,new TextBox{MaxLength=34,VerticalContentAlignment=VerticalAlignment.Center});
  string original="";Entry initialApp=null;
  Action dismiss=null;
  Action<string,Entry> editFolder=(old,app)=>{
   if(dismiss!=null)dismiss();
   original=old;initialApp=app;
   editor.Visibility=Visibility.Visible;accept.Content=old==""?"Создать":"Сохранить";
   nameBox.Text=old==""?"Новая папка":old;nameBox.Focus();nameBox.SelectAll();
  };
  Action submit=()=>{
   if(choosing){editor.Visibility=Visibility.Collapsed;return;}
   if(original!=""&&!folders.Contains(original)){editor.Visibility=Visibility.Collapsed;return;}
   string name=nameBox.Text.Trim();
   if(name==""||folders.Any(x=>x!=original&&String.Equals(x,name,StringComparison.CurrentCultureIgnoreCase))){
    accept.Content=name==""?"Введите имя":"Имя занято";nameBox.Focus();nameBox.SelectAll();return;
   }
   int index=order.IndexOf("F:"+original);
   if(index>=0)order[index]="F:"+name;
   ChangeFolder(saved,folders,original,name);
   if(initialApp!=null)AssignFolder(saved,initialApp,name);
   folder="";all=false;editor.Visibility=Visibility.Collapsed;input.Clear();commit();input.Focus();
  };
  create.Click+=delegate{editFolder("",null);};accept.Click+=delegate{submit();};
  nameBox.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;submit();}};
  nameBox.TextChanged+=delegate{accept.Content=original==""?"Создать":"Сохранить";};
  var tiles=new List<KeyValuePair<Button,Entry>>();
  var popup=Child(layers,new Canvas{Visibility=Visibility.Collapsed,Background=Paint("#000000",.21)});
  var overlay=Child(layers,new Canvas{IsHitTestVisible=false,Visibility=Visibility.Collapsed,ClipToBounds=true});
  var zone=Child(overlay,new Border{CornerRadius=new CornerRadius(15),BorderThickness=new Thickness(1),Background=Paint(Surface),Visibility=Visibility.Collapsed});
  var zoneTint=new Border{CornerRadius=new CornerRadius(14)};zone.Child=zoneTint;
  var zoneRow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};zoneTint.Child=zoneRow;
  var badge=Child(zoneRow,new Border{Width=30,Height=30,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,10,0)});
  var pinGlyph=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text="\uE718",FontSize=15,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};badge.Child=pinGlyph;
  var zoneTitle=Child(zoneRow,new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
  bool? hot=null;
  Action<bool> highlight=over=>{
   if(hot==over)return;
   hot=over;
   zone.BorderBrush=Paint(Accent,over?1:.52);
   zoneTint.Background=Paint(Accent,over?.23:.085);
   badge.Background=Paint(Accent,over?1:.16);
   pinGlyph.Foreground=Paint(over?Surface:Accent);
   zoneTitle.Foreground=Paint(over?"#FFFFFF":Accent);
   zoneTitle.Text=over?"Отпустите для закрепления":folder!=""?"Вернуть в «Закреплено»":"Закрепить в «Пуске»";
  };
  var tileStyle=(Style)w.FindResource("StartTile");
  var marker=Child(overlay,new Border{BorderBrush=Paint(Accent)});
  var note=new TextBlock{Foreground=Brushes.White,FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=190};
  var ghost=Child(overlay,new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(9,6,9,6),Background=Paint("#202333",.96),BorderBrush=Paint(Accent,.65),BorderThickness=new Thickness(1)});
  var row=new StackPanel{Orientation=Orientation.Horizontal};ghost.Child=row;
  var icon=Child(row,new Border{Width=28,Height=28,Margin=new Thickness(0,0,9,0)});
  row.Children.Add(note);note.VerticalAlignment=VerticalAlignment.Center;
  // A result button leaves the visual tree when we reveal the pins. Keep
  // capture on the persistent grid until drop, leaving the query intact on cancel.
  UIElement origin=null;Entry pressed=null;
  Action renderLaunch=null;
  double? searchOffset=null;
  bool starting=false,home=false;
  Entry moving=null,destination=null;
  int side=0;
  bool allowed=false,waiting=false;
  Point start=new Point();
  string caption="";
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(35)};
  Action reset=()=>{
   var owner=origin;var restore=searchOffset;
   origin=null;pressed=null;moving=null;searchOffset=null;
   timer.Stop();overlay.Visibility=Visibility.Collapsed;icon.Background=null;icon.Child=null;
   if(owner is Button){owner.Opacity=1;ToolTipService.SetIsEnabled(owner,true);}
   if(owner!=null&&owner.IsMouseCaptured)owner.ReleaseMouseCapture();
   if((waiting||restore.HasValue)&&launcher==w&&w.IsVisible){
    waiting=false;refreshLaunch();
    if(restore.HasValue){
     scroll.ScrollToVerticalOffset(restore.Value);
     if(w.IsActive)input.Focus();
    }
   }
  };
  Func<FrameworkElement,Rect> bounds=element=>new Rect(element.TranslatePoint(new Point(),overlay),element.RenderSize);
  Action<Point> track=pt=>{
   allowed=false;destination=null;side=0;marker.Visibility=Visibility.Hidden;
   note.Text=caption;
   Rect box=Rect.Empty;
   bool overZone=zone.Visibility==Visibility.Visible&&bounds(zone).Contains(pt);
   if(zone.Visibility==Visibility.Visible)highlight(overZone);
   ghost.Visibility=overZone?Visibility.Hidden:Visibility.Visible;
   if(overZone){allowed=true;return;}
   if(home&&bounds(scroll).Contains(pt)){
    foreach(var pair in tiles){
     var r=bounds(pair.Key);r.Inflate(3,3);
     if(!r.Contains(pt))continue;
     if(pair.Key==origin||LaunchKey(pair.Value)==LaunchKey(moving))break;
     destination=pair.Value;
     double fraction=(pt.X-r.Left)/r.Width;
     bool center=folder==""&&moving.path!=null&&fraction>.25&&fraction<.75&&pt.Y>r.Top+8&&pt.Y<r.Bottom-10;
     if(center){
      var face=pair.Key.Template.FindName("Face",pair.Key) as Border;
      box=face==null?bounds(pair.Key):face.TransformToVisual(overlay).TransformBounds(new Rect(face.RenderSize));
      marker.CornerRadius=face==null?new CornerRadius(6):face.CornerRadius;
      note.Text=destination.path==null?"В папку «"+destination.title+"»":"Создать папку";
     }else{
      side=fraction<.5?-1:1;
      box=new Rect((side<0?r.Left:r.Right)-1.5,r.Top+8,3,r.Height-16);
     }
     box.Intersect(bounds(scroll));allowed=!box.IsEmpty;break;
    }
    if(destination==null&&tiles.Count>0){
     var last=bounds(tiles[tiles.Count-1].Key);
     if(pt.X>last.Right+3&&pt.Y>=last.Top&&pt.Y<=last.Bottom){
      side=1;allowed=true;box=new Rect(last.Right+1,last.Top+8,3,last.Height-16);
     }
    }
   }
   if(allowed){
    if(side!=0)marker.CornerRadius=new CornerRadius(1.5);
    marker.Visibility=Visibility.Visible;marker.BorderThickness=new Thickness(side==0?1.5:0);
    marker.Background=Paint(Accent,side==0?.19:1);
    marker.Width=box.Width;marker.Height=box.Height;Canvas.SetLeft(marker,box.Left);Canvas.SetTop(marker,box.Top);
   }
   ghost.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
   Canvas.SetLeft(ghost,Math.Max(0,Math.Min(pt.X+12,overlay.ActualWidth-ghost.DesiredSize.Width-3)));
   Canvas.SetTop(ghost,pt.Y+58>overlay.ActualHeight?pt.Y-52:pt.Y+14);
  };
  timer.Tick+=delegate{
   if(moving==null)return;
   var pt=Mouse.GetPosition(overlay);var r=bounds(scroll);
   if(zone.Visibility==Visibility.Visible&&bounds(zone).Contains(pt))return;
   if(!r.Contains(pt))return;
   if(pt.Y<r.Top+24)scroll.ScrollToVerticalOffset(scroll.VerticalOffset-14);
   else if(pt.Y>r.Bottom-24)scroll.ScrollToVerticalOffset(scroll.VerticalOffset+14);
   else return;
   track(pt);
  };
  Func<Entry,Entry> resolve=source=>source.handle==IntPtr.Zero?source:RunningPin(saved,catalog,source.key,source.path,source.appName,PinKey);
  Action<Button,Entry,bool> wire=(button,item,directoryItem)=>{
   if(!directoryItem&&item.handle==IntPtr.Zero&&!item.recent)tiles.Add(new KeyValuePair<Button,Entry>(button,item));
   button.PreviewMouseLeftButtonDown+=(sender,e)=>{
    if(editor.IsVisible||moving!=null)return;
    origin=button;pressed=item;start=e.GetPosition(w);
   };
  };
  w.AddHandler(Mouse.LostMouseCaptureEvent,new MouseEventHandler((sender,e)=>{
   if(origin!=null&&e.OriginalSource==origin&&!origin.IsMouseCaptured)reset();
  }),true);
  Action<Point> beginDrag=point=>{
   var button=origin as Button;
   if(button==null||pressed==null||starting)return;
   var delta=point-start;
   if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
   starting=true;
   try{
    bool fromWindow=pressed.handle!=IntPtr.Zero;
    var item=resolve(pressed);
    if(item==null||origin!=button||!button.IsMouseCaptured)return;
    moving=item;caption=StartTitle(moving);
    bool fromSearch=!choosing&&input.Text.Trim().Length>0;
    bool showZone=(homeSection==1&&!tiles.Any(pair=>pair.Key==button))||fromWindow||item.recent||folder!=""||!home;
    zone.Visibility=V(showZone);
    if(showZone){
     hot=null;highlight(false);
     zone.Width=layers.ActualWidth-36;zone.Height=56;
     zoneTitle.MaxWidth=zone.Width-52;
     Canvas.SetLeft(zone,18);Canvas.SetTop(zone,14);
    }
    var content=(Panel)button.Content;
    var box=content.Children[0] as Grid;
    var picture=box==null?null:box.Children.OfType<Image>().FirstOrDefault();
    if(picture!=null&&picture.Source!=null)icon.Child=new Image{Source=picture.Source,Stretch=Stretch.Uniform};
    else if(StartDocument(item.path)){
     var document=new Grid{Width=28,Height=28};DocumentIcon(document,item.path);icon.Child=document;
    }
    else icon.Child=new TextBlock{Text=item.path==null?"\uE8B7":StartTitle(item).Substring(0,1),FontFamily=item.path==null?new FontFamily("Segoe MDL2 Assets"):w.FontFamily,Foreground=Paint(Accent),FontSize=18,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    if(fromSearch){
     // CaptureMouse synchronously raises LostMouseCapture on the old button
     // and can re-enter PreviewMouseMove before the new grid is arranged.
     origin=layers;
     if(!layers.CaptureMouse()||origin!=layers||!layers.IsMouseCaptured){reset();return;}
     searchOffset=scroll.VerticalOffset;
     // Keep Esc routed through the launcher after the focused result is removed.
     input.Focus();
     renderLaunch();
    }else{
     button.Opacity=.35;ToolTipService.SetIsEnabled(button,false);
    }
    overlay.Visibility=Visibility.Visible;layers.UpdateLayout();
    if(moving==item)timer.Start();
   }finally{starting=false;}
  };
  w.PreviewMouseMove+=(sender,e)=>{
   if(origin==null||starting)return;
   if(!origin.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed){reset();return;}
   if(moving==null)beginDrag(e.GetPosition(w));
   if(moving!=null){e.Handled=true;track(e.GetPosition(overlay));}
  };
  Action<Point> dropTile=point=>{
   track(point);
   if(!allowed||origin==null||!origin.IsMouseCaptured||!w.IsActive||launcher!=w){reset();return;}
   var before=smooth&&C.Rule("Flow",true)?StartPositions(scroll,tiles):null;
   var previousScroll=scroll;
   if(!PlaceTile(order,saved,folders,moving,destination,side,folder)){reset();return;}
   bool top=side==0&&destination==null;
   double offset=top?0:scroll.VerticalOffset;
   if(top||searchOffset.HasValue){
    searchOffset=null;folder="";all=false;
    input.Clear(); // TextChanged defers the rebuild until commit.
   }
   waiting=false;reset();
   if(launcher==w){
    commit();scroll.ScrollToVerticalOffset(offset);
    if(before!=null&&(previousScroll==homeScroll)==(scroll==homeScroll)){
     layers.UpdateLayout();AnimateStartOrder(before,scroll,tiles);
    }
   }
  };
  w.PreviewMouseLeftButtonUp+=(sender,e)=>{
   if(moving==null){
    origin=null;pressed=null;
    if(waiting){waiting=false;Post(()=>{if(launcher==w)refreshLaunch();});}
    return;
   }
   e.Handled=true;dropTile(e.GetPosition(overlay));
  };
  w.Deactivated+=delegate{if(origin!=null)reset();};
  w.Closed+=delegate{waiting=false;reset();};
  w.PreviewKeyDown+=(sender,e)=>{
   if(moving==null)return;
   e.Handled=true;if(e.Key==Key.Escape)reset();
  };
  // Only one app menu can be open at a time. Rebuild its actions for
  // the clicked tile, including any folder and pin changes since last use.
  var ctx=LaunchMenu(w);
  Func<Entry,bool> prepareMenu=entry=>{
   bool doc=StartDocument(entry.path);
   ctx.Items.Clear();
   var app=resolve(entry);if(app==null)return false;
   var pin=saved.FirstOrDefault(x=>SameApp(x,app));
   LaunchAction(ctx,"\uE8E5",entry.missing?"Обновить":entry.handle==IntPtr.Zero?"Открыть":"Перейти к окну",()=>run(entry));
   AddAdminAction(ctx,entry);
   if(!entry.missing&&StartPath(entry.path)&&StartShortcut(entry.path))
    LaunchAction(ctx,"\uE8B7","Показать ярлык в Проводнике",()=>{CloseLauncher();Open("explorer.exe","/select,\""+entry.path+"\"");});
   if(entry.missing&&pin!=null)LaunchAction(ctx,"\uE8B7",doc?"Выбрать файл…":"Указать новый ярлык…",()=>repair(pin));
   if(!entry.missing&&doc)LaunchAction(ctx,"\uE8B7","Показать в Проводнике",()=>{
    if(ReadStartDocument(entry.path)==null){rescan();return;}
    CloseLauncher();Open("explorer.exe","/select,\""+entry.path+"\"");
   });
   if(!entry.missing&&(Profile.SafePin(entry.path)||WindowsTool.Find(entry.path)!=null))LaunchAction(ctx,"\uE838","Открыть расположение",()=>{CloseLauncher();Reveal(entry.path);});
   LaunchAction(ctx,pin!=null?"\uE77A":"\uE718",pin!=null?"Открепить от «Пуска»":"Закрепить в «Пуске»",()=>{
    if(pin!=null)saved.Remove(pin);else AssignFolder(saved,app,"");
    commit();if(doc)IndexLaunch(true);
   });
   if(entry.recent)LaunchAction(ctx,"\uE711","Убрать из недавних",()=>{
    recentApps.Remove(entry.path);SaveRecent();refreshLaunch();
   });
   FolderActions(ctx,folders,pin==null?"":pin.folder,()=>editFolder("",app),
    dest=>{AssignFolder(saved,app,dest);commit();});
   return true;
  };
  Action<Panel,Entry,bool> add=(parent,entry,wide)=>{
   if(first==null)first=entry;
   var btn=ActionButton(parent,"",()=>{if(!choosing)run(entry);});
   string label=StartTitle(entry);
   bool doc=StartDocument(entry.path);
   btn.ToolTip=doc?entry.path+(entry.missing?"\nФайл недоступен. Укажи новый путь через меню правой кнопки.":""):
    entry.missing?label+" · Ярлык недоступен. Нажми для обновления.":label;
   if(entry.missing)btn.Opacity=.55;
   if(wide){
    btn.Height=54;btn.Padding=new Thickness(4);btn.Margin=new Thickness(3);
    btn.Background=Paint("#FFFFFF",.045);
    btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   }else btn.Style=tileStyle;
   // Center short captions within the same two-line area as wrapped titles.
   var inside=new DockPanel();btn.Content=inside;
   var imageBox=Child(inside,new Grid{Height=wide?30:36,Width=wide?30:36,Margin=wide?new Thickness(9,0,11,0):new Thickness(0,0,0,2)});
   DockPanel.SetDock(imageBox,wide?Dock.Left:Dock.Top);
   LaunchImage(imageBox,entry);
   var titleBlock=Child(inside,new TextBlock{Text=label,FontSize=wide?13:12,TextWrapping=wide?TextWrapping.NoWrap:TextWrapping.Wrap,
    TextTrimming=TextTrimming.CharacterEllipsis,TextAlignment=wide?TextAlignment.Left:TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
   if(!wide){titleBlock.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;titleBlock.LineHeight=15;titleBlock.MaxHeight=30;}
   if(choosing){
    var mark=new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,Margin=new Thickness(6,0,8,0),VerticalAlignment=VerticalAlignment.Center};
    DockPanel.SetDock(mark,Dock.Right);inside.Children.Insert(1,mark);
    bool already=saved.Any(x=>SameApp(x,entry)&&x.folder==folder);
    Action update=()=>{
     bool selected=already||picked.Any(x=>SameApp(x,entry));
     mark.Text=selected?"\uE73E":"\uE739";mark.Foreground=Paint(Accent);
     btn.Background=selected?Paint(Accent,.17):Paint("#FFFFFF",.045);
     mode.Content=picked.Count==0?"Готово":"Добавить · "+picked.Count;
    };
    btn.IsEnabled=!already;update();
    btn.Click+=delegate{
     if(picked.RemoveAll(x=>SameApp(x,entry))==0)picked.Add(entry);
     update();
    };
    return;
   }
   if(entry.handle==IntPtr.Zero||Profile.SafePin(entry.path)){
    wire(btn,entry,wide&&homeSection==1&&home);
    btn.ContextMenuOpening+=(sender,e)=>{if(!prepareMenu(entry))e.Handled=true;};
    btn.ContextMenu=ctx;
   }else btn.ToolTip=entry.title+"\nWindows не предоставила путь запуска для закрепления.";
  };
  int limit=48,homeLimit=48;
  var expandedCategories=new Dictionary<string,int>();

  var homeTiles=tiles;
  Button opener=null;
  double homeOffset=0;
  dismiss=()=>{
   if(opener==null)return;
   var previous=opener;opener=null;
   popup.Children.Clear();popup.Visibility=Visibility.Collapsed;
   root.IsEnabled=true;scroll=homeScroll;tiles=homeTiles;folder="";
   foreach(var list in launchImages.Values)list.RemoveAll(img=>!img.IsDescendantOf(root));
   if(previous.IsLoaded)previous.Focus();
  };
  Action<Button,string,bool> expand=(button,name,animate)=>{
   if(opener!=null||launcher!=w||!button.IsDescendantOf(root))return;
   var tileBox=new Rect(button.TranslatePoint(new Point(),layers),button.RenderSize);
   tileBox.Intersect(new Rect(homeScroll.TranslatePoint(new Point(),layers),homeScroll.RenderSize));
   if(tileBox.IsEmpty)return;
   var members=VisibleStartPins(saved).Where(x=>x.folder==name).ToList();
   var pos=FolderBounds(layers.ActualWidth,layers.ActualHeight,tileBox.X,tileBox.Y,tileBox.Width,tileBox.Height,members.Count);
   // Reserve the search strip for the drop target even on short displays.
   if(pos[1]<78&&layers.ActualHeight>=246){
    pos[1]=78;pos[3]=Math.Min(pos[3],layers.ActualHeight-86);
   }
   homeTiles=tiles;tiles=new List<KeyValuePair<Button,Entry>>();
   homeOffset=homeScroll.VerticalOffset;folder=name;opener=button;
   popup.Visibility=Visibility.Visible;
   var sheet=Child(popup,new Border{Width=pos[2],Height=pos[3],CornerRadius=new CornerRadius(17),BorderThickness=new Thickness(1),BorderBrush=Paint("#FFFFFF",.16),Background=Paint(Surface),Padding=new Thickness(9,15,9,9)});
   Canvas.SetLeft(sheet,pos[0]);Canvas.SetTop(sheet,pos[1]);
   var glow=new Border{CornerRadius=new CornerRadius(16),Background=new LinearGradientBrush(Color.FromArgb(14,tint.R,tint.G,tint.B),Colors.Transparent,70),Padding=sheet.Padding};
   sheet.Padding=new Thickness(0);sheet.Child=glow;
   var dock=new DockPanel();glow.Child=dock;
   var header=Child(dock,new DockPanel{Height=34,Margin=new Thickness(5,0,0,14)});
   DockPanel.SetDock(header,Dock.Top);
   var close=Mini(header,"\uE711","Закрыть папку",dismiss);close.Width=28;DockPanel.SetDock(close,Dock.Right);
   var plus=Mini(header,"\uE710","Добавить приложения",()=>{
    dismiss();folder=name;editor.Visibility=Visibility.Collapsed;choosing=true;all=true;limit=48;refreshLaunch();input.Focus();
   });plus.Width=28;DockPanel.SetDock(plus,Dock.Right);
   var attach=Mini(header,"\uE8A5","Закрепить файл в папке (Ctrl+O)",()=>chooseFiles(name));
   attach.Width=28;DockPanel.SetDock(attach,Dock.Right);
   Child(header,new TextBlock{Text=name,ToolTip=name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
   scroll=Child(dock,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
   var group=new UniformGrid{Columns=(int)pos[4]};scroll.Content=group;
   foreach(var member in members)add(group,member,false);
   if(members.Count==0)scroll.Content=new TextBlock{Text="Нажми +, чтобы добавить приложения",Foreground=Paint(Accent),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8,15,8,0)};
   root.IsEnabled=false;
   KeyboardNavigation.SetTabNavigation(sheet,KeyboardNavigationMode.Cycle);
   if(animate&&smooth)RevealStart(sheet,6,165);
   if(members.Count>0)tiles[0].Key.Focus();else plus.Focus();
  };
  popup.PreviewMouseDown+=(sender,e)=>{
   if(e.OriginalSource==popup&&origin==null){e.Handled=true;dismiss();}
  };
  w.PreviewKeyDown+=(sender,e)=>{
   if(e.Handled||origin!=null)return;
   if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control&&!choosing&&!editor.IsVisible){
    e.Handled=true;chooseFiles(folder);return;
   }
   if(e.Key!=Key.Escape)return;
   e.Handled=true;
   if(editor.Visibility==Visibility.Visible){editor.Visibility=Visibility.Collapsed;input.Focus();}
   else if(opener!=null)dismiss();
   else if(choosing){picked.Clear();finish();}
   else CloseLauncher();
  };

  EnableDocumentDrop(w,()=>home&&!choosing&&origin==null&&!repairing&&!editor.IsVisible,
   ()=>tiles,()=>folder,pinFiles);
  Action finishDirectory=null;
  var renderedIndex=launchIndex;
  // Do not change item identities under an active drag, picker or folder editor.
  catalogReady=()=>{
   if(launcher!=w)return;
   if(repairing||origin!=null||choosing||editor.Visibility==Visibility.Visible||tiles.Any(t=>t.Key.ContextMenu!=null&&t.Key.ContextMenu.IsOpen)){
    Defer("Синхронизация Пуска",350,()=>{if(launcher==w)catalogReady();},true);
    return;
   }
   double offset=homeScroll.VerticalOffset;
   bool updated=renderedIndex!=launchIndex;
   bool changed=ReconcileStart(saved,order,folders);
   if(changed||updated&&(homeSection==1||all||input.Text.Trim().Length>0||saved.Count==0||
      syncStatus.IsVisible||saved.Any(pin=>IconChanged(renderedIndex,launchIndex,pin.path)))){
    refreshLaunch();
    if(opener==null)homeScroll.ScrollToVerticalOffset(offset);
   }
   renderedIndex=launchIndex;
   if(!indexing&&!startSyncing&&syncStatus.IsVisible){
    syncStatus.Text=syncMessage==""?"Ярлыки обновлены":syncMessage;
    Defer("Отчёт Пуска",3500,()=>{if(launcher==w&&!indexing&&!startSyncing)syncStatus.Visibility=Visibility.Collapsed;},true);
   }
  };
  refreshLaunch=()=>{
   if(launcher!=w)return;
   if(origin!=null){waiting=true;return;}
   renderLaunch();
  };
  renderLaunch=()=>{
   finishDirectory=null;
   string reopen=choosing?"":folder;
   double insideOffset=opener==null?0:scroll.VerticalOffset;
   if(opener!=null)dismiss();
   if(!choosing)folder="";
   tiles.Clear();first=null;flow.Children.Clear();launchImages.Clear();scroll.ScrollToTop();
   bool showAll=all&&!searchOffset.HasValue;
   var q=searchOffset.HasValue?"":input.Text.Trim();
   bool list=showAll||q.Length>0;home=!list;
   create.Visibility=fileButton.Visibility=V(!list&&folder=="");syncButton.Visibility=V(!choosing&&width>=390);
   mode.Visibility=V(homeSection!=1||list||choosing);
   mode.Content=list||folder!=""?"‹  Назад":"Все приложения  ›";
   clear.Visibility=input.Text.Length>0?Visibility.Visible:Visibility.Hidden;
   heading.Text=list?(q.Length>0?"Результаты":"Приложения"):folder!=""?folder:"Закреплено";
   if(choosing){heading.Text="В папку «"+folder+"»";mode.Content=picked.Count==0?"Готово":"Добавить · "+picked.Count;}
   var source=StartApps(saved.Concat(catalog).Concat(items.Where(x=>x.pin!=null).Select(IndexedTaskPin)),q);
   bool grouped=UseStartCategories(C,showAll,homeSection,q,choosing);
   int wideColumns=width<490?1:2;
   var grid=list&&grouped?null:Child(flow,new UniformGrid{Columns=list?wideColumns:StartColumns(width,p.N("StartColumns",6,4,8))});
   if(list&&grouped){
    SmartDirectory(flow,source,wideColumns,expandedCategories,add);
   }else if(list){
    var matches=source.ToList();
    foreach(var entry in matches.Take(limit))add(grid,entry,true);
    if(!checking&&matches.Count>limit)Defer("Значки следующей страницы",380,()=>{
     if(launcher==w&&input.Text.Trim()==q&&all)foreach(var next in matches.Skip(limit).Take(16))RequestLaunchIcon(next.path);
    },true);
    if(matches.Count>limit)ActionButton(flow,"Показать ещё",()=>{double pos=scroll.VerticalOffset;limit+=48;refreshLaunch();scroll.ScrollToVerticalOffset(pos);});
    if(matches.Count==0)Label(flow,indexing?"Загрузка приложений…":"Ничего не найдено",14);
   }else{
    var visible=VisibleStartPins(saved);
    if(folder=="")foreach(var name in folders){
     var members=visible.Where(x=>x.folder==name).ToList();
     Button tile=null;tile=ActionButton(grid,"",()=>expand(tile,name,true));
     tile.Style=tileStyle;
     FolderTile(tile,name,members);
     var menu=LaunchMenu(w);
     LaunchAction(menu,"\uE8B7","Открыть",()=>expand(tile,name,true));
     LaunchAction(menu,"\uE8A5","Закрепить файл…",()=>chooseFiles(name));
     LaunchAction(menu,"\uE8AC","Переименовать",()=>editFolder(name,null));
     LaunchAction(menu,"\uE74D",members.Count==0?"Удалить пустую папку":"Разобрать папку",()=>{
      ChangeFolder(saved,folders,name,"");commit();
     });
     tile.ContextMenu=menu;wire(tile,new Entry{title=name},false);
    }
    var pins=visible.Where(x=>x.folder==folder&&!String.IsNullOrWhiteSpace(x.title)).ToList();
    if(folder==""&&folders.Count==0&&pins.Count==0&&!p.data.ContainsKey("launcherPins")){heading.Text="Приложения";pins=source.Take(12).ToList();}
    if(saved.Count==0&&pins.Count>0){saved.AddRange(pins.Select(x=>x.CopyPin()));SyncOrder(order,saved,folders);}
    foreach(var entry in pins)add(grid,entry,false);
    if(folder==""&&folders.Count>0){
     tiles=tiles.OrderBy(x=>order.IndexOf(LaunchKey(x.Value))).ToList();
     grid.Children.Clear();foreach(var child in tiles)grid.Children.Add(child.Key);
    }
    if(pins.Count==0&&folders.Count==0)Label(flow,indexing?"Загрузка приложений…":"Закрепи приложения через меню правой кнопки.",14);
    if(folder==""&&LoadRecent()){
     int columns=Math.Min(6,grid.Columns);
     var recent=RecentTiles(saved).Take(columns).ToList();
     if(recent.Count>0){
      var header=Child(flow,new DockPanel{Margin=new Thickness(8,10,3,4)});
      var clearRecent=ActionButton(header,"Очистить",()=>{ClearRecent();refreshLaunch();});
      clearRecent.Height=28;clearRecent.FontSize=12;clearRecent.Padding=new Thickness(9,0,9,0);
      DockPanel.SetDock(clearRecent,Dock.Right);
      var recentHeading=Label(header,"Недавно открытые",16,true);
      recentHeading.VerticalAlignment=VerticalAlignment.Center;recentHeading.Margin=new Thickness(0);
      var recentRow=Child(flow,new UniformGrid{Columns=columns});
      foreach(var entry in recent)add(recentRow,entry,false);
     }
    }
    if(homeSection==1){
     var title=Label(flow,"Все приложения",16,true);title.Margin=new Thickness(8,15,0,7);
     if(grouped)SmartDirectory(flow,source,wideColumns,expandedCategories,add);
     else{
      var apps=source.ToList();
      if(apps.Count==0)Label(flow,indexing?"Загрузка приложений…":"Приложения не найдены",14);
      var directory=Child(flow,new UniformGrid{Columns=wideColumns});
      int shown=0;
      Button more=null;
      Action<int> append=end=>{
       while(shown<Math.Min(end,apps.Count))add(directory,apps[shown++],true);
       more.Visibility=V(homeLimit<apps.Count);
      };
      more=ActionButton(flow,"Показать ещё",()=>{homeLimit+=48;append(homeLimit);});
      // Bound the first pass by the viewport, with one extra row. Reserve
      // the remaining height so the scroll bar and column widths stay put.
      int pinRows=(grid.Children.Count+grid.Columns-1)/grid.Columns;
      int rows=Math.Max(1,1+(int)Math.Ceiling((height-150-pinRows*92)/60));
      append(w.IsVisible?homeLimit:Math.Min(homeLimit,rows*wideColumns));
      int remaining=Math.Min(homeLimit,apps.Count)-shown;
      if(remaining>0){
       var space=new Border{Height=60*((remaining+wideColumns-1)/wideColumns)};
       flow.Children.Insert(flow.Children.IndexOf(more),space);
       finishDirectory=()=>{
        if(launcher!=w||directory.Parent!=flow)return;
        flow.Children.Remove(space);
        append(homeLimit);
       };
      }
     }
    }else if(homeSection==0){
    var running=items.SelectMany(x=>x.windows.Where(h=>titles.ContainsKey(h.ToInt64())).Select(h=>new Entry{title=titles[h.ToInt64()],handle=h,pid=AuraNative.ProcessId(h),key=x.id,path=RunningPath(x.pin!=null?x.launch:null,x.package,x.path),appName=x.pin!=null?x.name:null})).Where(x=>!String.IsNullOrWhiteSpace(x.title)).ToList();
    if(running.Count>0){
     var sub=Label(flow,"Открытые окна",16,true);sub.Margin=new Thickness(8,15,0,7);
     var windows=Child(flow,new UniformGrid{Columns=width<490?1:2});
     foreach(var entry in running)add(windows,entry,true);
    }
    }
    if(reopen!=""&&folders.Contains(reopen)){
     var anchorTile=tiles.FirstOrDefault(x=>x.Value.path==null&&x.Value.title==reopen).Key;
     if(anchorTile!=null){
      homeScroll.ScrollToVerticalOffset(homeOffset);layers.UpdateLayout();
      expand(anchorTile,reopen,false);
      if(opener!=null)scroll.ScrollToVerticalOffset(insideOffset);
     }
    }
   }
  };
  input.TextChanged+=delegate{if(w==launcher){limit=48;refreshLaunch();}};
  input.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Enter){e.Handled=true;if(choosing)finish();else if(all&&UseStartCategories(C,all,homeSection,input.Text.Trim(),choosing))scroll.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));else run(first);}else if(e.Key==Key.Down){e.Handled=true;scroll.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));}};
  w.Closed+=delegate{
   if(launcher!=w)return;
   launcher=null;launchBar=null;refreshLaunch=null;catalogReady=null;launchImages.Clear();retriedArtwork.Clear();failedArtwork.Clear();
   if(!b.closed&&!ending){b.Btn("Start").ClearValue(Control.BackgroundProperty);b.Wings();Defer("После Пуска VeloraBar",40,UpdateActive,true);}
  };
  w.Deactivated+=delegate{Defer("Скрыть Пуск VeloraBar",125,()=>{
   if(launcher==w&&!w.IsActive&&!repairing)CloseLauncher();
  },true);};
  w.ContentRendered+=delegate{
   if(launcher!=w)return;
   var elapsed=life.ElapsedMilliseconds;
   lastStartTiming=requested<0?"Пуск · кнопка · до отрисовки "+(elapsed-started)+" мс":
    "Пуск · Win · до отрисовки "+(elapsed-requested)+" мс, из них в очереди "+(started-requested)+" мс";
   ui.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
    if(ending||launcher!=w)return;
    if(finishDirectory!=null){var finishPage=finishDirectory;finishDirectory=null;finishPage();}
    if(!checking){IndexLaunch();SyncWindowsStart();}
   }));
  };
  if(checking&&!measuringStart){
   folders.Clear();folders.Add("Проверка");
   saved.Clear();order.Clear();
   for(int i=0;i<12;i++)saved.Add(new Entry{path=@"C:\AuraTest"+i+".lnk",title="Тест "+i,folder="Проверка"});
   SyncOrder(order,saved,folders);
  }
  refreshLaunch();
  // Resolve the anchor once. Layout changes during activation must not move the first frame.
  b.w.UpdateLayout();
  var startButton=b.Btn("Start");
  int startCenter=!p.On("LauncherCentered")&&startButton.IsVisible?(int)startButton.PointToScreen(new Point(startButton.ActualWidth/2,0)).X:area.Left+area.Width/2;
  var initial=StartBounds(area.Left,area.Right,floor,startCenter,width,height,scale);
  w.Left=initial[0]/scale;w.Top=initial[1]/scale;
  var handle=new WindowInteropHelper(w).EnsureHandle();
  Action place=()=>{
   double dpi=HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice.M11;
   var box=StartBounds(area.Left,area.Right,floor,startCenter,width,height,dpi);
   AuraDesk.Place(handle,box[0],box[1],box[2],box[3]);
  };
  place();
  w.Show();
  if(launcher!=w)return;
  // Commit focus, DPI and layout while the native window is still invisible.
  w.Activate();input.Focus();
  w.UpdateLayout();place();
  if(launcher!=w)return;
  if(smooth)FadeLauncher(shell);
  w.Opacity=1;
  if(checking&&!measuringStart){
   w.UpdateLayout();
   var probe=tiles[0].Key;
   probe.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   w.UpdateLayout();
   if(opener!=probe||popup.Children.Count!=1||tiles.Count!=12||!probe.IsDescendantOf(root)||scroll==homeScroll)
    throw new InvalidDataException("Папка в меню VeloraBar");
   dismiss();
   if(tiles[0].Key!=probe||scroll!=homeScroll||!root.IsEnabled)throw new InvalidDataException("Возврат к закреплённым");
   probe.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   saved[0].fileId="renamed-file";
   launchIndex=new StartIndex();
   launchIndex.Add(new Entry{path=@"C:\Новое имя.lnk",title="Новое имя",fileId="renamed-file"},true);
   catalogReady();w.UpdateLayout();
   if(opener==null||tiles.Count!=12||!Equals(tiles[0].Key.ToolTip,"Новое имя")||order.IndexOf(LaunchKey(saved[0]))!=1)
    throw new InvalidDataException("Обновление ярлыка внутри папки");
   dismiss();launchIndex=null;
   // Reproduce the two differently labelled Explorer tiles on the actual grid.
   saved.Add(new Entry{path=ExplorerExecutable,title="explorer"});
   saved.Add(new Entry{path=@"shell:AppsFolder\Microsoft.Windows.Explorer",title="File Explorer"});
   SyncOrder(order,saved,folders);
   catalogReady();w.UpdateLayout();
   var explorer=tiles.Where(t=>t.Value.target==ExplorerTarget).ToList();
   if(explorer.Count!=1||!Equals(explorer[0].Key.ToolTip,"Проводник"))
    throw new InvalidDataException("Дубли Проводника в закреплённых");
   foreach(string query in new[]{"Проводник","File Explorer","explorer"}){
    input.Text=query;w.UpdateLayout();
    if(tiles.Count(t=>t.Value.target==ExplorerTarget)!=1||Inspect<TextBlock>(flow).Count(t=>t.Text=="Проводник")!=1)
     throw new InvalidDataException("Проводник в поиске · "+query);
   }
   var originalCatalog=catalog;
   try{
    var utilities=new StartIndex();
    WindowsTool.Index(utilities);
    catalog=utilities.apps;
    input.Text="диспетчер устр";w.UpdateLayout();
    if(first==null||first.title!="Диспетчер устройств"||!tiles.Any(t=>t.Value==first))
     throw new InvalidDataException("Диспетчер устройств в поиске «Пуска»");
   }finally{catalog=originalCatalog;}
   input.Clear();w.UpdateLayout();
   CheckSearchDrag(input,layers,homeScroll,()=>tiles,bounds,beginDrag,dropTile);
   CheckStartLayout(input,homeScroll,()=>tiles,pinFiles,dismiss);
   CheckStartActions(ctx,prepareMenu,tiles[0].Key,folders);
  }

 }
}
