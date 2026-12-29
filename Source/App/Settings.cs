using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;
internal sealed partial class Aura {
 static readonly string[] widgetNames={"Hub","Stats","PlayerCapsule","Weather","Start","Apps","Add","TrayArrow","Language","Privacy","Network","Sound","PowerBox","Devices","Recycle","DesktopIcons","CalendarButton","Settings"};
 static readonly string[] widgetLabels={"Управление","Нагрузка","Музыка","Погода","Пуск","Приложения","Добавление","Трей","Раскладка","Микрофон и камера","Сеть","Звук","Батарея ноутбука","Заряд устройств","Корзина","Ярлыки","Часы","Настройки"};
 int page;string screen="main",block="Center";
 StackPanel content,nav;
 WrapPanel displayList;
 ScrollViewer view;
 TextBlock pageTitle,scope;
 TextBox search;
 Action refreshLoginStatus;
 bool enableRun,separateSettings;
 readonly List<Map> importedPins=new List<Map>();
 void ImportTaskbarPins(){
  int count=Profile.List(C.data,"pins").OfType<Map>().Count();
  ImportPins(C);
  importedPins.AddRange(Profile.List(C.data,"pins").OfType<Map>().Skip(count));
 }
 void MergeTaskbarPins(Profile live,Profile pending){
  // The panel remains interactive during editing. Only append newly imported
  // shortcuts to the current pins, never restore a stale copy of the layout.
  foreach(string key in new[]{"pins","layoutOrder"}){
   if(live.data.ContainsKey(key))pending.data[key]=live.data[key];
   else pending.data.Remove(key);
  }
  if(importedPins.Count==0)return;
  var pins=Profile.List(pending.data,"pins").OfType<Map>().ToList();
  var keys=new HashSet<string>(pins.Select(x=>PinKey(Profile.Get(x,"path"))));
  foreach(var pin in importedPins)if(keys.Add(PinKey(Profile.Get(pin,"path"))))pins.Add(pin);
  pending.data["pins"]=pins.ToArray();
 }
 void SelectBlock(Bar b,string id){
  if(settings==null)return;
  screen=b.key;block=id;search.Clear();Navigate(0,part==2?2:1);
 }
 bool SettingsVisible{get{return settings!=null&&settings.IsVisible&&settings.WindowState!=WindowState.Minimized;}}
 bool CanYieldSettings{get{return SettingsVisible&&!settings.IsActive&&settings.IsEnabled&&settings.OwnedWindows.Count==0;}}
 void OpenSettings(Bar origin){
  if(settings!=null&&settings.WindowState==WindowState.Minimized){
   CloseLauncher();CloseCard();settings.WindowState=WindowState.Normal;
   if(origin!=null&&page==0&&screen!=origin.key){screen=origin.key;RefreshPage();}
   settings.Activate();return;
  }
  Settings(0,origin);
 }
 void Settings(int section,Bar origin=null){
  CloseLauncher();
  CloseCard();
  int initial=section==4?2:section==1&&origin!=null?3:0;
  if(settings!=null){if(origin!=null)screen=origin.key;search.Clear();settings.WindowState=WindowState.Normal;settings.Activate();Navigate(section,initial);return;}
  screen=origin==null?"main":origin.key;
  draft=p.Copy();enableRun=Startup;importedPins.Clear();
  var area=SystemParameters.WorkArea;
  var w=settings=Frame("Настройки VeloraBar",Math.Min(1090,area.Width-18));
  w.SizeToContent=SizeToContent.Manual;w.Height=Math.Min(770,area.Height-18);w.WindowStartupLocation=WindowStartupLocation.CenterScreen;w.ShowInTaskbar=true;
  Action commit=()=>{
   bool startupBefore=Startup;
   var old=p;
   MergeTaskbarPins(old,draft);
   // Keep the controls bound to the draft, never to the saved snapshot.
   p=draft.Copy();
   try{if(!demo){if(startupBefore!=enableRun)Startup=enableRun;p.Save();}}
   catch{p=old;if(!demo&&startupBefore!=enableRun)Startup=startupBefore;throw;}
   if(!demo&&!checking){
    bool channel=old.On("TestReleases",false)!=p.On("TestReleases",false);
    if(channel&&resetChannel!=null)resetChannel();
    if(channel||old.On("AutoUpdates")!=p.On("AutoUpdates"))ScheduleUpdates();
    if(!old.On("CleanVersions",false)&&p.On("CleanVersions",false))ScheduleCleanup();
   }
   if(refreshLoginStatus!=null)refreshLoginStatus();
   if(importedPins.Count>0&&!checking&&!demo)StartChanged(false);
   importedPins.Clear();
   if(!p.On("RecentApps"))ClearRecent();
   if(p.On("StartSync")&&!old.On("StartSync")&&p.On("AuraStart")){IndexLaunch(true);SyncWindowsStart(true);}
  };
  SettingsLayout(w,commit);
  w.Activated+=delegate{w.Topmost=true;};
  w.Deactivated+=delegate{
   w.Topmost=false;
   // Foreground can briefly be null while a fullscreen game regains focus.
   Defer("Возврат из настроек",90,()=>{if(settings==w&&!w.IsActive)UpdateActive();},true);
  };
  w.StateChanged+=delegate{
   if(ending||settings!=w)return;
   editing=SettingsVisible&&page==0&&part==2&&!emptySearch;
   foreach(var bar in bars){
    if(!SettingsVisible)bar.EndEditingHold();
    bar.Style();bar.Music();
   }
   Defer("Видимость настроек",1,UpdateActive,true);
  };
  w.Closed+=delegate{
   refreshLoginStatus=null;importedPins.Clear();wallInfo=null;tabs=null;groups=null;displayList=null;settings=null;draft=null;editing=false;nav=null;content=null;view=null;search=null;scope=null;pageTitle=null;
   if(!ending)foreach(var bar in bars)bar.EndEditingHold();
   ApplySettings();
   Defer("Возврат из настроек",90,UpdateActive,true);
  };
  Navigate(section,initial);w.Show();w.Activate();foreach(var b in bars){b.Style();b.Music();}
 }
 void ApplySettings(){
   if(ending||checking)return;
   ApplyPanelMode();ConfigureWin();UpdateWall();Motion();Displays();StartMedia();Idle();Weather();Clock();SetBadges();Tasks(true);ScanDevices();
 }
 void Changed(){
  if(settings==null||checking)return;
  Defer("Предпросмотр",65,()=>{
   if(settings==null)return;
   Motion();Displays();PreviewMedia();Clock();Progress();Meter();SetBadges();
  },true);
 }
 void Hint(string text){var t=Label(content,text,13);t.Opacity=.72;t.LineHeight=20;}
 CheckBox Toggle(string title,string key,bool def=true,Map map=null,Panel owner=null){
  var source=map??C.options;
  var box=Child(owner??content,new CheckBox{Content=new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap},IsChecked=Profile.Flag(source,key,def)});
  box.Click+=delegate{source[key]=box.IsChecked==true;if(!checking&&key=="Adaptive")UpdateWall();Changed();};
  if(checking)CheckToggle(box,source,key);
  return box;
 }
 Slider SliderRow(string title,Map source,string key,int min,int max,int def,string suffix=""){
  var row=Child(content,new DockPanel{Margin=new Thickness(0,6,0,6)});
  var caption=Label(row,title);caption.Width=177;
  var val=Label(null,"",13,true);val.Foreground=Paint(Accent);val.TextAlignment=TextAlignment.Center;
  var badge=Child(row,new Border{CornerRadius=new CornerRadius(8),Width=78,Background=Paint(Accent,.1),Child=val,Margin=new Thickness(5,0,5,0)});
  DockPanel.SetDock(badge,Dock.Right);
  double initial=Profile.Number(source,key,Math.Max(min,Math.Min(max,def)),min,max);
  var s=Child(row,new Slider{Style=(Style)settings.FindResource("MediaSlider"),Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=initial,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,3,8,3)});
  val.Text=initial+suffix;s.ValueChanged+=delegate{source[key]=(int)s.Value;val.Text=s.Value+suffix;
   if(key!="Transparency")Changed();};
  if(checking)CheckSlider(s,source,key);
  return s;
 }
 void Transparency(string prefix,bool all){
  var studio=C.studio;
  string display=screen;
  int opacity=Profile.Number(studio,prefix+"alpha",C.ScreenDensity(display),0,100);
  var slider=SliderRow(all?"Прозрачность панели":"Прозрачность фона",new Map(),"Transparency",0,100,100-opacity,"%");
  System.Windows.Automation.AutomationProperties.SetName(slider,all?"Прозрачность панели":"Прозрачность фона");
  if(all){
   var restore=ActionButton(content,"Вернуть прозрачность стиля",()=>{
    C.RestoreDensity(display);RefreshPage();
   });
   restore.HorizontalAlignment=HorizontalAlignment.Right;
   restore.Padding=new Thickness(9,5,9,5);restore.FontSize=13;
  }
  TextBlock mixed=null;
  if(all&&separateSettings&&new[]{"Quick","Center","Tray"}.Any(k=>Profile.Number(studio,display+":"+k+":alpha",C.ScreenDensity(display),0,100)!=opacity))
   mixed=Label(content,"У блоков разная прозрачность. Показано значение выбранного блока.",12);
  slider.ValueChanged+=delegate{
   if(mixed!=null)mixed.Visibility=Visibility.Collapsed;
   int density=100-(int)slider.Value;
   if(all)foreach(var id in new[]{"Shell","Quick","Center","Tray"})studio[display+":"+id+":alpha"]=density;
   else studio[prefix+"alpha"]=density;
   foreach(var b in bars)if(b.key==display)b.PaintBackground();
  };
 }
 void Choice(string[] names,int selected,Action<int> change){
  var row=Child(content,new UniformGrid{Columns=names.Length>4?3:names.Length});
  for(int i=0;i<names.Length;i++){
   int index=i;
   var b=ActionButton(row,names[i],()=>{
    for(int k=0;k<row.Children.Count;k++)MarkChoice((Button)row.Children[k],k==index);
    change(index);Changed();
   });b.Padding=new Thickness(6,10,6,10);
   ChoiceFace(b,names,i);MarkChoice(b,i==selected);
   if(checking)choiceChecks[names[i]]=b;
  }
 }
 void RefreshPage(){
  if(settings==null)return;
  var offset=view.VerticalOffset;
  Page(page);view.ScrollToVerticalOffset(offset);
 }
 void ThemeChanged(){
  settings.Background=Paint(Surface);settings.Resources["Accent"]=Paint(Accent);
  UpdateWall();RefreshPage();Changed();
 }
 void Page(int i){
  if(settings==null)return;
  if(i!=page)part=0;
  refreshLoginStatus=null;wallInfo=null;emptySearch=false;page=i;editing=i==0&&part==2&&settings.WindowState!=WindowState.Minimized;displayList=null;
  pageTitle.Text=pages[i];groups.Children.Clear();view.ScrollToTop();BuildTabs();
  scope.Text=demo?"Демо · профиль не записывается":editing&&part==2?"Перетаскивай виджеты прямо на панели.":"«Готово» сохранит изменения   ·   Ctrl + S";
  foreach(var b in bars)b.Style();
  var s=C.studio;var o=C.options;
  switch(i){
   case 0:
    if(!checking&&!bars.Any(b=>b.key==screen))screen="main";
    var target=Child(groups,new StackPanel{Visibility=V(part<=2),Margin=new Thickness(0,0,0,10)});
    var display=displayList=Child(target,new WrapPanel());
    foreach(var bar in bars){
     var btn=ActionButton(display,bar.primary?"Основной монитор":"Дополнительный · "+bar.key.Replace(@"\\.\DISPLAY","Экран "),()=>{screen=bar.key;Page(0);});
     btn.Tag=bar.key;
     MarkChoice(btn,screen==bar.key);
    }
    var selectedBar=bars.Find(b=>b.key==screen);
    var look=C.Look(screen);
    separateSettings=selectedBar!=null?selectedBar.Separate:Profile.SeparateBlocks(look.Skin,false,false);
    int h=look.Height;
    string prefix=screen+":"+(separateSettings?block:"Shell")+":";
    if(separateSettings){
     Heading("Фон блока",1);
     var keys=new[]{"Quick","Center","Tray"};
     Choice(new[]{"Слева","По центру","Справа"},Array.IndexOf(keys,block),n=>{block=keys[n];Page(0);});
     SliderRow("Высота блока",s,prefix+"height",46,h,look.BlockHeight," пкс");
     SliderRow("Скругление",s,prefix+"radius",0,32,look.Radius," пкс");
    }else{
     Heading("Фон панели",1);
     Hint("У этого стиля единый фон. Настройки отдельных блоков сохраняются.");
    }
    if(separateSettings)Transparency(prefix,false);
    else ActionButton(content,"Настроить прозрачность панели",()=>Navigate(0,0));
    Heading("Цвет по обоям",1);
    var adaptive=Toggle("Подстраивать цвет панели под обои","Adaptive",false,s);
    var wallRow=Child(content,new DockPanel());
    var refresh=ActionButton(wallRow,"Обновить цвет",UpdateWall);
    DockPanel.SetDock(refresh,Dock.Right);
    wallInfo=Label(wallRow,"",13);wallInfo.Opacity=.8;
    refresh.IsEnabled=adaptive.IsChecked==true;
    adaptive.Click+=delegate{refresh.IsEnabled=adaptive.IsChecked==true;WallStatus();};
    WallStatus();
    Hint("Для всех мониторов · учитывает живые обои Wallpaper Engine. Если кадр недоступен, открой рабочий стол.");
    Heading("Оттенок панели",1);
    Choice(new[]{"Из темы","Индиго","Океан","Роза","Лес","Графит"},Profile.Number(s,screen+":hue",0,0,5),n=>{s[screen+":hue"]=n;RefreshPage();});
    bool main=screen=="main";
    Heading(main?"На основной панели":"На всех дополнительных панелях",2);
    var widgets=Child(content,new UniformGrid{Columns=2});
    for(int j=0;j<widgetNames.Length;j++){
     string name=widgetNames[j];if(name=="PowerBox"&&!devices.ContainsKey("computer")&&!checking)continue;if(name=="Settings"&&main||C.WindowsPanel&&Profile.SuppliedByWindows(name))continue;
     var widget=Toggle(widgetLabels[j],Profile.WidgetKey(main,name),C.WidgetDefault(main,name,screen),o,widgets);
     widget.Margin=widgets.Children.Count%2==1?new Thickness(0,1,13,1):new Thickness(13,1,0,1);
    }
    Heading("Другие параметры экрана",2);
    Toggle("Скрывать в полноэкранных приложениях",main?"FullHide":"ExtFullHide");
    if(!main&&!C.WindowsPanel){Toggle("Закреплённые приложения","ExtPins");Toggle("Окна со всех мониторов","ExtAll");Toggle("Скрывать штатную панель второго экрана","ExtHideNative");}
    ActionButton(content,"Вернуть исходный порядок элементов",()=>{C.Zones=Profile.Normal;Changed();});
    Heading("Стиль панели");
    if(!main&&selectedBar!=null){
     var split=Toggle("Свой стиль и размеры на этом экране",screen+":independent",false,s);
     split.Click+=delegate{C.InitializeScreen(screen);RefreshPage();};
    }
    bool linked=!main&&selectedBar!=null&&look.Prefix=="";
    if(linked)Hint("Стиль и размеры повторяют основной монитор. Цвет и прозрачность можно менять отдельно.");
    else{
    Choice(new[]{"Сплошной","Плавающий","Стекло","Компактный","Док","По окну"},look.Skin,n=>{look.Values[look.Prefix+"Skin"]=n;RefreshPage();});
    Hint(new[]{
     "Единый фон до края экрана.",
     "Отдельные блоки со скруглёнными углами.",
     "Полупрозрачная заливка со светлой кромкой. Ручная прозрачность сохраняется до сброса.",
     "Низкая панель с отдельной настройкой высоты. Скрытые элементы можно включить во вкладке «Виджеты».",
     "Скруглённые блоки с акцентным контуром. При наведении двигаются и соседние значки, если включена анимация.",
     "Панель становится сплошной, когда окно занимает рабочую область или весь экран. Каждый монитор учитывается отдельно."
    }[look.Skin]);
    if(main&&look.Skin==5&&bars.Any(b=>!b.primary&&b.skin!=5)){
     Hint("На дополнительных мониторах выбран отдельный стиль. Можно включить «По окну» и сохранить их размеры.");
     ActionButton(content,"Включить «По окну» на всех мониторах",()=>{
      foreach(var bar in bars.Where(b=>!b.primary)){
       var other=C.Look(bar.key);
       if(other.Prefix!="")other.Values[other.Prefix+"Skin"]=5;
      }
      RefreshPage();Changed();
     });
    }
    if(look.Skin==2){
     Choice(new[]{"Градиент","Акрил","Слюда · Mica"},look.Material,n=>{look.Values[look.Prefix+"Material"]=n;RefreshPage();});
     if(look.Material!=0){
      Hint("Системный фон Windows 11 22H2 и новее. Если прозрачность недоступна, останется градиент.");
      SliderRow("Видимость эффекта",look.Values,look.Prefix+"Strength",0,100,65,"%");
     }
     SliderRow("Насыщенность тона",look.Values,look.Prefix+"Saturation",0,180,100,"%");
    }
    Toggle("Менять фон на рабочем столе и в развёрнутом окне",look.Prefix+"Dynamic",false,look.Values);
    }
    Heading("Прозрачность · выбранный монитор");
    Transparency(prefix,true);
    Hint("0 % — сплошной фон, 100 % — прозрачный. Для отдельных блоков открой «Фон и блоки».");
    if(!linked){
    Heading("Размеры");
    SliderRow("Высота панели",look.Values,look.HeightKey,48,76,look.Height," пкс");
    if(look.Skin!=0&&look.Skin!=3){
     SliderRow("Отступ снизу",look.Values,look.Prefix+"BottomGap",0,32,8," пкс");
     Toggle("Объединять блоки, если мало места",look.Prefix+"Merge",true,s);
    }
    }

    Heading("Видимость панели",3);
    Toggle("Автоматически скрывать панель","AutoHide",false);
    Toggle("Показывать боковые виджеты при наведении","Minimal",false,s);
    Toggle("Показывать панель на дополнительных мониторах","ExtraScreens");
    if(!demo){
     Heading("Совместимость с Windows",3);
     var stock=Toggle("Штатная панель Windows с виджетами VeloraBar","WindowsPanel",false,C.data);
     stock.Click+=delegate{RefreshPage();};
     Hint(C.WindowsPanel?"Пуск, приложения, язык и трей остаются в Windows. Виджеты VeloraBar займут строку выше. Режим применится по кнопке «Готово».":"VeloraBar заменяет панель Windows. Переключение режима применится по кнопке «Готово».");
    }
    break;
   case 1:
    Heading("Значки приложений");
    SliderRow("Размер",C.data,"iconSize",20,30,25," пкс");
    SliderRow("Интервал слева",o,"LeftGap",0,10,1," пкс");
    SliderRow("Интервал по центру",o,"Gap",0,10,2," пкс");
    SliderRow("Интервал справа",o,"RightGap",0,10,1," пкс");
    Toggle("Рамка активного приложения","TileOutline",false);Toggle("Количество окон на значке","Badges");
    SliderRow("Скругление значка",o,"TileRadius",0,20,10," пкс");
    Heading("Полоска под значком");
    int mode=C.N("MarkMode",0,0,3);
    Slider activeLength=null,otherLength=null,thickness=null;
    Action<int> showLengths=n=>{
     ((FrameworkElement)activeLength.Parent).Visibility=V(n==0||n==2);
     ((FrameworkElement)otherLength.Parent).Visibility=V(n==0);
     ((FrameworkElement)thickness.Parent).Visibility=V(n==0||n==2);
    };
    Choice(new[]{"Все открытые","Точки","Только активное","Скрыть"},mode,n=>{o["MarkMode"]=n;showLengths(n);});
    activeLength=SliderRow("Активное окно",o,"MarkWidth",4,36,20," пкс");
    otherLength=SliderRow("Фоновые окна",o,"InactiveMarkWidth",4,36,6," пкс");
    thickness=SliderRow("Толщина",o,"MarkHeight",1,5,2," пкс");
    showLengths(mode);
    Heading("Движение при наведении",1);
    Toggle("Включить движение", "motion",true,C.data);
    Choice(new[]{"Подскок","Масштаб","Пульс","Наклон","Подъём","Без эффекта"},C.N("IconEffect",0,0,5),n=>o["IconEffect"]=n);
    SliderRow("Длительность",o,"Duration",60,400,155," мс");
    SliderRow("Подъём значка",o,"Lift",0,5,4," пкс");
    SliderRow("Увеличение",o,"ZoomPct",0,24,15,"%");
    Heading("Запуск и перестановка",1);
    var launch=Child(content,new CheckBox{Content="Подсветка при запуске закреплённого приложения",IsChecked=C.N("LaunchEffect",0,0,5)!=5});
    launch.Click+=delegate{o["LaunchEffect"]=launch.IsChecked==true?0:5;Changed();};
    if(checking){
     object previous;bool had=o.TryGetValue("LaunchEffect",out previous);
     foreach(bool on in new[]{false,true}){
      launch.IsChecked=on;launch.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
      if(C.N("LaunchEffect",-1,0,5)!=(on?0:5))throw new InvalidDataException("LaunchEffect");
     }
     if(had)o["LaunchEffect"]=previous;else o.Remove("LaunchEffect");
     launch.IsChecked=C.N("LaunchEffect",0,0,5)!=5;controlsChecked.Add("LaunchEffect");
    }
    Toggle("Плавно сдвигать значки при изменении списка","Flow",true,s);
    Heading("Предпросмотр окон",2);
    var hover=Toggle("Миниатюры при наведении","Hover");
    var delay=SliderRow("Задержка",o,"HoverWait",100,1200,300," мс");
    ((FrameworkElement)delay.Parent).SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsChecked"){Source=hover});
    Toggle("Показывать окно на экране без переключения","WindowLook");
    Hint("Для одного окна задержи курсор на значке. Для нескольких — на нужной миниатюре. Щелчок откроет окно.");
    Toggle("Сдвигать миниатюру, если её перекрыл системный «Пуск»","StartPreviewFit");
    Hint("Сначала карточка появляется над значком. При перекрытии VeloraBar ищет свободное место рядом с меню на этом же экране.");
    Heading("Кнопки звонка Discord",2);
    Choice(new[]{"Без камеры","С камерой"},C.N("DiscordButtons",4,3,4)-3,n=>o["DiscordButtons"]=3+n);
    Hint("Цвет кнопок отражает последнее нажатие в VeloraBar. Раскладка должна совпадать с кнопками Discord в Windows.");
    Heading("Меню «Пуск»",3);
    Toggle("Открывать меню VeloraBar кнопкой «Пуск»","AuraStart");
    Toggle("Открывать меню VeloraBar также клавишей Win","WinLauncher");
    Toggle("Открывать «Пуск» по центру экрана","LauncherCentered");
    Hint("В режиме замены панели одиночная Win открывает и закрывает «Пуск» VeloraBar. Отключи второй переключатель для системного меню.");
    Toggle("Получать закрепления из «Пуска» Windows","StartSync");
    Hint("Windows передаёт список и порядок приложений. Свои папки и перемещения сохраняются в VeloraBar. Нажми F5 в «Пуске», чтобы обновить список.");
    SliderRow("Значков в ряду «Пуска»",o,"StartColumns",4,8,6);
    Hint("На узких экранах сетка адаптируется к ширине меню. Кнопка «Файл» в «Пуске» закрепляет документы.");
    Hint("Под закреплёнными приложениями");
    Choice(new[]{"Открытые окна","Все приложения","Скрыть"},C.N("StartSection",0,0,2),n=>o["StartSection"]=n);
    Toggle("Показывать недавно открытые приложения","RecentApps");
    Toggle("Группировать все приложения по категориям","SmartFolders",false);
    Hint("Список хранится только на этом компьютере. Отключение удалит историю после сохранения. Для работы нужен учёт запусков приложений в Windows.");
    Heading("Папки приложений",3);
    ActionButton(content,"Добавить значки с панели задач Windows",()=>{ImportTaskbarPins();Hint("После сохранения будет закреплено приложений — "+Profile.List(C.data,"pins").Length);});
    Hint("Укажи названия через запятую. Выбери папку правой кнопкой на закреплённом значке.");
    var names=Child(content,new TextBox{Text=Profile.Get(s,"Folders"),MaxLength=160});names.TextChanged+=delegate{s["Folders"]=names.Text;};
    break;
   case 2:
    Heading("Автоматические изменения панели");
    Toggle("Больше прозрачности на рабочем столе","Desktop",false,s);
    Toggle("Плотнее фон при открытом браузере","Browser",false,s);
    Toggle("Раскрывать плеер при воспроизведении","Music",false,s);
    Toggle("Приглушать панель с 22:00 до 07:00","Night",false,s);
    var gameToggle=Toggle("Сокращать эффекты и фоновые запросы в полноэкранном режиме","QuietGame",true,s);
    gameToggle.IsChecked=C.On("GameMode")&&C.Rule("QuietGame",true);
    gameToggle.Click+=delegate{o["GameMode"]=gameToggle.IsChecked==true;};
    Heading("Рабочий стол");
    Toggle("Временно скрывать ярлыки при бездействии","AutoIcons",false,s);
    SliderRow("Время ожидания",s,"Idle",1,60,5," мин");
    Hint("Работает после сохранения. Проводник меняет видимость ярлыков. Файлы и пути остаются на месте.");
    break;
   case 3:
    Heading("Плеер");
    Choice(new[]{"Трек и артист","Одна строка","Обложка"},C.N("PlayerMode",0,0,2),n=>o["PlayerMode"]=n);
    Toggle("Скрывать пустой плеер рядом с погодой","SmartMedia");Toggle("Градиент по обложке","CoverColor");
    Toggle("Позиция трека и перемотка","Progress",true,s);
    Toggle("Искать недостающие обложки в iTunes и Deezer","AutoArt",false);
    Hint("При включении поиска название и исполнитель передаются сервисам только для треков без обложки.");
    Toggle("Менять громкость плеера колёсиком над треком","PlayerWheel");
    Toggle("Показывать индикатор во время воспроизведения","AudioMeter",false);
    Choice(new[]{"Полосы","Волна","Точки"},Profile.Number(s,"Visual",0,0,2),n=>s["Visual"]=n);
    Heading("Звук");
    Toggle("Менять общую громкость колёсиком над значком звука","WheelVolume");
    Hint("Один шаг колёсика меняет громкость на 1%.");
    string app=Profile.Get(s,"App");
    Hint(app==""?"Весь звук · пять частот. Выбери источник кнопкой с диаграммой в микшере.":"Амплитуда приложения   ·   "+app);
    if(app!="")ActionButton(content,"Вернуть весь звук",()=>{s["App"]="";Page(3);Changed();});
    break;
   case 4:
    Heading("Дата и время");
    Toggle("Секунды на панели","ClockSeconds",false);Toggle("Дата на основной панели","SeeDate");Toggle("Дата на дополнительных экранах","ExtDate");
    Heading("Часы на обоях",1);
    Toggle("Дублировать часы рабочего стола на других экранах","MirrorClock",false);
    Toggle("Погода, заряд и трек под часами","Info",false,s);
    Hint("Эти действия применяются сразу. Можно сохранить три варианта контура под разные обои.");
    ActionButton(content,"Редактор часов с глубиной",()=>{DepthEditor();Page(4);});
    ActionButton(content,plain==null?"Показать обычные часы":"Скрыть обычные часы",()=>{ToggleClock();Page(4);});
    var slots=Child(content,new UniformGrid{Columns=3});
    for(int k=1;k<=3;k++){
     string file=Path.Combine(Profile.Home,"depth-layout-"+k+".xml");
     var column=Child(slots,new StackPanel());
     var use=ActionButton(column,"Вариант "+k,()=>AuraDepth.CopyLayout(file,DepthFile,true));use.IsEnabled=!demo&&File.Exists(file);
     ActionButton(column,"Сохранить",()=>{
      if(File.Exists(file)&&MessageBox.Show(settings,"Перезаписать вариант?","Часы",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
      AuraDepth.CopyLayout(DepthFile,file,false);use.IsEnabled=true;
     }).IsEnabled=!demo&&File.Exists(DepthFile);
    }
    Heading("Погода на панели",2);
    ActionButton(content,"Показать или скрыть виджет погоды по мониторам…",()=>{search.Clear();Navigate(0,2);});
    City(content);break;
   case 5:
    Heading("Предупреждения о разряде");
    Toggle("Уведомлять о низком заряде","LowAlerts");
    Hint("Порог задаётся для каждого устройства. Предупреждение появится один раз и повторится только после восстановления заряда.");
    BatteryThresholds();
    break;
   case 6:
    ProfileLibrary();
    Heading("Цветовая тема");
    string[] themes={"Night","Ocean","Rose"};
    Choice(new[]{"Сирень","Лагуна","Роза"},Array.IndexOf(themes,Profile.Get(C.data,"theme","Night")),n=>{
     C.data["theme"]=themes[n];o.Remove("AccentHex");o.Remove("BaseHex");ThemeChanged();
    });
    if(s.Keys.Any(k=>k.EndsWith(":hue",StringComparison.Ordinal)&&Profile.Number(s,k,0,0,5)!=0)){
     Hint("На экранах с ручным оттенком тема меняет акцент и цвета окон. Цвет панели можно вернуть к теме.");
     ActionButton(content,"Взять цвет панели из темы на всех экранах",()=>{
      foreach(string k in s.Keys.Where(k=>k.EndsWith(":hue",StringComparison.Ordinal)&&!k.StartsWith("alert:",StringComparison.Ordinal)).ToArray())s.Remove(k);
      RefreshPage();
     });
    }
    Heading("Файлы оформления");
    Hint("Экспорт включает оформление из черновика. Закрепления, личные папки, город, параметры истории и устройств останутся на компьютере.");
    ActionButton(content,"Экспортировать оформление…",Export);
    ActionButton(content,"Загрузить из файла…",Import);
    ActionButton(content,"Восстановить исходный вид",()=>{
     if(MessageBox.Show(settings,"Сбросить оформление и виджеты? Закрепления сохранятся.","VeloraBar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
     C.ResetAppearance();ThemeChanged();
    });
    break;
   case 7:
    Heading("Запуск и работа в Windows");
    var login=Child(content,new CheckBox{Content="Запускать при входе в Windows",IsChecked=enableRun,IsEnabled=!demo});login.Click+=delegate{enableRun=login.IsChecked==true;};
    if(!demo){
     var status=Label(content,"",13);status.Opacity=.8;status.ToolTip=Exe;
     Action refreshLogin=()=>{
      bool disabled=LoginDisabled();
      status.Text=disabled?"Windows отключила автозапуск. Проверь VeloraBar в списке автозагрузки.":
       enableRun!=Startup?"Нажми «Готово», чтобы применить изменение.":enableRun?"Автозапуск включён для этой копии.":"Автозапуск этой копии выключен.";
     };
     refreshLogin();login.Click+=delegate{refreshLogin();};
     refreshLoginStatus=refreshLogin;
     Hint((Installed?"Установленная":"Переносная")+" версия "+UpdatePackage.CurrentVersion+"  ·  "+Exe);
     ActionButton(content,"Открыть папку этой версии",()=>Open("explorer.exe","/select,\""+Exe+"\""));
     if(!Installed)Hint("После обновления запускай VeloraBar из меню «Пуск». Исходная папка ZIP сохраняет прежнюю версию.");
     ActionButton(content,"Проверить разрешение автозапуска в Windows",()=>Open("ms-settings:startupapps"));
    }
    Heading("Обновления");
    Toggle("Проверять обновления каждые 10 минут","AutoUpdates");
    Hint("При выходе новой версии появится уведомление. Установка начнётся только после нажатия «Обновиться».");
    Toggle("Включать тестовые версии в поиск обновлений","TestReleases",false);
    Toggle("Очищать старые файлы обновлений","CleanVersions",false);
    Hint(Installed?"Удаляются только проверенные установщики, полученные через обновление, спустя сутки после скачивания.":"Очистка касается только копий, загруженных через обновление начиная с 1.2.0. Сохраняются текущая и предыдущая версии, изменённые файлы и настройки.");
    var back=ActionButton(content,"Вернуться к предыдущему выпуску…",()=>{if(requestRollback!=null)requestRollback();});
    back.IsEnabled=!demo&&!checking;
    Heading("Работа панели");
    Toggle("Экономия ресурсов при бездействии","IdleSavings",true);
    Hint("Через минуту без ввода панель приостанавливает анимации и реже проверяет устройства. Подключения по-прежнему отслеживаются.");
    Toggle("Всегда отключать анимации и индикатор звука","Economy",false);
    Toggle("Учитывать панель при перемещении окон","WindowSnap");
    SliderRow("Поправка центра",o,"CenterTrim",-8,8,0," пкс");
    Heading("Диагностика",1);
    if(!demo)Hint("Последний автозапуск · "+LastLogin());
    Hint("Клавиша Win · "+(winTap==null?"управляет Windows":winTap.Status));
    Label(content,"Панели и переключение окон · "+UpdatePackage.CurrentVersion,15,true);
    Hint("Здесь видны последние действия с окнами за этот запуск. Можно выделить и скопировать текст.");
    var report=Child(content,new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=13,
     MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    Action updateReport=()=>{
     report.Text="Трей · "+trayStatus+"\r\n"+lastStartTiming+"\r\n"+String.Join("\r\n",bars.Where(b=>!b.closed).Select(b=>b.PanelStatus()).Concat(switchHistory.Reverse()));
     report.ScrollToHome();
    };
    updateReport();
    ActionButton(content,"Обновить сведения об окнах",updateReport);
    Heading("Потребление ресурсов",1);
    var snapshot=memory.NewInterval();
    bool valid=snapshot.Sample();
    Label(content,snapshot.Metric+(valid?String.Format("    ·    {0:F1} МБ",snapshot.DisplayTotal/1048576d):""),15,true);
    Hint(snapshot.Breakdown());
    if(!demo)Hint(Budget());
    Hint("Ниже указано среднее время выполнения в потоке интерфейса.");
    foreach(var t in times.OrderByDescending(x=>x.Value.Average).Take(9))Label(content,t.Key+"    ·    "+t.Value.Average.ToString("F2")+" мс",13);
    if(!demo)ActionButton(content,"Открыть папку журнала памяти",()=>Open("explorer.exe","\""+Profile.Home+"\""));
    break;
  }

 }
 void Export(){
  var picker=new Microsoft.Win32.SaveFileDialog{FileName="VeloraBar.json",Filter="VeloraBar|*.json"};
  if(picker.ShowDialog(settings)!=true)return;
  var copy=C.Appearance();
  File.WriteAllText(picker.FileName,Profile.Json.Serialize(copy.data));
 }
 void Import(){
  var picker=new Microsoft.Win32.OpenFileDialog{Filter="VeloraBar|*.json"};if(picker.ShowDialog(settings)!=true)return;
  var other=new Profile(File.ReadAllText(picker.FileName));
  if(!other.options.Any()&&!other.studio.Any()&&!other.data.Keys.Any(k=>new[]{"theme","iconSize","motion","opacity","zones","icons","alpha","appearanceVersion"}.Contains(k)))throw new InvalidDataException("Нет параметров оформления.");
  if(MessageBox.Show(settings,"Применить оформление и виджеты из файла? Личные папки и закрепления сохранятся.","VeloraBar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  C.ApplyAppearance(other);ThemeChanged();
 }
}
