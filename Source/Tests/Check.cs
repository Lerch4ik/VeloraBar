using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Collections.Generic;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 bool checking,testPreviewOwner;
 readonly Dictionary<string,Button> choiceChecks=new Dictionary<string,Button>();
 readonly HashSet<string> controlsChecked=new HashSet<string>();
 void CheckToggle(CheckBox box,Map map,string key){
  object old;bool exists=map.TryGetValue(key,out old),initial=box.IsChecked==true;
  foreach(bool state in new[]{!initial,initial}){
   box.IsChecked=state;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
   if(Profile.Flag(map,key,!state)!=state)throw new InvalidDataException(key);
  }
  if(!exists)map.Remove(key);else map[key]=old;
  controlsChecked.Add(key);
 }
 void CheckSlider(Slider slider,Map map,string key){
  object old;bool exists=map.TryGetValue(key,out old);double initial=slider.Value;
  foreach(double value in new[]{slider.Maximum,slider.Minimum,slider.Maximum,initial}){
   if(value==slider.Value)continue;
   slider.Value=value;
   if(!map.ContainsKey(key)||Convert.ToDouble(map[key])!=value)throw new InvalidDataException(key);
  }
  if(!exists)map.Remove(key);else map[key]=old;
  controlsChecked.Add(key);
 }
 void TestChoice(string text,Func<bool> expected){
  choiceChecks[text].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!expected())throw new InvalidDataException(text);
 }
 static IEnumerable<T> Inspect<T>(DependencyObject root) where T:DependencyObject{
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);i++){
   var child=System.Windows.Media.VisualTreeHelper.GetChild(root,i);
   if(child is T)yield return (T)child;
   foreach(var descendant in Inspect<T>(child))yield return descendant;
  }
 }
 void CheckFlyouts(Button anchorButton){
  Stats(anchorButton);card.Show();card.UpdateLayout();
  var more=Inspect<Button>(card).FirstOrDefault(b=>(b.ToolTip as string)=="Показать расход памяти по процессам");
  if(more==null||!Inspect<TextBlock>(card).Any(t=>t.Text=="Весь компьютер"))throw new InvalidDataException("Нагрузка");
  more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
  if(!Inspect<TextBlock>(card).Any(t=>t.IsVisible&&t.Text.Contains("\n")))throw new InvalidDataException("Подробности расхода памяти");
  CloseCard();
  var rows=Enumerable.Range(0,19).Select(i=>new AuraAudio.Row{Key=i==0?"master":"pid:"+i,
   Name=i==0?"Общая громкость":"Длинное название приложения "+i,Percent=35,Muted=i%2==1}).ToArray();
  Sound(anchorButton,rows);card.Show();card.UpdateLayout();
  var viewport=Inspect<ScrollViewer>(card).FirstOrDefault(v=>v.MaxHeight==230);
  if(viewport==null||viewport.ScrollableHeight<=0||viewport.ActualHeight>232||card.ActualHeight>460||card.ActualWidth<380||
     !new[]{"Ввод","Вывод"}.All(label=>Inspect<TextBlock>(card).Any(t=>t.IsVisible&&t.Text==label))||
     Inspect<Slider>(card).Count()!=19)throw new InvalidDataException("Размер микшера");
  var masterLevel=Inspect<Slider>(card).Single(s=>System.Windows.Automation.AutomationProperties.GetName(s)==rows[0].Name);
  var mute=Inspect<Button>(card).Single(b=>Equals(b.ToolTip,"Отключить звук · "+rows[0].Name));
  masterLevel.Value=86;
  foreach(bool state in new[]{true,false}){
   mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
   if(rows[0].Muted!=state||rows[0].Percent!=86||masterLevel.Value!=86||!Inspect<TextBlock>(card).Any(t=>t.Text=="86%"))
    throw new InvalidDataException("Сохранение уровня при отключении и включении звука");
  }
  CloseCard();
  track="Длинное название композиции для проверки переноса слов в плеере";
  artist="Исполнитель";art=icons["check"];length=223;position=21;stamp=DateTime.UtcNow;
  playing=true;Player(anchorButton);card.Show();card.UpdateLayout();
  if(Inspect<Button>(card).Count(b=>b.Content is System.Windows.Shapes.Path)!=3||!Inspect<Slider>(card).Any()||
     card.ActualWidth>346||card.ActualHeight>310)throw new InvalidDataException("Размер плеера");
  playing=false;playerCard();playerTime();
  if(!Inspect<Button>(card).Any(b=>(b.ToolTip as string)=="Воспроизвести"))throw new InvalidDataException("Кнопка плеера");
  CloseCard();track=artist="";length=position=0;art=null;
  if(playerCard!=null||playerTime!=null||syncPlayerVolume!=null||mixerImages.Count!=0)throw new InvalidDataException("Закрытие аудиокарточек");
 }
 void CheckSettings(){
  for(int i=0;i<pages.Length;i++){
   for(int n=0;n<Math.Max(1,parts[i].Length);n++){
    Navigate(i,n);settings.UpdateLayout();
    if(editing!=(i==0&&n==2))throw new InvalidDataException("Панель перехватывает нажатия вне редактора виджетов");
    if(!groups.Children.OfType<Border>().Any(b=>b.IsVisible&&((Panel)b.Child).Children.Count>0))
     throw new InvalidDataException(pages[i]+" / "+n);
   }
  }
  search.Text="автозагрузка";if(page!=7||part!=0||emptySearch)throw new InvalidDataException("Поиск запуска");
  search.Text="показывать погоду";if(page!=4||part!=2||emptySearch)throw new InvalidDataException("Поиск виджета погоды");
  search.Text="менять громкость плеера колёсиком";if(page!=3||emptySearch)throw new InvalidDataException("Поиск громкости");
  search.Text="плотность";if(page!=0||part!=1)throw new InvalidDataException("Поиск фона");
  search.Text="миниатюры";if(page!=1||part!=2)throw new InvalidDataException("Поиск миниатюр");
  search.Text="несуществующий запрос";if(!emptySearch)throw new InvalidDataException("Пустой поиск");
  search.Clear();if(emptySearch||page!=1||part!=2)throw new InvalidDataException("Очистка поиска");
  string tls=UpdateError(new System.Net.Http.HttpRequestException("test",new ArgumentException("SslProtocolType")),"проверка");
  if(!tls.Contains("TLS")||!UpdatePackage.HttpError(403,true).Contains("лимит")||
     !UpdatePackage.HttpError(403,false).Contains("403")||!UpdatePackage.HttpError(503,false).Contains("503")||
     !UpdateError(new UnauthorizedAccessException(),"запуск").Contains("доступ"))
   throw new InvalidDataException("Диагностика обновлений");
 }
 string TestUI(Bar bar){
  devices["check"]=new Device{Key="check",Name="Тестовое устройство",Value=42,Updated=DateTime.UtcNow};
  Settings(0);
  CheckSettings();
  CheckSettingsCommit();
  CheckFullscreenReturn(bar);
  CheckPanelStyles(bar);

  C.studio["Merge"]=false;screen="check";Page(0);
  TestChoice("Справа",()=>block=="Tray");
  TestChoice("Графит",()=>Profile.Number(C.studio,"check:hue",0,0,5)==5);
  TestChoice("Стекло",()=>C.N("Skin",1,0,5)==2);
  screen="main";Page(0);TestChoice("Слева",()=>block=="Quick");
  Page(1);TestChoice("Пульс",()=>C.N("IconEffect",0,0,5)==2);
  TestChoice("Без камеры",()=>C.N("DiscordButtons",4,3,4)==3);
  Page(3);TestChoice("Обложка",()=>C.N("PlayerMode",0,0,2)==2);
  TestChoice("Точки",()=>Profile.Number(C.studio,"Visual",0,0,2)==2);
  Page(4);TestChoice("MET Norway",()=>WeatherMode(C)==2);
  TestChoice("Open-Meteo",()=>WeatherMode(C)==1);TestChoice("Авто",()=>WeatherMode(C)==0);
  Page(6);TestChoice("Лагуна",()=>Profile.Get(C.data,"theme")=="Ocean");
  search.Text="миниатюры";
  if(page!=1)throw new InvalidDataException("Поиск по разделам");
  search.Clear();
  if(p.options.ContainsKey("Skin")||p.studio.ContainsKey("Visual"))throw new InvalidDataException("Изоляция черновика");
  draft=p.Copy();
  C.studio["Merge"]=false;
  foreach(int skin in Enumerable.Range(0,6)){
   C.options["Skin"]=skin;bar.Style();
   string part=bar.Separate?"Center":"Shell";
   foreach(int percent in new[]{20,65,100}){
    C.studio["main:"+part+":alpha"]=percent;bar.PaintBackground();
    var background=bar.Find<Border>(bar.Separate?"CenterPlate":"Shell");
    if(background.Visibility!=Visibility.Visible||Math.Abs(background.Background.Opacity-percent/100d)>.0001)
     throw new InvalidDataException("Плотность фона · "+skin);
   }
  }
  windowsPanel=true;bar.Style();
  if(bar.Btn("Start").Visibility!=Visibility.Collapsed||bar.Btn("Language").Visibility!=Visibility.Collapsed||
     bar.Btn("Settings").Visibility!=Visibility.Visible)throw new InvalidDataException("Штатная панель");
  windowsPanel=false;
  draft=p.Copy();bar.Position();bar.Style();bar.w.UpdateLayout();settings.UpdateLayout();
  C.options["SeeWeather"]=false;bar.Style();
  if(bar.Btn("Weather").Visibility!=Visibility.Collapsed)throw new InvalidDataException("Скрытие погоды");
  C.options["SeeWeather"]=true;bar.Style();
  devices["computer"]=new Device{Key="computer",Name="Ноутбук",Value=78,Charging=true,ChargingNow=true};
  bar.Battery();bar.w.UpdateLayout();
  if(bar.E("ChargeBolt").Visibility!=Visibility.Visible||bar.Txt("BatteryText").Text!="78%"||bar.Find<Grid>("PowerBox").Visibility!=Visibility.Visible||
     Math.Abs(bar.Find<Border>("BatteryFill").Width-34.32)>.01)throw new InvalidDataException("Батарея ноутбука");
  devices.Remove("computer");bar.Battery();bar.w.UpdateLayout();
  if(bar.Find<Grid>("PowerBox").Visibility!=Visibility.Collapsed)throw new InvalidDataException("Батарея ПК");
  foreach(int level in new[]{0,25,73,75,80,90,99,100,75}){
   bar.ShowVolumeLevel(level);bar.w.UpdateLayout();
   double trackWidth=bar.E("LevelTrack").ActualWidth;
   if(trackWidth<=0||Math.Abs(bar.E("LevelFill").ActualWidth-trackWidth*level/100d)>0.51||bar.Txt("LevelText").Text!=level+"%")
    throw new InvalidDataException("Шкала громкости "+level+"%");
  }
  bar.Show("VolumeHud",false);
  double? dateX=null;
  for(int second=0;second<60;second++){
   bar.ShowTime("12:34:"+second.ToString("00"),"28.12.2026");bar.w.UpdateLayout();
   double x=bar.Txt("Date").TranslatePoint(new Point(),bar.w).X;
   if(dateX.HasValue&&dateX.Value!=x)throw new InvalidDataException("Положение даты");
   dateX=x;
  }
  var weather=bar.Btn("Weather");
  var temp=bar.Txt("Temperature");string previousTemp=temp.Text;
  temp.Text="−99°C";bar.w.UpdateLayout();weather.ApplyTemplate();
  var edge=weather.Template.FindName("Tile",weather) as Border;
  var motion=weather.Template.FindName("MotionContent",weather) as ContentPresenter;
  if(edge==null||motion==null||edge.ActualWidth<1||edge.ActualWidth>=weather.ActualWidth||
     edge.ActualHeight>=weather.ActualHeight||motion.ActualWidth>weather.ActualWidth-3)
    throw new InvalidDataException("Границы кнопки погоды");
  temp.Text=previousTemp;
  var h=new WindowInteropHelper(settings).Handle;
  titles[h.ToInt64()]="Тестовая миниатюра";
  var icon=Imaging.CreateBitmapSourceFromHIcon(System.Drawing.SystemIcons.Application.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromWidthAndHeight(32,32));
  icons["check"]=icon;
  var tile=bar.Btn("Start");var item=new Item{id="check",name="Проверка",path=""};
  bool live=false;
  for(int i=0;i<2;i++){
   testPreviewOwner=i==1;
   Preview(tile,item,new List<IntPtr>{h});
   if(peek==null||card==null||!card.IsVisible||peek.Owner!=bar.w||card.ShowActivated||!card.Topmost)throw new InvalidDataException("Открытие миниатюры");
   var popup=new WindowInteropHelper(card).Handle;
   if(!AuraNative.OwnedBy(popup,testPreviewOwner?h:bar.h))throw new InvalidDataException("Владелец миниатюры");
   testPreviewOwner=false;
   card.UpdateLayout();peek.Reposition();live=peek.CheckLayout();
   CloseCard();if(peek!=null||card!=null)throw new InvalidDataException("Закрытие миниатюры");
  }
  CheckGroupedPreview(bar);
  p.options["StartSection"]=1;
  ToggleLauncher(bar);
  if(launcher==null||Inspect<Button>(launcher).Any(t=>t.IsVisible&&Equals(t.Content,"Все приложения  ›"))||
     !Inspect<TextBlock>(launcher).Any(t=>t.Text=="Все приложения"))throw new InvalidDataException("Список приложений в Пуске");
  if(launcher==null||!launcher.IsVisible)throw new InvalidDataException("Открытие Пуска VeloraBar");
  launcher.UpdateLayout();
  CheckPowerMenu();
  var query=Inspect<TextBox>(launcher).First(t=>t.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(t)=="Поиск приложений");
  var prompt=(TextBlock)query.Template.FindName("Prompt",query);
  double fieldWidth=query.ActualWidth;
  if(!prompt.IsVisible||fieldWidth<90)throw new InvalidDataException("Подсказка поиска");
  query.Text="Тест";launcher.UpdateLayout();
  if(prompt.IsVisible||Math.Abs(query.ActualWidth-fieldWidth)>1)throw new InvalidDataException("Размер поля при вводе");
  query.Clear();launcher.UpdateLayout();
  Preview(tile,item,new List<IntPtr>{h});
  if(card==null||!card.IsVisible||card.Owner!=launcher||card.ShowActivated||
     !AuraNative.OwnedBy(new WindowInteropHelper(card).Handle,new WindowInteropHelper(launcher).Handle))
   throw new InvalidDataException("Миниатюра над Пуском VeloraBar");
  CloseCard();
  if(!launcher.IsVisible)throw new InvalidDataException("Пуск закрыт миниатюрой");
  CloseLauncher();
  if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1")CheckStartOpening(bar,icon);
  CheckFlyouts(tile);
  devices.Clear();
  lastScan=DateTime.UtcNow;
  devices["computer"]=new Device{Key="computer",Name="Ноутбук",Charging=true,ChargingNow=true,Value=78,Updated=lastScan};
  devices["mouse"]=new Device{Key="mouse",Name="VXE R1 · приёмник",Source="USB",Value=9,Updated=lastScan};
  devices["gamepad"]=new Device{Key="gamepad",Name="GameSir",Source="2,4 ГГц",Value=62,Updated=lastScan};
  devices["buds"]=new Device{Key="buds",Name="Studio Buds",Source="Bluetooth LE",Value=87,Updated=lastScan};
  SetBadges();bar.w.UpdateLayout();
  if(bar.Btn("Devices").Visibility!=Visibility.Visible||bar.Txt("DeviceChargeText").Visibility!=Visibility.Visible||bar.Txt("DeviceChargeText").Text!="9%")
   throw new InvalidDataException("Заряд до открытия окна устройств");
  BatteryCard(bar.Btn("Devices"));card.Show();card.UpdateLayout();
  if(deviceList.Children.Count!=4||card.ActualHeight>475||!Inspect<TextBlock>(card).Any(t=>t.Text.Contains("Низкий заряд")))
   throw new InvalidDataException("Список устройств");
  accessories["demo"]=new Accessory{Id="demo",Name="Клавиатура",Address="00abcd010203",Ble=true};
  DrawDevices();if(deviceList.Children.Count!=5)throw new InvalidDataException("Подключено без процента");
  Reading("bt:00abcd010203","Клавиатура",53,false);
  Reading("BTHLE\\DEV_00ABCD010203","HID",55,false);
  DrawDevices();
  if(devices.ContainsKey("bt:00abcd010203")||deviceList.Children.Count!=5)throw new InvalidDataException("Дублирование заряда");
  devices.Clear();accessories.Clear();DrawDevices();card.UpdateLayout();
  if(!Inspect<TextBlock>(card).Any(t=>t.Text=="Пока нет данных о заряде"))throw new InvalidDataException("Пустой список");
  CloseCard();
  foreach(bool mobile in new[]{false,true}){
   if(mobile)devices["computer"]=new Device{Key="computer",Name="Ноутбук",Charging=true,Value=78};
   var quick=bar.Btn("Network");
   quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   card.Show();card.UpdateLayout();
   var labels=Inspect<TextBlock>(card).Select(x=>x.Text).ToArray();
   if(!new[]{"Wi-Fi","Bluetooth","Режим полёта","Энергосбережение","Микшер"}.All(labels.Contains)||
      labels.Contains("Режим питания")!=mobile||Inspect<Slider>(card).Count()!=1||card.ActualHeight>475)
    throw new InvalidDataException("Быстрые настройки");
   foreach(string listName in new[]{"Сети Wi-Fi","Устройства Bluetooth"}){
    Inspect<Button>(card).Single(btn=>Equals(btn.ToolTip,listName)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    card.UpdateLayout();
    string expected=listName=="Сети Wi-Fi"?"Studio 5G":"Sound Mini";
    var toggle=Inspect<Button>(card).Single(btn=>Equals(btn.Tag,"RadioSwitch"));
    if(!toggle.IsVisible||!toggle.IsEnabled)throw new InvalidDataException("Radio switch");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
    if(!Inspect<TextBlock>(card).Any(t=>t.Text.EndsWith(" выключен")))throw new InvalidDataException("Radio off");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
    var choice=Inspect<Button>(card).Single(btn=>(btn.ToolTip as string??"").StartsWith(expected));
    if(!choice.IsVisible)throw new InvalidDataException(listName);
    choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
    if(listName=="Сети Wi-Fi"?!Inspect<PasswordBox>(card).Any():!Inspect<Button>(card).Any(btn=>Equals(btn.Content,"Сопрячь")))
     throw new InvalidDataException("Выбор устройства или сети");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
    if(Inspect<PasswordBox>(card).Any()||Inspect<Button>(card).Any(btn=>(btn.ToolTip as string??"").StartsWith(expected)))
     throw new InvalidDataException("Stale connection after switching off");
    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));card.UpdateLayout();
    Inspect<Button>(card).Single(btn=>Equals(btn.ToolTip,"Назад")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    card.UpdateLayout();
   }
   if(mobile){
    var chips=LaptopPower.Names.Select(title=>Inspect<Button>(card).Single(btn=>Equals(btn.Tag,title))).ToArray();
    foreach(var chip in new[]{chips[2],chips[0],chips[1]}){
     chip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(chips.Single(btn=>btn.FontWeight==FontWeights.SemiBold)!=chip)throw new InvalidDataException("Режим питания · "+chip.Tag);
    }
    Console.WriteLine("PASS: all three laptop mode buttons and desktop visibility");
   }
   quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(card!=null)throw new InvalidDataException("Закрытие быстрых настроек");
   devices.Remove("computer");
  }
  return "Проверены нагрузка, микшер, плеер, разделы настроек ("+pages.Length+"), переключатели и ползунки ("+controlsChecked.Count+"), поиск и открытие миниатюры над Пуском VeloraBar.\n"+
    (live?"Windows приняла запрос на живое изображение.":"Windows не предоставила миниатюру. Проверена запасная карточка со значком.");
 }
 static int SelfCheck(bool quiet){
  AuraNative.EnableDpi();
  LogicTests.Run();
  if(!File.Exists(ResourceFile("VeloraGuard.exe")))throw new FileNotFoundException("VeloraGuard.exe");
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var host=new Aura{demo=true,checking=true,p=new Profile("{}")};
  CheckLogin();
  if(File.Exists(Path.Combine(Dir,"Uninstall.exe"))&&!Installed&&Environment.GetEnvironmentVariable("VELORA_PACKAGE_RUNNER")=="github-hosted")
   throw new InvalidDataException("Custom installed path treated as portable");
  host.CheckArtwork();
  host.CheckPanelProfile();
  host.CheckProfileRoundTrip();
  host.CheckPortableLinks();
  host.CheckUpdatePackages();
  host.CheckNotices();
  host.CheckStartSync();
  CheckStartSearch();CheckStartDocuments();
  host.CheckShell();
  CheckTrayIdentity();
  host.CheckMediaControls();
  host.CheckMixerFeatures();
  var view=Load("Depth");view.Close();
  var panel=new Bar(host,AuraDesk.Displays().First(m=>(m.Flags&1)!=0));host.bars.Add(panel);
  panel.Style();panel.Apps();panel.Music();panel.Time();
  foreach(string name in widgetNames)if(panel.w.FindName(name)==null)throw new InvalidDataException(name);
  var capsule=panel.Find<Border>("PlayerCapsule");
  var details=panel.Find<StackPanel>("BarDetails");
  var artist=panel.Txt("BarArtist");var fill=panel.Find<Border>("TrackFill");
  panel.Txt("BarTitle").Text="Случайная · очень длинное название трека";
  artist.Text="LOBODA · Дуэт";panel.Show("PlayerCapsule",true);
  foreach(int width in new[]{92,99,128}){
   details.Width=width;panel.Btn("Media").Width=width+44;
   panel.Show("BarDetails",true);panel.Show("BarArtist",true);panel.Show("TrackLine",true);
   // Flush WPF child invalidations before reusing the same parent measure constraint.
   panel.w.UpdateLayout();capsule.InvalidateMeasure();
   capsule.Measure(new Size(500,48));capsule.Arrange(new Rect(new Point(),capsule.DesiredSize));
   double gap=fill.TranslatePoint(new Point(),artist).Y-artist.ActualHeight;
   if(gap<3||artist.ActualHeight<12||Math.Abs(fill.ActualWidth-width)>1||
      fill.TranslatePoint(new Point(0,fill.ActualHeight),capsule).Y>capsule.ActualHeight-1)
    throw new InvalidDataException("Player gap "+gap+" artist "+artist.ActualHeight+" width "+fill.ActualWidth+"/"+width+" bottom "+fill.TranslatePoint(new Point(0,fill.ActualHeight),capsule).Y+"/"+capsule.ActualHeight);
  }
  panel.Music();host.Progress();
  host.CheckWidgets(panel);
  host.CheckPrivacy(panel);
  host.CheckAgenda(panel);
  host.CheckControlCenter(panel);
  host.CheckProfiles();
  host.CheckSmartFolders();
  host.CheckBatteryConnections(panel);
  host.CheckBatteryHistory(panel);
  host.CheckTileStyles(panel);
  string report=host.TestUI(panel);
  var meter=host.memory.NewInterval();
  if(!meter.Sample()||meter.Count!=1||meter.DisplayTotal<=0||meter.DisplayMain!=meter.DisplayTotal||
     meter.DisplayMain>meter.TotalBytes||meter.Cpu!=-1)throw new InvalidDataException("Счётчики памяти VeloraBar");
  report+="\n"+meter.Metric+" при проверке   "+(meter.DisplayTotal/1048576d).ToString("F1")+" МБ.";
  host.ending=true;host.settings.Close();panel.Dispose();app.Shutdown();
  if(quiet)Console.WriteLine(report);else MessageBox.Show(report+"\nПанель Windows и профиль не менялись.","VeloraBar");
  return 0;
 }
}

