using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckPanelStyles(Bar bar){
  var saved=p;var previous=draft;var rail=bar.Find<Border>("AppRail");
  var center=bar.Find<Border>("CenterPlate");var shell=bar.Find<Border>("Shell");
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Оформление · "+name);};
  try{
   draft=new Profile("{}");screen="main";block="Center";
   C.studio["Merge"]=false;C.studio["main:Center:height"]=61;
   Navigate(0);bar.Position();bar.w.UpdateLayout();settings.UpdateLayout();
   var floating=center.Background;
   TestChoice("Стекло",()=>C.Skin==2);
   check(center.IsVisible&&center.Background!=floating&&center.Background.Opacity==.6&&center.BorderThickness.Top>0,"стекло в отдельных блоках");
   settings.UpdateLayout();
   if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1"){
    var area=(FrameworkElement)settings.Content;
    var render=new RenderTargetBitmap((int)area.ActualWidth,(int)area.ActualHeight,96,96,PixelFormats.Pbgra32);
    var back=new DrawingVisual();
    using(var dc=back.RenderOpen())dc.DrawRectangle(settings.Background,null,new Rect(area.RenderSize));
    render.Render(back);render.Render(area);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(render));
    using(var output=File.Create(Path.Combine(Dir,"appearance.png")))png.Save(output);
   }
   var slider=Inspect<Slider>(settings).Single(s=>s.IsVisible&&System.Windows.Automation.AutomationProperties.GetName(s)=="Прозрачность панели");
   check(slider.Value==40,"прозрачность стиля в настройках");
   slider.Value=27;
   check(center.Background.Opacity==.73&&bar.Find<Border>("TrayPlate").Background.Opacity==.73,"предпросмотр прозрачности");
   var heightSlider=Inspect<Slider>(settings).Single(s=>s.IsVisible&&s.Minimum==48&&s.Maximum==76);
   heightSlider.Value=48;heightSlider.Value=68;
   TestChoice("Компактный",()=>C.Skin==3&&C.BarHeight==48);
   TestChoice("Док",()=>C.Skin==4&&C.BarHeight==68);
   check(center.Height==61&&center.CornerRadius.TopLeft==32&&center.Background.Opacity==.73,"сохранение ручных размеров и прозрачности");
   // Force a real overflow in the WPF ScrollViewer, even on a large display.
   rail.MinWidth=bar.w.Width*3;C.studio["Merge"]=true;bar.Style();bar.w.UpdateLayout();
   TestChoice("Плавающий",()=>!bar.Separate);
   var merged=shell.Background;
   TestChoice("Стекло",()=>!bar.Separate);
   check(!center.IsVisible&&shell.Background!=merged&&shell.Background.Opacity==.73&&shell.BorderThickness.Top>0,"стекло при объединении");
   settings.UpdateLayout();
   var restore=Inspect<Button>(settings).Single(x=>x.IsVisible&&Equals(x.Content,"Вернуть прозрачность стиля"));
   restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   check(shell.Background.Opacity==.6,"сброс прозрачности");
   rail.MinWidth=0;C.studio["Merge"]=false;bar.Style();bar.w.UpdateLayout();
   Navigate(6);TestChoice("Лагуна",()=>Surface=="#10232E");
   var lagoon=center.Background;
   TestChoice("Роза",()=>Surface=="#271C29"&&center.Background!=lagoon);
   settings.UpdateLayout();
   var save=Inspect<Button>(settings).Single(x=>x.ToolTip as string=="Сохранить без закрытия окна (Ctrl + S)");
   save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Navigate(0);TestChoice("Сплошной",()=>!bar.Separate);
   draft=null;p=new Profile(Profile.Json.Serialize(p.data));bar.Style();
   check(bar.Separate&&C.Skin==2&&Surface=="#271C29"&&center.Background.Opacity==.6&&center.Height==61,"сохранение, отмена и повторная загрузка");
   CheckWindowShape(bar);
   if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")=="1")RenderPanelStyles(bar);
  }finally{
   rail.MinWidth=0;p=saved;draft=previous;Navigate(0);
   bar.Position();bar.Style();bar.Apps();bar.Music();bar.Time();
  }
  Console.WriteLine("PASS: live WPF panel styles, merged and separate glass, custom sizing, theme, save, discard and reload");
 }

 void CheckWindowShape(Bar bar){
  var old=active;var saved=p;
  var probe=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
   Width=300,Height=180,ShowActivated=false,AllowsTransparency=true,Opacity=0};
  try{
   p=p.Copy();C.options["Skin"]=5;C.studio["Merge"]=false;
   var d=bar.d;
   probe.Show();active=new WindowInteropHelper(probe).Handle;
   bar.Style();
   Action<int,int,int,int,bool> check=(x,y,width,height,solid)=>{
    if(!AuraDesk.Place(active,x,y,width,height))throw new InvalidDataException("Позиция окна");
    RefreshWindowStyles();
    if(bar.Separate==solid||bar.E("CenterPlate").IsVisible==solid||
       Grid.GetRowSpan(bar.E("Shell"))!=(solid?2:1))
     throw new InvalidDataException("По окну "+width+"x"+height+" solid="+solid);
   };
   int w=d.Right-d.Left,h=d.Bottom-d.Top;
   check(d.Left,d.Top,w/2,h,false);
   check(d.WorkLeft,d.WorkTop,d.WorkRight-d.WorkLeft,d.WorkBottom-d.WorkTop,true);
   check(d.Left+30,d.Top+30,w-60,h-60,false);
   check(d.Left,d.Top,w,h,true);
   check(d.Left,d.Top,w/2,h/2,false);
   Console.WriteLine("PASS: adaptive panel islands, work area, normal window, fullscreen and restore");
   // Exercise the secondary bar path on a single-monitor runner. The active
   // handle is cleared to model focus leaving this display.
   try{
    bar.d.Flags=0;bar.d.Name="aux";
    var source=active;
    check(d.Left,d.Top,w,h,true);
    active=IntPtr.Zero;
    Action<int,int,bool> resize=(width,height,solid)=>{
     if(!AuraDesk.Place(source,d.Left,d.Top,width,height))throw new InvalidDataException("Позиция второго окна");
     RefreshWindowStyles();
     if(bar.skin!=5||bar.Separate==solid||bar.E("CenterPlate").IsVisible==solid)
      throw new InvalidDataException("Вторая панель при смене фокуса");
    };
    resize(w,h,true);resize(w/2,h,false);resize(w,h,true);
    C.studio["aux:independent"]=true;C.InitializeScreen("aux");
    C.options["Skin"]=1;
    resize(w/2,h,false);resize(w,h,true);
    probe.Hide();RefreshWindowStyles();
    AuraDesk.SolidPanel(d,IntPtr.Zero,Pid,8,ref source);
    if(source!=IntPtr.Zero)
     throw new InvalidDataException("Скрытое окно осталось активным");
    Console.WriteLine("PASS: secondary panel linked and independent, unfocused resize and restore");
   }finally{bar.d=d;}
  }finally{active=old;p=saved;probe.Close();bar.Style();}
 }

 void RenderPanelStyles(Bar bar){
  const int width=812;
  var display=bar.d;
  var focus=active;
  var window=new Window{ShowInTaskbar=false,Opacity=0,AllowsTransparency=true,WindowStyle=WindowStyle.None,WindowState=WindowState.Maximized};
  var samples=new StackPanel{Width=width,Background=Paint("#10131E")};
  var apps=new[]{ExplorerExecutable,Exe,Path.Combine(Environment.SystemDirectory,"notepad.exe")};
  try{
   draft=new Profile("{}");C.studio["Merge"]=false;C.studio["Flow"]=false;
   C.options["SeeDevices"]=false;C.options["SeeDesktopIcons"]=false;
   foreach(string path in apps){
    if(!File.Exists(path))continue;
    using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(path)){
     if(icon==null)continue;
     var app=new Item{id="sample:"+path,name=Path.GetFileName(path),path=path,folder="",pin=new System.Collections.Generic.Dictionary<string,object>()};
     items.Add(app);icons[app.id]=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(32,32));
    }
   }
   bar.d.Right=display.Left+(int)Math.Round(width*PresentationSource.FromVisual(bar.w).CompositionTarget.TransformToDevice.M11);
   bar.Position();bar.Style();bar.Apps();bar.Txt("Temperature").Text="5°C";bar.ShowTime("14:28","27.12.2026");
   foreach(int skin in new[]{1,2,4,0,3,5}){
    if(skin==5){
     window.Show();active=new WindowInteropHelper(window).Handle;
    }
    C.options["Skin"]=skin;bar.Position();bar.Style();bar.Music();bar.w.UpdateLayout();
    if(skin==5&&bar.Separate)throw new InvalidDataException("Панель не реагирует на развёрнутое окно");
    var scroll=bar.Find<ScrollViewer>("AppScroll");
    var start=bar.E("Start");
    var x=start.TranslatePoint(new Point(),scroll).X;
    if(x<0||x+start.ActualWidth>scroll.ActualWidth||scroll.ScrollableWidth>1)
     throw new InvalidDataException("Start clipped at "+skin+" x="+x+" width="+scroll.ActualWidth+" extent="+scroll.ExtentWidth+" viewport="+scroll.ViewportWidth);
    var stage=bar.E("Stage");
    var pixels=new RenderTargetBitmap(width*2,(int)Math.Ceiling(stage.ActualHeight*2),192,192,PixelFormats.Pbgra32);
    pixels.Render(stage);
    var label=Label(samples,new[]{"Сплошной","Плавающий","Стекло","Компактный","Док","По окну  ·  окно развёрнуто"}[skin],15,true);
    label.FontFamily=new FontFamily("Segoe UI");label.Margin=new Thickness(16,10,0,8);label.Foreground=Brushes.White;
    var wallpaper=new LinearGradientBrush(Color.FromRgb(51,64,100),Color.FromRgb(13,60,78),15);
    wallpaper.GradientStops.Add(new GradientStop(Color.FromRgb(122,100,147),.28));
    wallpaper.GradientStops.Add(new GradientStop(Color.FromRgb(48,108,136),.68));
    Child(samples,new Border{Height=94,Background=wallpaper,Child=new Image{Source=pixels,VerticalAlignment=VerticalAlignment.Bottom,Stretch=Stretch.None}});
   }
   samples.Measure(new Size(width,double.PositiveInfinity));
   samples.Arrange(new Rect(new Point(),samples.DesiredSize));samples.UpdateLayout();
   var sheet=new RenderTargetBitmap(width*2,(int)Math.Ceiling(samples.ActualHeight*2),192,192,PixelFormats.Pbgra32);
   sheet.Render(samples);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(sheet));
   using(var output=File.Create(Path.Combine(Dir,"styles.png")))png.Save(output);
  }finally{
   bar.d=display;active=focus;window.Close();
   foreach(string path in apps){items.RemoveAll(i=>i.id=="sample:"+path);icons.Remove("sample:"+path);}
  }
 }
}
