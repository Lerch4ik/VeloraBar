using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

internal sealed partial class Aura {
 static readonly string[] pages={"Панель задач","Значки и окна","Сценарии","Музыка и звук","Часы и погода","Устройства","Профили","Система"};
 static readonly string[] navIcons={"\uE7F4","\uE8A9","\uE945","\uE8D6","\uE823","\uE772","\uE790","\uE713"};
 static readonly string[][] parts={
  new[]{"Оформление","Фон и блоки","Виджеты","Поведение"},
  new[]{"Значки","Анимации","Миниатюры","Пуск и папки"},
  new string[0],new string[0],new[]{"Дата и время","Часы на обоях","Погода"},
  new string[0],new string[0],new[]{"Общие","Диагностика"}
 };
 static readonly string[][] keywords={
  new[]{"стиль акрил mica слюда размытие насыщенность динамический высота панели отступ снизу размер стекло компактный плавающий док сплошной по окну объединять прозрачность панели",
   "экран монитор расположение цвет блоки размеры высота блока плотность скругление прозрачность фона адаптивный оттенок обои обоев wallpaper engine живые индиго океан",
   "экран монитор виджеты микрофон камера конфиденциальность погода видимость порядок трей батарея корзина раскладка язык сеть полноэкранный скрывать закреплённые",
   "автоскрытие автоматически скрывать штатная стандартная windows дополнительные мониторы боковые"},
  new[]{"размер расстояние отступы между значками рамка количество окон приложения скругление индикатор полоска полоски палочка линия длина ширина толщина открытые активное фоновые точки",
   "эффект движение подскок масштаб пульс наклон подъём увеличение длительность подсветка запуск",
   "предпросмотр наведение задержка превью переключение discord дискорд камера звонки",
   "открытие клавиша win пуск папки сетка столбцы значков в ряду файлы закрепления категории группировать умные папки синхронизация ярлыки импорт недавно открытые окна все приложения история запусков"},
  new[]{"игры рабочий стол ярлыки ночь скрытие браузер"},
  new[]{"плеер трек обложка визуализатор полосы волна точки колёсико менять громкость плеера колёсиком менять общую громкость колёсиком микшер звук индикатор громкость перемотка градиент поиск"},
  new[]{"секунды дата время","обои глубина дублировать редактор рабочий стол","город погода показывать погоду прогноз met norway open-meteo координаты"},
  new[]{"история заряда скрытые устройства значок переименовать заряд устройств низкий заряд батарея мышь уведомления процент порог"},
  new[]{"цвет тема мои профили сброс восстановить исходный вид стили сохранить экспорт импорт оформление сирень лагуна роза"},
  new[]{"проверять обновления автообновление канал тестовые версии очистка возврат откат github автозапуск автозагрузка запускать при входе в windows папка версии поправка центра окна производительность расход экономия бездействие центр дополнительно","память диагностика процессор фокус переключение журнал"}
 };
 StackPanel groups;
 WrapPanel tabs;
 int part;
 bool emptySearch;
 static TextBlock Glyph(string code,double size){
  return new TextBlock{Text=code,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }
 void Navigate(int index,int sub=0){
  part=sub;page=index;Page(index);
 }
 int MatchPart(int index,string term){
  if(term=="")return 0;
  var choices=keywords[index];
  for(int n=0;n<choices.Length;n++){
   string title=parts[index].Length==0?"":parts[index][n];
   if((title+" "+choices[n]).ToLowerInvariant().Replace('ё','е').Contains(term))return n;
  }
  return pages[index].ToLowerInvariant().Contains(term)?0:-1;
 }
 void FilterSettings(){
  string term=search.Text.Trim().ToLowerInvariant().Replace('ё','е');
  int match=-1,sub=0;
  for(int i=0;i<pages.Length;i++){
   int found=MatchPart(i,term);
   nav.Children[i].Visibility=V(found>=0);
   if(found>=0&&match<0){match=i;sub=found;}
  }
  if(match<0){
   emptySearch=true;editing=false;displayList=null;
   foreach(var bar in bars)bar.Style();
   groups.Children.Clear();tabs.Children.Clear();scope.Text="";
   pageTitle.Text="Ничего не найдено";
   Heading("Попробуй другой запрос");
   Hint("Например, «плотность», «пуск» или «заряд».");
   ActionButton(content,"Очистить поиск",()=>search.Clear());return;
  }
  if(term==""){if(emptySearch)Page(page);return;}
  if(emptySearch||page!=match||part!=sub)Navigate(match,sub);
 }
 void SettingsLayout(Window w,Action commit){
  w.ResizeMode=ResizeMode.CanResize;
  System.Windows.Shell.WindowChrome.SetWindowChrome(w,new System.Windows.Shell.WindowChrome{
   CaptionHeight=0,GlassFrameThickness=new Thickness(0),ResizeBorderThickness=new Thickness(6),
   UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0)
  });
  w.SourceInitialized+=delegate{AuraDesk.SettingsFrame(new System.Windows.Interop.WindowInteropHelper(w).Handle);};
  w.MinWidth=Math.Min(800,w.Width);w.MinHeight=Math.Min(555,w.Height);
  w.Resources[typeof(CheckBox)]=w.FindResource("SettingsSwitch");
  var root=new DockPanel();w.Content=root;
  var side=Child(root,new DockPanel{Width=240,Background=Paint("#080916",.36)});
  var brand=Child(side,new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(23,23,10,20),Background=Brushes.Transparent});
  DockPanel.SetDock(brand,Dock.Top);
  brand.MouseLeftButtonDown+=delegate{w.DragMove();};
  Child(brand,new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,2 L7,2 14,17 21,2 28,2 17,25 11,25 Z M10,2 L18,2 14,11 Z"),VerticalAlignment=VerticalAlignment.Center}).SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Accent");
  Label(brand,"VeloraBar",20,true).Margin=new Thickness(10,0,6,0);
  Label(brand,UpdatePackage.CurrentVersion,12,true).SetResourceReference(TextBlock.ForegroundProperty,"Accent");
  var field=Child(side,new Border{BorderThickness=new Thickness(1),BorderBrush=Paint("#23FFFFFF"),CornerRadius=new CornerRadius(10),Margin=new Thickness(14,0,14,18),Background=Paint("#0EFFFFFF")});
  DockPanel.SetDock(field,Dock.Top);
  var box=new DockPanel{Height=38};field.Child=box;
  Child(box,Glyph("\uE721",15)).Margin=new Thickness(12,0,7,0);
  var clear=ActionButton(box,"×",()=>{search.Clear();search.Focus();});
  clear.Visibility=Visibility.Collapsed;clear.ToolTip="Очистить поиск";clear.Padding=new Thickness(6,0,6,0);clear.Background=Brushes.Transparent;DockPanel.SetDock(clear,Dock.Right);
  var input=Child(box,new Grid());
  var placeholder=Child(input,new DockPanel{IsHitTestVisible=false,Opacity=.65});
  var shortcut=Label(placeholder,"Ctrl + F",12);shortcut.Margin=new Thickness(0,0,12,0);DockPanel.SetDock(shortcut,Dock.Right);
  Label(placeholder,"Поиск",13);
  search=Child(input,new TextBox{MaxLength=70,Margin=new Thickness(0),Padding=new Thickness(2,0,2,0),VerticalContentAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,ToolTip="Поиск настроек   ·   Ctrl + F"});
  search.IsKeyboardFocusWithinChanged+=delegate{field.BorderBrush=search.IsKeyboardFocusWithin?Paint(Accent):Paint("#23FFFFFF");};
  search.TextChanged+=delegate{clear.Visibility=V(search.Text.Length>0);placeholder.Visibility=V(search.Text.Length==0);FilterSettings();};
  var bottom=Child(side,new StackPanel{Margin=new Thickness(14,8,14,14)});
  DockPanel.SetDock(bottom,Dock.Bottom);
  var status=Label(bottom,"",12);status.MaxHeight=64;status.Opacity=.88;
  var updates=Child(bottom,new System.Windows.Controls.Primitives.UniformGrid{Columns=2});
  ActionButton(updates,"Что нового",()=>ReleaseNotes(false));
  var update=Child(updates,new Button{Background=Paint(Accent,.2)});
  BindUpdate(w,update,status,commit);
  foreach(Button b in updates.Children){b.Padding=new Thickness(2,7,2,7);b.FontSize=13;}
  var leave=ActionButton(bottom,demo?"Завершить демо":"Вернуть панель Windows",()=>{if(!demo)Startup=false;Quit();});
  if(!demo)leave.ToolTip="Закрыть VeloraBar и отключить её автозапуск";
  leave.Foreground=Paint("#FFBAAC");leave.Background=Brushes.Transparent;leave.FontSize=13;
  nav=new StackPanel{Margin=new Thickness(14,0,10,0)};
  var menuView=Child(side,new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  for(int n=0;n<pages.Length;n++){
   int i=n;
   var btn=ActionButton(nav,pages[i],()=>Navigate(i,Math.Max(0,MatchPart(i,search.Text.Trim().ToLowerInvariant().Replace('ё','е')))));
   btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Margin=new Thickness(0,2,4,2);btn.Padding=new Thickness(14,0,6,0);btn.Height=43;
   var line=new StackPanel{Orientation=Orientation.Horizontal};btn.Content=line;
   Child(line,Glyph(navIcons[i],17)).Margin=new Thickness(0,0,10,0);
   var title=Label(line,pages[i],14,true);title.SetBinding(TextBlock.ForegroundProperty,new System.Windows.Data.Binding("Foreground"){Source=btn});
   System.Windows.Automation.AutomationProperties.SetName(btn,pages[i]);
  }
  var body=Child(root,new DockPanel());
  var top=Child(body,new DockPanel{Margin=new Thickness(24,16,18,14),Background=Brushes.Transparent});DockPanel.SetDock(top,Dock.Top);
  var close=ActionButton(top,"",w.Close);close.Content=Glyph("\uE8BB",13);close.ToolTip="Закрыть без сохранения";DockPanel.SetDock(close,Dock.Right);
  var minimize=ActionButton(top,"",()=>w.WindowState=WindowState.Minimized);minimize.Content=Glyph("\uE921",13);minimize.ToolTip="Свернуть";DockPanel.SetDock(minimize,Dock.Right);
  pageTitle=Label(top,"",26,true);pageTitle.TextWrapping=TextWrapping.NoWrap;pageTitle.TextTrimming=TextTrimming.CharacterEllipsis;
  top.MouseLeftButtonDown+=delegate{w.DragMove();};
  tabs=Child(body,new WrapPanel{Margin=new Thickness(25,0,14,14)});DockPanel.SetDock(tabs,Dock.Top);
  var lineBorder=Child(body,new Border{BorderBrush=Paint("#18FFFFFF"),BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(24,10,23,10)});
  DockPanel.SetDock(lineBorder,Dock.Bottom);
  var foot=new DockPanel();lineBorder.Child=foot;
  Button save=null;
  save=ActionButton(foot,"Готово",()=>{
   commit();
   save.Content=demo?"Применено":"Сохранено";
   Defer("Подтверждение сохранения",1300,()=>save.Content="Готово",true);
   ApplySettings();
  });
  save.ToolTip="Сохранить без закрытия окна (Ctrl + S)";
  save.SetResourceReference(Control.BackgroundProperty,"Accent");save.Foreground=Paint("#17162A");save.FontWeight=FontWeights.SemiBold;save.MinWidth=106;DockPanel.SetDock(save,Dock.Right);
  var cancel=ActionButton(foot,"Отмена",w.Close);cancel.ToolTip="Закрыть и отменить несохранённые правки";cancel.MinWidth=88;DockPanel.SetDock(cancel,Dock.Right);
  scope=Label(foot,"",13);scope.Opacity=.73;
  groups=new StackPanel{Margin=new Thickness(26,0,21,6)};
  view=Child(body,new ScrollViewer{Content=groups,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,5,0)});
  view.Template=menuView.Template=(ControlTemplate)w.FindResource("SettingsScroll");
  w.PreviewKeyDown+=(s,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.Control)return;
   if(e.Key==Key.F){search.Focus();search.SelectAll();e.Handled=true;}
   if(e.Key==Key.S){save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;}
  };
 }
 void BuildTabs(){
  tabs.Children.Clear();tabs.Visibility=V(parts[page].Length>0);
  for(int n=0;n<parts[page].Length;n++){
   int index=n;
   var tab=ActionButton(tabs,parts[page][n],()=>Navigate(page,index));
   tab.Margin=new Thickness(0,0,4,4);tab.Padding=new Thickness(12,8,12,8);
   tab.Background=part==index?Paint(Accent,.18):Brushes.Transparent;
   tab.Foreground=part==index?Paint(Accent):Paint("#C2C5D6");
   tab.FontWeight=FontWeights.SemiBold;
  }
  for(int n=0;n<pages.Length;n++){
   var b=(Button)nav.Children[n];
   b.Background=n==page?Paint(Accent,.16):Brushes.Transparent;
   b.Foreground=n==page?Paint(Accent):Paint("#D7D9EB");
  }
 }
 void Heading(string text,int section=0){
  var card=Child(groups,new Border{Visibility=V(emptySearch||section==part),Background=Paint("#0AFFFFFF"),BorderBrush=Paint("#13FFFFFF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(15),Padding=new Thickness(15,12,15,12),Margin=new Thickness(0,0,0,13)});
  content=new StackPanel();card.Child=content;
  if(text!="")Label(content,text,16,true).Margin=new Thickness(5,2,5,10);
 }
 void MarkChoice(Button b,bool active){
  b.Background=active?Paint(Accent,.19):Paint("#0EFFFFFF");
  b.Foreground=active?Paint(Accent):Paint("#E7E8F4");
  b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
 }
 void ChoiceFace(Button button,string[] names,int index){
  bool skin=names[0]=="Сплошной",theme=names[0]=="Сирень";
  if(!skin&&!theme&&names[0]!="Из темы")return;
  var face=new StackPanel{Orientation=skin?Orientation.Vertical:Orientation.Horizontal};
  button.Content=face;
  System.Windows.Automation.AutomationProperties.SetName(button,names[index]);
  if(skin){
   var canvas=Child(face,new Canvas{Width=112,Height=34,Margin=new Thickness(0,1,0,6),ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Center});
   var gradient=new LinearGradientBrush(Color.FromRgb(51,58,98),((SolidColorBrush)Paint(Accent)).Color,15);
   Child(canvas,new Border{Width=112,Height=34,CornerRadius=new CornerRadius(6),Background=gradient});
   var finish=new PanelFinish();
   finish.Select(index,((SolidColorBrush)Paint(Surface)).Color,((SolidColorBrush)Paint(Accent)).Color);
   bool flat=index==0||index==3||index==5;
   if(index==5){
    var window=Child(canvas,new Border{Width=106,Height=12,CornerRadius=new CornerRadius(3,3,0,0),Background=Paint("#F1F2FF",.78)});
    Canvas.SetLeft(window,3);Canvas.SetTop(window,5);
   }
   double y=flat?index==3?22:18:15;
   Action<double,double> plate=(x,width)=>{
    var bg=Child(canvas,new Border{Width=width,Height=flat?34-y:15,CornerRadius=new CornerRadius(flat?0:index==4?8:4)});
    finish.Apply(bg,Profile.StyleDensity(index)/100d,flat);
    Canvas.SetLeft(bg,x);Canvas.SetTop(bg,y);
   };
   if(flat)plate(0,112);
   else{plate(4,20);plate(30,52);plate(88,20);}
   foreach(int x in new[]{10,16,38,46,54,62,70,92,98}){
    var dot=Child(canvas,new Border{Width=4,Height=4,CornerRadius=new CornerRadius(1),Background=x==54?Paint("#7FEFE1"):Paint("#FFFFFF",.9)});
    Canvas.SetLeft(dot,x);Canvas.SetTop(dot,y+(flat?(34-y)/2:7)-2);
   }
  }else{
   var colors=theme?new[]{"#BCACFF","#70E3DF","#FFACC9"}:new[]{Surface,"#252147","#103341","#422239","#123929","#282A32"};
   Child(face,new Border{Width=18,Height=18,Margin=new Thickness(0,0,8,0),CornerRadius=new CornerRadius(9),Background=Paint(colors[index]),BorderThickness=new Thickness(1),BorderBrush=Paint("#70FFFFFF")});
  }
  var label=Label(face,names[index],14);label.Margin=new Thickness(0);label.HorizontalAlignment=HorizontalAlignment.Center;
 }
}