internal sealed partial class Aura {
 void CheckPowerMenu(){
  var power=Inspect<Button>(launcher).Single(b=>Equals(b.ToolTip,"Питание недоступно в деморежиме"));
  if(!power.IsVisible||power.IsEnabled||power.ActualWidth<32)throw new InvalidDataException("Кнопка питания");
  foreach(bool sleep in new[]{false,true})foreach(bool pending in new[]{false,true}){
   var menu=LaunchMenu(launcher);
   var calls=new System.Collections.Generic.List<PowerAction>();
   PowerOptions(menu,sleep,pending,calls.Add);
   var expected=new System.Collections.Generic.List<PowerAction>{PowerAction.Lock};
   if(sleep)expected.Add(PowerAction.Sleep);
   expected.Add(PowerAction.Off);expected.Add(PowerAction.Restart);
   if(pending){expected.Add(PowerAction.UpdateOff);expected.Add(PowerAction.UpdateRestart);}
   expected.Add(PowerAction.Updates);
   foreach(MenuItem item in menu.Items)item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   if(!calls.SequenceEqual(expected))throw new InvalidDataException("Команды питания");
  }
  if(WindowsPower.Flags(PowerAction.Off)!=8||WindowsPower.Flags(PowerAction.Restart)!=4||
     WindowsPower.Flags(PowerAction.UpdateOff)!=72||WindowsPower.Flags(PowerAction.UpdateRestart)!=68)
   throw new InvalidDataException("Режимы выключения");
 }
}
