using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.Win32;

internal sealed partial class Aura {
 bool editing;
 static string Wallpaper{get{return Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","WallPaper","") as string??"";}}
 void ClockInfo(){
  string info=C.Rule("Info")?String.Join("   ·   ",new[]{temperature,charge,track}.Where(s=>!String.IsNullOrEmpty(s)&&s!="—")):"";
  AuraDepth.UpdateInfo(info);
  if(plain!=null){
   var rows=(StackPanel)plain.Content;
   ((TextBlock)rows.Children[0]).Text=DateTime.Now.ToString("HH:mm");
   ((TextBlock)rows.Children[1]).Text=DateTime.Now.ToString("dddd, d MMMM",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
   ((TextBlock)rows.Children[2]).Text=info;rows.Children[2].Visibility=V(info.Length>0);
  }
 }
 void ToggleClock(){
  if(plain!=null){plain.Close();return;}
  plain=Frame("Часы",278);plain.Topmost=false;plain.ShowActivated=false;
  var rows=new StackPanel{Margin=new Thickness(10)};plain.Content=rows;
  Label(rows,"",50,true).TextAlignment=TextAlignment.Center;
  Label(rows,"").TextAlignment=TextAlignment.Center;
  var info=Label(rows,"",12);info.TextAlignment=TextAlignment.Center;info.TextWrapping=TextWrapping.NoWrap;info.TextTrimming=TextTrimming.CharacterEllipsis;
  plain.MouseLeftButtonDown+=delegate{plain.DragMove();AuraDepth.Refresh();};
  plain.MouseRightButtonUp+=delegate{plain.Close();};
  plain.Closed+=delegate{plain=null;AuraDepth.SetDisplays(C.On("MirrorClock",false),null);};
  plain.Top=27;plain.Left=(SystemParameters.PrimaryScreenWidth-278)/2;
  ClockInfo();plain.Show();AuraDepth.SetDisplays(C.On("MirrorClock",false),plain);
 }
 void DepthEditor(){
  bool live=false;
  foreach(string name in new[]{"wallpaper32","wallpaper64","wallpaper_engine"})foreach(var proc in Process.GetProcessesByName(name)){live=true;proc.Dispose();}
  var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
  settings.Topmost=false;
  try{new AuraDepth().Edit(settings,ResourceFile("Depth.xaml"),demo?"":DepthFile,new[]{Wallpaper,cache},live,bars.First(b=>b.primary).w,plain);}
  finally{if(settings!=null)settings.Topmost=settings.IsActive;}
 }
 void Stats(FrameworkElement target){
  var list=Card(target,"Нагрузка",356);if(list==null)return;
  var host=card;
  var live=memory.NewInterval();
  var muted=Paint("#C1C5D6");
  var accent=Paint(Accent);
  Func<Panel,string,double,TextBlock> text=(parent,value,size)=>Child(parent,new TextBlock{
   Text=value,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis
  });
  Func<Panel,bool,StackPanel> section=(parent,tinted)=>{
   var box=Child(parent,new Border{Margin=new Thickness(2,2,2,8),Padding=new Thickness(15,12,15,12),
    Background=Paint(tinted?Accent:"#FFFFFF",tinted?.105:.048),CornerRadius=new CornerRadius(15)});
   var body=new StackPanel();box.Child=body;return body;
  };
  var app=section(list,true);
  var header=Child(app,new DockPanel());
  var more=Mini(header,"\uE70D","Показать расход памяти по процессам",()=>{});
  more.Width=28;more.Background=Brushes.Transparent;DockPanel.SetDock(more,Dock.Right);
  var title=text(header,"VeloraBar",15);title.FontWeight=FontWeights.SemiBold;title.Foreground=accent;
  Func<Panel,string,TextBlock> metric=(parent,name)=>{
   var col=Child(parent,new StackPanel());
   text(col,name,12).Foreground=muted;
   var val=text(col,"…",20);val.FontWeight=FontWeights.SemiBold;
   val.Margin=new Thickness(0,2,0,0);return val;
  };
  var pair=Child(app,new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,8,0,2)});
  var cpu=metric(pair,"Процессор");var ram=metric(pair,"Память");
  var detail=Label(app,"",12);detail.Foreground=muted;detail.Margin=new Thickness(0,10,0,0);detail.Visibility=Visibility.Collapsed;
  more.Click+=delegate{
   bool show=detail.Visibility!=Visibility.Visible;detail.Visibility=V(show);
   more.Content=show?"\uE70E":"\uE70D";more.ToolTip=show?"Скрыть подробности":"Показать расход памяти по процессам";
   System.Windows.Automation.AutomationProperties.SetName(more,(string)more.ToolTip);
  };
  var machine=section(list,false);
  text(machine,"Весь компьютер",15).FontWeight=FontWeights.SemiBold;
  Func<string,Action<string>> meter=name=>{
   var line=Child(machine,new DockPanel{Margin=new Thickness(0,11,0,6)});
   var value=text(line,"…",13);value.FontWeight=FontWeights.SemiBold;DockPanel.SetDock(value,Dock.Right);
   text(line,name,13).Foreground=muted;
   var track=Child(machine,new Border{CornerRadius=new CornerRadius(3),Height=5,Background=Paint("#FFFFFF",.10)});
   var fill=new Border{Background=accent,CornerRadius=new CornerRadius(3),Width=0,HorizontalAlignment=HorizontalAlignment.Left};
   track.Child=fill;double fraction=0;
   track.SizeChanged+=delegate{fill.Width=track.ActualWidth*fraction;};
   return reading=>{
    value.Text=reading;
    double number;
    fraction=Double.TryParse((reading??"").TrimEnd('%'),out number)?Math.Min(1,Math.Max(0,number/100)):0;
    fill.Width=track.ActualWidth*fraction;
   };
  };
  var totalCpu=meter("Процессор");var totalRam=meter("Оперативная память");var gpu=meter("Графика 3D");
  Child(machine,new Border{Height=1,Background=Paint("#FFFFFF",.09),Margin=new Thickness(0,16,0,11)});
  var rates=Child(machine,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
  var down=metric(rates,"↓  Приём");var up=metric(rates,"↑  Передача");
  down.FontSize=up.FontSize=15;
  Action update=null;update=()=>{
   if(host!=card)return;
   bool ok=live.Sample();var s=AuraDesk.Sample(true);
   cpu.Text=!ok?"—":live.Cpu<0?"…":live.Cpu.ToString("F1")+"%";
   ram.Text=ok?String.Format("{0:F1} МБ",live.DisplayTotal/1048576d):"—";
   ram.ToolTip=live.Metric;
   detail.Text=live.Metric+"\n"+live.Breakdown()+(live.IsPrivate?String.Format("\nС общими страницами   {0:F1} МБ",live.TotalBytes/1048576d):"");
   totalCpu(s[0]);totalRam(s[1]);gpu(s[2]);down.Text=s[3];up.Text=s[4];
   Defer("Статистика",1200,update,true);
  };
  update();
  var taskManager=ActionButton(list,"Диспетчер задач",()=>{CloseCard();Open("taskmgr.exe");});
  taskManager.Margin=new Thickness(2,0,2,0);taskManager.FontSize=13;
 }
 void Hub(FrameworkElement target){
  var body=Card(target,"Центр управления",382);if(body==null)return;
  var bar=bars.FirstOrDefault(b=>b.w==Window.GetWindow(target));
  var tiles=Child(body,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
  var hub=card;
  Func<Action,Action> next=run=>()=>{CloseCard();Post(()=>{
   if(ending||card!=null||!target.IsLoaded)return;
   try{run();}catch(Exception ex){Log(ex);Error(ex.Message);}
  });};
  Action<Panel,string,string,string,Action> shortcut=(parent,code,title,detail,run)=>{
   var button=ActionButton(parent,"",()=>{
    if(card!=hub)return;
    run();if(card==hub)CloseCard();
   });
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   button.Padding=new Thickness(12,10,12,10);
   HintButton(button,title);
   var line=new DockPanel();button.Content=line;
   var icon=Glyph(code,17);icon.Foreground=Paint(Accent);
   Child(line,new Border{Child=icon,Background=Paint(Accent,.12),Width=32,Height=32,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,10,0)});
   if(detail==null){
    var arrow=Child(line,Glyph("\uE76C",11));arrow.Opacity=.6;DockPanel.SetDock(arrow,Dock.Right);
    Single(line,title,14);
   }else{
    var labels=Child(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
    Single(labels,title,14,true);
    var sub=Single(labels,detail,12);sub.Opacity=.68;sub.Margin=new Thickness(0,3,0,0);
   }
  };
  shortcut(tiles,"\uE767","Звук","Микшер и вход",next(()=>Sound(target)));
  shortcut(tiles,"\uE701","Сеть","Wi-Fi и Ethernet",next(()=>Network(target)));
  shortcut(tiles,"\uE702","Bluetooth","Устройства",next(()=>QuickControls(target,QuickPage.Bluetooth)));
  shortcut(tiles,"\uE706","Экран","Яркость и частота",next(()=>QuickControls(target,QuickPage.Display)));
  Child(body,new Border{Height=1,Margin=new Thickness(6,10,6,10),Background=Paint("#22FFFFFF")});
  shortcut(body,"\uE72E","Микрофон и камера",null,next(()=>PrivacyCard(target)));
  shortcut(body,"\uE70F","Редактор панели",null,next(()=>Settings(0,bar)));
  shortcut(body,"\uE9D9","Диспетчер задач",null,()=>Open("taskmgr.exe"));
  shortcut(body,"\uE7F4","Показать рабочий стол",null,next(()=>{dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));shell.ToggleDesktop();}));
 }
 void SwitchIcons(){
  MarkIcons(false);
  if(!AuraDesk.ToggleDesktopIcons())Error("Проводник не ответил на запрос.");
  Defer("Значки",170,()=>{foreach(var bar in bars)bar.Time();});
 }
 sealed partial class Bar {
  internal void ShowVolumeLevel(int percent){
   percent=Math.Max(0,Math.Min(100,percent));
   Txt("LevelText").Text=percent+"%";
   E("LevelFill").Width=E("LevelTrack").Width*percent/100d;
   Show("VolumeHud",true);
  }
  void Click(string name,Action action){Btn(name).Click+=delegate{try{action();}catch(Exception e){Log(e);Error(e.Message);}};}
  ContextMenu PanelMenu(Point point){
   var menu=new ContextMenu{MinWidth=266};
   var row=Find<StackPanel>("Apps");
   double edge;
   int slot=row.IsVisible&&point.X>=0&&point.X<=row.ActualWidth&&point.Y>=0&&point.Y<=row.ActualHeight
    ?InsertionSlot(row,point.X,out edge):-1;
   var before=slot>=0&&slot<a.items.Count?a.items[slot]:null;
   Action section=()=>menu.Items.Add(new Separator{Style=(Style)w.Resources["PanelMenuRule"]});
   Menu(menu,"Редактировать панель",()=>a.Settings(0,this),"\uE70F");
   Menu(menu,"Профили оформления",()=>a.Settings(6,this),"\uE790");
   Menu(menu,"Закрепить приложение…",a.AddPin,"\uE718");
   Menu(menu,"Добавить разделитель",()=>a.Divider(before,false),"\uE8A7");
   section();
   Menu(menu,"Буфер обмена",()=>AuraNative.ShellShortcut(0),"\uE77F");
   Menu(menu,"Рабочие столы",AuraNative.TaskView,"\uE7C4");
   Menu(menu,"Предыдущий рабочий стол",()=>AuraNative.ShellShortcut(-1),"\uE72B");
   Menu(menu,"Следующий рабочий стол",()=>AuraNative.ShellShortcut(1),"\uE72A");
   section();
   Menu(menu,"Диспетчер задач",()=>Open("taskmgr.exe"),"\uE9D9");
   Menu(menu,"Параметры Windows",()=>Open("ms-settings:taskbar"),"\uE713");
   section();
   if(!a.demo&&Startup)Menu(menu,"Выйти до следующего входа",a.Quit,"\uE8BB");
   Menu(menu,a.demo?"Завершить проверку":"Вернуть панель Windows",()=>{if(!a.demo)Startup=false;a.Quit();},"\uE7E2");
   return menu;
  }
  ToolTip powerTip;
  void Wire(){
   WireInsertion();
   Click("Settings",()=>a.OpenSettings(this));Click("Stats",()=>a.Stats(E("Stats")));
   Click("Hub",()=>a.Hub(E("Hub")));Click("Add",a.AddPin);Click("CalendarButton",()=>a.Calendar(E("CalendarButton")));
   var quick=Btn("Network");
   Click("Network",()=>{
    HoldPanel(500);
    a.QuickControls(quick);
   });
   quick.PreviewMouseRightButtonUp+=(sender,e)=>{
    e.Handled=true;
    a.CloseCard();
    var menu=new ContextMenu();
    Menu(menu,"Микшер звука",()=>a.Sound(quick),"\uE767");
    Menu(menu,"Сеть и интернет",()=>a.Network(quick),"\uE701");
    Menu(menu,"Bluetooth",()=>a.QuickControls(quick,QuickPage.Bluetooth),"\uE702");
    Menu(menu,"Экран",()=>a.QuickControls(quick,QuickPage.Display),"\uE706");
    Menu(menu,"Заряд устройств",()=>a.BatteryCard(quick),"\uE83F");
    if(a.devices.ContainsKey("computer")){
     string[] modes={"Экономия энергии","Сбалансированный","Макс. производительность"};
     var choices=new MenuItem[modes.Length];
     for(int i=0;i<modes.Length;i++){
      int mode=i;
      Menu(menu,modes[i],async ()=>{
       if(a.demo||a.laptopModes.Busy)return;
       var message=await a.laptopModes.Select(mode);
       if(a.ending||closed||!quick.IsLoaded)return;
       if(message=="")message=(await LaptopPower.Query(AuraSystemBattery.Plugged())).Hint;
       if(a.ending||closed||!quick.IsLoaded)return;
       if(powerTip!=null)powerTip.IsOpen=false;
       if(message!=""){
        powerTip=new ToolTip{Content=message,PlacementTarget=quick,StaysOpen=true,IsOpen=true};
        a.Defer("Режим питания "+key,3500,()=>{powerTip.IsOpen=false;powerTip=null;},true);
       }
      });
      choices[i]=(MenuItem)menu.Items[menu.Items.Count-1];
     }
     menu.Opened+=async delegate{
      int current=a.demo?1:(await LaptopPower.Query(AuraSystemBattery.Plugged())).Selected;
      if(menu.IsOpen&&current>=0)choices[current].Tag="\uE73E";
     };
     Menu(menu,"Параметры питания",()=>{if(!a.demo)Open("ms-settings:powersleep");},"\uE713");
    }
    ShowMenu(menu,quick);
   };
   Click("Devices",()=>a.BatteryCard(E("Devices")));Click("Weather",()=>a.Forecast(E("Weather")));
   Click("Recycle",()=>Open("explorer.exe","shell:RecycleBinFolder"));
   Click("DesktopIcons",a.SwitchIcons);Click("TrayArrow",()=>a.Overflow(this));
   Btn("TrayArrow").PreviewMouseLeftButtonDown+=(s,e)=>{
    if(a.editing)return;
    e.Handled=true;
    // Explorer can dismiss on mouse-down before Button.Click fires on release.
    a.Overflow(this);
   };
   Btn("TrayArrow").PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;Open("ms-settings:taskbar");};
   Click("Start",()=>{if(c.On("AuraStart")&&!a.windowsPanel){a.ToggleLauncher(this);return;}var result=AuraShell.ToggleStart(h,false,false);if(result!="Requested"&&result!="Closed")AuraNative.StartMenu();a.ShellChanged();});
   Click("Language",()=>a.ChangeLanguage(this));
   Click("Media",()=>a.Player(E("Media")));Click("BarPlay",()=>a.Transport("play"));
   Click("BarVolume",()=>a.VolumeCard(E("BarVolume")));
   int masterWheel=0,playerWheel=0;
   Click("BarNext",()=>a.Transport("next"));Click("BarBack",()=>a.Transport("back"));
   foreach(string id in new[]{"TrackLine","CompactLine"})E(id).PreviewMouseLeftButtonDown+=(s,e)=>{
    var line=(FrameworkElement)s;
    if(a.seeking&&line.ActualWidth>0){e.Handled=true;a.Transport("seek",e.GetPosition(line).X/line.ActualWidth);}
   };
   w.PreviewMouseWheel+=(s,e)=>{
    if(a.SettingsVisible&&a.page==0&&a.part==1&&!a.emptySearch&&Separate){
     string part=E("QuickWrap").IsMouseOver?"Quick":E("TrayWrap").IsMouseOver?"Tray":"Center";
     string prop=key+":"+part+":height";
     c.studio[prop]=Math.Max(46,Math.Min(height,Profile.Number(c.studio,prop,look.BlockHeight,46,height)+Math.Sign(e.Delta)));
     Style();a.SelectBlock(this,part);e.Handled=true;return;
    }
    bool player=E("PlayerCapsule").IsMouseOver;
    if(player?!c.On("PlayerWheel"):!E("Sound").IsMouseOver||!c.On("WheelVolume"))return;
    e.Handled=true;
    int steps=player?Profile.WheelSteps(ref playerWheel,e.Delta):Profile.WheelSteps(ref masterWheel,e.Delta);
    if(steps==0)return;
    try{
     int v;
     if(player){
      int now=a.PlayerVolume(-1);if(now<0)return;
      v=a.PlayerVolume(Math.Max(0,Math.Min(100,now+steps)));if(v<0)return;
     }else v=AuraAudio.Adjust(steps);
     ShowVolumeLevel(v);
     a.Defer("Громкость "+key,850,()=>Show("VolumeHud",false),true);}catch{}
   };
   E("ScreenDrop").Drop+=(s,e)=>{
    if(a.drag==null||!e.Data.GetDataPresent("VeloraBar.Item"))return;
    e.Handled=true;var wins=a.drag.windows;
    if(wins.Count==1)a.Move(wins[0],this);
    else{var menu=new ContextMenu();foreach(var ptr in wins)Menu(menu,a.titles[ptr.ToInt64()],()=>a.Move(ptr,this));ShowMenu(menu,w);}
   };
   string moving=null;Point origin=new Point();
   w.PreviewMouseLeftButtonDown+=(s,e)=>{
    if(E("Language").IsMouseOver)a.RememberInput(this);
    if(!a.editing)return;
    moving=Profile.Normal.Split(',','|').FirstOrDefault(name=>E(name).IsMouseOver);
    if(moving==null)return;
    origin=e.GetPosition(w);w.CaptureMouse();e.Handled=true;
   };
   w.PreviewMouseLeftButtonUp+=(s,e)=>{
    if(moving==null)return;
    string name=moving;moving=null;w.ReleaseMouseCapture();e.Handled=true;
    if((e.GetPosition(w)-origin).Length<SystemParameters.MinimumHorizontalDragDistance){
     if(name=="Language")a.ChangeLanguage(this);
     if(name=="TrayArrow")a.Overflow(this);
     return;
    }
    double x=e.GetPosition(w).X;
    int lane=x<w.ActualWidth/3?0:x>2*w.ActualWidth/3?2:1;
    var parent=Find<Panel>(new[]{"Quick","MiddleTools","Tray"}[lane]);
    int index=parent.Children.OfType<FrameworkElement>().Where(f=>f.Name!=name).TakeWhile(f=>!f.IsVisible||e.GetPosition(f).X>=f.ActualWidth/2).Count();
    c.Move(name,lane,index);foreach(var b in a.bars)b.Style();a.SelectBlock(this,new[]{"Quick","Center","Tray"}[lane]);
   };
   w.LostMouseCapture+=delegate{if(!w.IsMouseCaptured)moving=null;};
   w.MouseRightButtonUp+=(s,e)=>{
    if(e.Handled)return;e.Handled=true;
    if(E("Language").IsMouseOver){Open("ms-settings:regionlanguage");return;}
    ShowMenu(PanelMenu(e.GetPosition(E("Apps"))),w);
   };
   if(a.demo)w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)a.Quit();};
  }
 }
}
