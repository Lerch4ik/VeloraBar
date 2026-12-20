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
 static readonly string[] pages={"Панель","Значки и окна","Сценарии","Музыка и звук","Часы и погода","Устройства","Профили","Дополнительно"};
 static readonly string[] searchWords={
  "экран монитор расположение стиль цвет высота отступ плотность виджеты блоки размеры стекло скругление прозрачность windows штатная стандартная язык раскладка скрытие",
  "открытие миниатюры анимации превью приложения папки discord дискорд",
  "игры адаптивный рабочий стол ярлыки ночь скрытие браузер экономия",
  "трек обложка визуализатор полосы микшер звук индикатор громкость перемотка",
  "дата обои глубина город погода секунды время",
  "заряд батарея мышь уведомления процент порог",
  "сброс сохранить экспорт импорт тема",
  "автозапуск система окна производительность расход память диагностика процессор пуск фокус переключение",
 };
 static readonly string[] widgetNames={"Hub","Stats","PlayerCapsule","Weather","Start","Apps","Add","TrayArrow","Language","Network","Sound","PowerBox","Devices","Recycle","DesktopIcons","CalendarButton","Settings"};
 static readonly string[] widgetLabels={"Управление","Нагрузка","Музыка","Погода","Пуск","Приложения","Добавление","Трей","Раскладка","Сеть","Звук","Батарея ноутбука","Устройства","Корзина","Ярлыки","Часы","Настройки"};
 int page;string screen="main",block="Center";
 StackPanel content,nav;
 WrapPanel displayList;
 ScrollViewer view;
 TextBlock pageTitle,scope;
 TextBox search;
 bool enableRun,pinsImported,separateSettings;
 void SelectBlock(Bar b,string id){
  if(settings==null)return;
  screen=b.key;block=id;RefreshPage();
 }
 void Settings(int section,Bar origin=null){
  CloseLauncher();
  CloseCard();
  if(settings!=null){if(origin!=null)screen=origin.key;search.Clear();settings.Activate();Page(section);return;}
  screen=origin==null?"main":origin.key;
  draft=p.Copy();enableRun=Startup;pinsImported=false;
  var area=SystemParameters.WorkArea;
  var w=settings=Frame("Настройки VeloraBar",Math.Min(1020,area.Width-18));
  w.SizeToContent=SizeToContent.Manual;w.Height=Math.Min(754,area.Height-18);w.WindowStartupLocation=WindowStartupLocation.CenterScreen;w.ShowInTaskbar=true;
  var root=new DockPanel{Margin=new Thickness(21,17,21,16)};w.Content=root;
  var top=Child(root,new DockPanel{LastChildFill=true,Margin=new Thickness(0,0,0,16),Background=Brushes.Transparent});DockPanel.SetDock(top,Dock.Top);
  var close=ActionButton(top,"×",w.Close);DockPanel.SetDock(close,Dock.Right);
  search=Child(top,new TextBox{Width=221,ToolTip="Поиск по разделам   ·   Ctrl + F",VerticalContentAlignment=VerticalAlignment.Center,MaxLength=70});DockPanel.SetDock(search,Dock.Right);
  var find=Label(top,"Поиск",13);DockPanel.SetDock(find,Dock.Right);find.Opacity=.65;
  var brand=Label(top,"VELORABAR    /    128",13,true);brand.Foreground=Paint(Accent);brand.Width=182;brand.Cursor=Cursors.SizeAll;brand.MouseLeftButtonDown+=delegate{w.DragMove();};
  pageTitle=Label(top,"",24,true);pageTitle.TextWrapping=TextWrapping.NoWrap;pageTitle.TextTrimming=TextTrimming.CharacterEllipsis;pageTitle.MouseLeftButtonDown+=delegate{w.DragMove();};
  var foot=Child(root,new DockPanel{Margin=new Thickness(0,13,0,0)});DockPanel.SetDock(foot,Dock.Bottom);
  Action commit=()=>{
   bool startupBefore=Startup;
   var old=p;
   if(!pinsImported)foreach(string persistent in new[]{"pins","layoutOrder"})if(old.data.ContainsKey(persistent))draft.data[persistent]=old.data[persistent];
   p=draft;
   try{if(!demo){if(startupBefore!=enableRun)Startup=enableRun;p.Save();}}
   catch{p=old;if(!demo&&startupBefore!=enableRun)Startup=startupBefore;throw;}
  };
  var save=ActionButton(foot,"Готово",()=>{commit();w.Close();});save.Background=Paint(Accent,.34);save.MinWidth=119;DockPanel.SetDock(save,Dock.Right);
  var cancel=ActionButton(foot,"Отмена",w.Close);DockPanel.SetDock(cancel,Dock.Right);
  scope=Label(foot,"",13);scope.Opacity=.72;
  var side=Child(root,new DockPanel{Width=183,Margin=new Thickness(0,0,15,0)});DockPanel.SetDock(side,Dock.Left);
  var leave=ActionButton(side,demo?"Завершить демо":"Вернуть Windows",()=>{if(!demo)Startup=false;Quit();});DockPanel.SetDock(leave,Dock.Bottom);leave.Foreground=Brushes.LightSalmon;
  var status=Label(side,"",12);status.Opacity=.8;DockPanel.SetDock(status,Dock.Bottom);
  var update=ActionButton(side,"Обновить",()=>{});DockPanel.SetDock(update,Dock.Bottom);
  update.ToolTip="Сохранить настройки и перезапустить VeloraBar, если вышла новая версия";
  update.Background=Paint(Accent,.24);update.IsEnabled=!demo&&!checking;
  update.Click+=delegate{UpdateAura(w,update,status,commit);};
  var notes=ActionButton(side,"Что нового",()=>ReleaseNotes(false));DockPanel.SetDock(notes,Dock.Bottom);
  nav=new StackPanel();
  Child(side,new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  for(int n=0;n<pages.Length;n++){int i=n;var btn=ActionButton(nav,pages[n],()=>Page(i));btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Margin=new Thickness(0,3,7,3);btn.Padding=new Thickness(12,12,8,12);}
  content=new StackPanel{Margin=new Thickness(6,0,11,0)};
  view=Child(root,new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();e.Handled=true;}};
  search.TextChanged+=delegate{
   var q=search.Text.Trim().ToLowerInvariant();
   int match=-1;
   for(int i=0;i<pages.Length;i++){
    bool found=(pages[i].ToLowerInvariant()+" "+searchWords[i]).Contains(q);
    nav.Children[i].Visibility=V(found);if(found&&match<0)match=i;
   }
   if(match<0){editing=false;displayList=null;foreach(var bar in bars)bar.Style();content.Children.Clear();pageTitle.Text="Ничего не найдено";Hint("Попробуй «звук», «погода» или «экран».");return;}
   if(nav.Children[page].Visibility!=Visibility.Visible||q==""||content.Children.Count<=1)Page(q==""?page:match);
  };
  w.Closed+=delegate{
   displayList=null;settings=null;draft=null;editing=false;nav=null;content=null;view=null;search=null;scope=null;pageTitle=null;
   if(ending)return;
   ApplyPanelMode();ConfigureWin();UpdateWall();Motion();Displays();StartMedia();Idle();Weather();Clock();SetBadges();Tasks(true);ScanDevices();
  };
  Page(section);w.Show();w.Activate();foreach(var b in bars){b.Style();b.Music();}
 }
 void Changed(){
  if(settings==null||checking)return;
  Defer("Предпросмотр",65,()=>{
   if(settings==null)return;
   Motion();Displays();Clock();Progress();Meter();SetBadges();
  },true);
 }
 void Heading(string text){
  var label=Label(content,text,16,true);label.Margin=new Thickness(5,16,5,7);label.Foreground=Paint(Accent);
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
  var row=Child(content,new DockPanel{Margin=new Thickness(0,4,0,4)});
  var caption=Label(row,title);caption.Width=177;
  var val=Label(row,"",13,true);val.Width=65;val.TextAlignment=TextAlignment.Right;DockPanel.SetDock(val,Dock.Right);
  double initial=Profile.Number(source,key,Math.Max(min,Math.Min(max,def)),min,max);
  var s=Child(row,new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=initial,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,3,8,3)});
  val.Text=initial+suffix;s.ValueChanged+=delegate{source[key]=(int)s.Value;val.Text=s.Value+suffix;
   if(key.EndsWith(":alpha")){
    if(!checking)foreach(var b in bars)if(b.key==screen)b.PaintBackground();
   }else Changed();};
  if(checking)CheckSlider(s,source,key);
  return s;
 }
 void Choice(string[] names,int selected,Action<int> change){
  var row=Child(content,new UniformGrid{Columns=names.Length>4?3:names.Length});
  for(int i=0;i<names.Length;i++){
   int index=i;
   var b=ActionButton(row,names[i],()=>{
    foreach(Button it in row.Children)it.Background=Paint("#13FFFFFF");
    ((Button)row.Children[index]).Background=Paint(Accent,.32);change(index);Changed();
   });b.Padding=new Thickness(6,10,6,10);
   if(i==selected)b.Background=Paint(Accent,.32);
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
  page=i;editing=i==0;displayList=null;
  pageTitle.Text=pages[i];content.Children.Clear();view.ScrollToTop();
  for(int n=0;n<pages.Length;n++)((Button)nav.Children[n]).Background=Paint(n==page?Accent:"#00FFFFFF",n==page?.24:0);
  scope.Text=demo?"Демо   ·   профиль не записывается":editing?"Перетащи виджет на панели. Колёсико меняет высоту блока.":"Изменения профиля сохранятся по кнопке «Готово».";
  foreach(var b in bars)b.Style();
  var s=C.studio;var o=C.options;
  switch(i){
   case 0:
    if(!checking&&!bars.Any(b=>b.key==screen))screen="main";
    if(!demo){
     var stock=Toggle("Штатная панель Windows с виджетами VeloraBar","WindowsPanel",false,C.data);
     stock.Click+=delegate{RefreshPage();};
     Hint(C.WindowsPanel?"Пуск, приложения, язык и трей остаются в Windows. Виджеты VeloraBar займут строку выше. Режим применится по кнопке «Готово».":"VeloraBar заменяет панель Windows. Переключение режима применится по кнопке «Готово».");
    }
    var display=displayList=Child(content,new WrapPanel());
    foreach(var bar in bars){
     var btn=ActionButton(display,bar.primary?"Основной монитор":bar.key.Replace(@"\\.\DISPLAY","Экран "),()=>{screen=bar.key;Page(0);});
     if(screen==bar.key)btn.Background=Paint(Accent,.32);
    }
    var selectedBar=bars.Find(b=>b.key==screen);
    separateSettings=selectedBar!=null?selectedBar.Separate:Profile.SeparateBlocks(C.N("Skin",1,0,5),false,false);
    int h=C.N("BarHeight",64,48,76);
    string prefix=screen+":"+(separateSettings?block:"Shell")+":";
    Slider blockHeight=null;
    if(separateSettings){
     Heading("Блоки на выбранном экране");
     var keys=new[]{"Quick","Center","Tray"};
     Choice(new[]{"Слева","По центру","Справа"},Array.IndexOf(keys,block),n=>{block=keys[n];Page(0);});
     blockHeight=SliderRow("Высота блока",s,prefix+"height",46,h,Math.Max(46,h-6)," пкс");
     SliderRow("Скругление",s,prefix+"radius",0,32,C.N("PanelRadius",17,0,24)," пкс");
    }else{
     Heading("Общий фон на выбранном экране");
     Hint("Сейчас фон единый. Плотность меняется по всей ширине, настройки отдельных блоков сохраняются.");
    }
    SliderRow("Плотность фона",s,prefix+"alpha",0,100,C.DefaultDensity,"%");
    Hint("0 % — прозрачный фон, 100 % — непрозрачный. Яркость значков не меняется.");
    Heading("Цвет этого экрана");
    Choice(new[]{"Из темы","Индиго","Океан","Роза","Лес","Графит"},Profile.Number(s,screen+":hue",0,0,5),n=>s[screen+":hue"]=n);
    bool main=screen=="main";
    Heading(main?"На основной панели":"На всех дополнительных панелях");
    var widgets=Child(content,new UniformGrid{Columns=settings.Width<920?2:3});
    for(int j=0;j<widgetNames.Length;j++){
     string name=widgetNames[j];if(name=="PowerBox"&&!devices.ContainsKey("computer")&&!checking)continue;if(name=="Settings"&&main||C.WindowsPanel&&Profile.SuppliedByWindows(name))continue;
     Toggle(widgetLabels[j],Profile.WidgetKey(main,name),C.WidgetDefault(main,name),o,widgets);
    }
    Toggle("Скрывать в полноэкранных приложениях",main?"FullHide":"ExtFullHide");
    if(!main&&!C.WindowsPanel){Toggle("Закреплённые приложения","ExtPins");Toggle("Окна со всех мониторов","ExtAll");Toggle("Скрывать штатную панель второго экрана","ExtHideNative");}
    Heading("Общие размеры и стиль");
    var barHeight=SliderRow("Высота панели",o,"BarHeight",48,76,64," пкс");
    barHeight.ValueChanged+=delegate{
     if(blockHeight==null)return;
     bool automatic=!s.ContainsKey(prefix+"height");
     blockHeight.Maximum=barHeight.Value;
     if(automatic){blockHeight.Value=Math.Max(46,barHeight.Value-6);s.Remove(prefix+"height");}
    };
    SliderRow("Отступ снизу",o,"BottomGap",0,32,8," пкс");
    Choice(new[]{"Сплошной","Плавающий","Стекло","Компактный","Док","По окну"},C.N("Skin",1,0,5),n=>{o["Skin"]=n;RefreshPage();});
    Hint("В сплошном и компактном стилях нет отдельных подложек и нижнего отступа. Виджеты можно включить вручную в любом стиле.");
    Toggle("Показывать панель на дополнительных мониторах","ExtraScreens");
    Toggle("Объединять блоки, если мало места","Merge",true,s);
    Toggle("Показывать боковые виджеты при наведении","Minimal",false,s);
    Toggle("Автоматически скрывать панель","AutoHide",false);
    Toggle("Подстраивать оттенок под системные обои","Adaptive",false,s);
    ActionButton(content,"Вернуть исходный порядок элементов",()=>{C.Zones=Profile.Normal;Changed();});
    break;
   case 1:
    Heading("Значки приложений");
    SliderRow("Размер",C.data,"iconSize",20,30,25," пкс");SliderRow("Расстояние",o,"Gap",0,10,2," пкс");
    Toggle("Рамка активного приложения","TileOutline",false);Toggle("Количество окон на значке","Badges");
    Heading("Анимации");
    Toggle("Включить движение", "motion",true,C.data);
    Choice(new[]{"Подскок","Масштаб","Пульс","Наклон","Подъём","Без эффекта"},C.N("IconEffect",0,0,5),n=>o["IconEffect"]=n);
    SliderRow("Длительность",o,"Duration",60,400,155," мс");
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
    Toggle("Предпросмотр окна при наведении","Hover");SliderRow("Задержка",o,"HoverWait",100,1200,300," мс");
    Hint("При наведении на соседний значок открытая миниатюра переключается быстрее. Несколько окон можно листать колёсиком.");
    Heading("Меню «Пуск»");
    Toggle("Открывать меню VeloraBar кнопкой «Пуск»","AuraStart");
    Toggle("Открывать меню VeloraBar также клавишей Win","WinLauncher");
    Hint("В режиме замены панели одиночная Win открывает и закрывает «Пуск» VeloraBar. Отключи второй переключатель для системного меню.");
    Toggle("Сдвигать миниатюру, если её перекрыл системный «Пуск»","StartPreviewFit");
    Hint("Сначала карточка появляется над значком. При перекрытии VeloraBar ищет свободное место рядом с меню на этом же экране.");
    Heading("Кнопки звонка Discord");
    Choice(new[]{"Без камеры","С камерой"},C.N("DiscordButtons",4,3,4)-3,n=>o["DiscordButtons"]=3+n);
    Hint("Цвет кнопок отражает последнее нажатие в VeloraBar. Раскладка должна совпадать с кнопками Discord в Windows.");
    Heading("Папки приложений");
    ActionButton(content,"Добавить закрепления Windows",()=>{ImportPins(C);pinsImported=true;Hint("После сохранения будет закреплено приложений — "+Profile.List(C.data,"pins").Length);});
    Hint("Укажи названия через запятую. Выбери папку правой кнопкой на закреплённом значке.");
    var names=Child(content,new TextBox{Text=Profile.Get(s,"Folders"),MaxLength=160});names.TextChanged+=delegate{s["Folders"]=names.Text;};
    break;
   case 2:
    Heading("Временные изменения");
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
    Heading("Индикатор звука");
    Toggle("Показывать индикатор во время воспроизведения","AudioMeter",false);
    Choice(new[]{"Полосы","Волна","Точки"},Profile.Number(s,"Visual",0,0,2),n=>s["Visual"]=n);
    string app=Profile.Get(s,"App");
    Hint(app==""?"Весь звук · пять частот. Выбери источник кнопкой с диаграммой в микшере.":"Амплитуда приложения   ·   "+app);
    if(app!="")ActionButton(content,"Вернуть весь звук",()=>{s["App"]="";Page(3);Changed();});
    Toggle("Менять громкость колёсиком над значком звука","WheelVolume");
    break;
   case 4:
    Heading("Дата и время");
    Toggle("Секунды на панели","ClockSeconds",false);Toggle("Дата на основной панели","SeeDate");Toggle("Дата на дополнительных экранах","ExtDate");
    Toggle("Дублировать часы рабочего стола на других экранах","MirrorClock",false);
    Heading("Часы на обоях");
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
    City(content);break;
   case 5:
    Heading("Предупреждения о разряде");
    Toggle("Уведомлять о низком заряде","LowAlerts");
    Hint("Порог задаётся отдельно для каждого обнаруженного устройства.");
    foreach(var device in devices.Values)SliderRow(device.Name,s,"alert:"+device.Key,5,50,15,"%");
    if(devices.Count==0)Hint("Пока нет данных о заряде. Подключи устройство и открой раздел ещё раз.");
    break;
   case 6:
    Heading("Быстрые стили");
    string[] themes={"Night","Ocean","Rose"};
    Choice(new[]{"Сирень","Лагуна","Роза"},Array.IndexOf(themes,Profile.Get(C.data,"theme","Night")),n=>{
     C.data["theme"]=themes[n];o.Remove("AccentHex");o["BaseHex"]=new[]{"#171A25","#10232E","#271C29"}[n];ThemeChanged();
    });
    Heading("Файлы оформления");
    Hint("Экспорт включает текущий черновик. Город, имена аудиопроцессов, закрепления и идентификаторы устройств остаются на компьютере.");
    ActionButton(content,"Экспортировать оформление…",Export);
    ActionButton(content,"Загрузить из файла…",Import);
    ActionButton(content,"Восстановить исходный вид",()=>{
     if(MessageBox.Show(settings,"Сбросить оформление и виджеты? Закрепления сохранятся.","VeloraBar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
     var fresh=new Profile("{}");foreach(string name in new[]{"pins","location","layoutOrder","WindowsPanel","WeatherProvider"})if(C.data.ContainsKey(name))fresh.data[name]=C.data[name];draft=fresh;ThemeChanged();
    });
    break;
   case 7:
    Heading("Система");
    var login=Child(content,new CheckBox{Content="Запускать при входе в Windows",IsChecked=enableRun,IsEnabled=!demo});login.Click+=delegate{enableRun=login.IsChecked==true;};
    Toggle("Экономия ресурсов · без анимаций и индикатора","Economy",false);
    Toggle("Учитывать панель при перемещении окон","WindowSnap");
    SliderRow("Поправка центра",o,"CenterTrim",-8,8,0," пкс");
    SliderRow("Подъём значка",o,"Lift",0,5,4," пкс");SliderRow("Увеличение",o,"ZoomPct",0,24,15,"%");
    SliderRow("Скругление значка",o,"TileRadius",0,20,10," пкс");
    Heading("Диагностика");
    Hint("Клавиша Win · "+(winTap==null?"управляет Windows":winTap.Status));
    Label(content,"Панели и переключение окон · beta 128",15,true);
    Hint("Здесь видны последние действия с окнами за этот запуск. Можно выделить и скопировать текст.");
    var report=Child(content,new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,FontSize=13,
     MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    Action updateReport=()=>{
     report.Text="Трей · "+trayStatus+"\r\n"+String.Join("\r\n",bars.Where(b=>!b.closed).Select(b=>b.PanelStatus()).Concat(switchHistory.Reverse()));
     report.ScrollToHome();
    };
    updateReport();
    ActionButton(content,"Обновить сведения об окнах",updateReport);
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
  if(i==4)Toggle("Погода, заряд и трек под часами","Info",false,s);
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
  if(!other.options.Any()&&!other.studio.Any()&&!other.data.Keys.Any(k=>new[]{"theme","iconSize","motion","opacity","zones","icons","alpha"}.Contains(k)))throw new InvalidDataException("Нет параметров оформления.");
  if(MessageBox.Show(settings,"Применить оформление из файла? Файл может изменить режимы виджетов и поиск обложек.","VeloraBar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  C.ApplyAppearance(other);ThemeChanged();
 }
}
