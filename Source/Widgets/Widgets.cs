using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Input;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Globalization;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 static ResourceDictionary styles;
 Window card,plain;
 FrameworkElement anchor;
 bool preview,mixer;
 readonly Dictionary<string,bool> discord=new Dictionary<string,bool>();
 static TextBlock Label(Panel parent,string text,double size=14,bool bold=false){
  var label=new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(5,5,5,5),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
  if(parent!=null)parent.Children.Add(label);return label;
 }
 static Button ActionButton(Panel panel,string title,Action click){
  var b=new Button{Content=title};if(panel!=null)panel.Children.Add(b);
  b.Click+=delegate{try{click();}catch(Exception ex){Log(ex);Error(ex.Message);}};return b;
 }
 static T Child<T>(Panel parent,T child)where T:UIElement{parent.Children.Add(child);return child;}
 static void Menu(ContextMenu menu,string caption,Action run,string icon=null){
  var item=new MenuItem{Header=caption,Icon=icon};menu.Items.Add(item);
  item.Click+=delegate{try{run();}catch(Exception ex){Log(ex);Error(ex.Message);}};
 }
 sealed partial class Bar {
  // A non-activating taskbar cannot rely on WPF capture outside this process.
  // Observe button-down only while the menu exists. Never swallow or replay input.
  sealed class MenuWatch {
   delegate IntPtr Proc(int code,IntPtr message,IntPtr data);
   [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookExW(int id,Proc proc,IntPtr module,uint thread);
   [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
   [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
   [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
   [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
   [StructLayout(LayoutKind.Sequential)] struct Bounds {internal int left,top,right,bottom;}
   readonly Proc callback;
   readonly ContextMenu menu;
   internal IntPtr hook;
   internal MenuWatch(ContextMenu target){
    menu=target;callback=OnMouse;
    hook=SetWindowsHookExW(14,callback,GetModuleHandle(null),0);
    if(hook==IntPtr.Zero)Log(new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
   }
   internal void Stop(){
    if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
    hook=IntPtr.Zero;
   }
   IntPtr OnMouse(int code,IntPtr message,IntPtr data){
    int m=(int)message;
    if(code>=0&&(m==0x201||m==0x204||m==0x207||m==0x20B)){
     try{Down(Marshal.ReadInt32(data),Marshal.ReadInt32(data,4));}catch(Exception ex){Log(ex);}
    }
    return CallNextHookEx(IntPtr.Zero,code,message,data);
   }
   internal void Down(int x,int y){
    var src=PresentationSource.FromVisual(menu) as HwndSource;
    Bounds r;
    if(src==null||!GetWindowRect(src.Handle,out r)||x>=r.left&&x<r.right&&y>=r.top&&y<r.bottom)return;
    menu.Dispatcher.BeginInvoke(new Action(()=>{if(hook!=IntPtr.Zero&&menu.IsOpen)menu.IsOpen=false;}));
   }
  }
  ContextMenu openMenu;

  void ShowMenu(ContextMenu menu,FrameworkElement button){
   if(openMenu!=null)openMenu.IsOpen=false;
   MenuWatch watch=null;
   menu.StaysOpen=false;
   menu.Opened+=delegate{
    openMenu=menu;watch=new MenuWatch(menu);Wings();
   };
   menu.Closed+=delegate{
    if(watch!=null)watch.Stop();
    if(openMenu!=menu)return;
    openMenu=null;
    if(!closed&&!a.ending){HoldPanel(260);Wings();}
   };
   var owner=Window.GetWindow(button);
   menu.Style=owner.Resources[typeof(ContextMenu)] as Style;menu.ItemContainerStyle=owner.Resources["SystemMenuItem"] as Style;
   foreach(string key in new[]{"Accent","Tint","Surface"})menu.Resources[key]=owner.Resources[key];
   menu.PlacementTarget=button;menu.Placement=PlacementMode.MousePoint;menu.IsOpen=true;
  }
 }
 Window Frame(string title,double width,bool round=true){
  if(styles==null)styles=(ResourceDictionary)XamlReader.Parse(File.ReadAllText(ResourceFile("Theme.xaml")));
  var w=new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Topmost=true,Width=width,SizeToContent=SizeToContent.Height,Background=Paint(Surface),Foreground=Brushes.White,FontFamily=new FontFamily("Segoe UI"),FontSize=14,UseLayoutRounding=true};
  w.Resources.MergedDictionaries.Add(styles);w.Resources["Accent"]=Paint(Accent);
  if(round)w.SourceInitialized+=delegate{AuraDesk.RoundPreview(new WindowInteropHelper(w).Handle);};
  // Let nested pages (Wi-Fi/Bluetooth) handle Escape before the frame.
  w.KeyDown+=(s,e)=>{if(e.Key==Key.Escape&&w!=launcher){
   if(w==settings&&search!=null&&search.Text.Length>0){search.Clear();e.Handled=true;return;}
   e.Handled=true;w.Close();
  }};return w;
 }
 void CloseCard(){if(card!=null)card.Close();}
 void HidePreview(FrameworkElement button){
  if(!preview||anchor!=button)return;
  var current=card;
  Defer("Скрыть миниатюру",peek!=null&&peek.Offset?1150:260,()=>{
   if(preview&&card==current&&anchor==button&&!button.IsMouseOver&&!current.IsMouseOver)CloseCard();
  },true);
 }
 StackPanel Card(FrameworkElement target,string title,int width=368,Action preferences=null,Action<DockPanel> header=null){
  CloseLauncher();
  bool same=target==anchor;CloseCard();if(same)return null;
  anchor=target;preview=false;
  var w=card=Frame(title,width);w.ShowActivated=true;
  bool compact=preferences!=null||header!=null;
  var root=new DockPanel{Margin=compact?new Thickness(13,10,13,12):new Thickness(14,12,14,14)};w.Content=root;
  var head=Child(root,new DockPanel{Margin=new Thickness(0,0,0,7)});DockPanel.SetDock(head,Dock.Top);
  if(header!=null)header(head);
  else if(compact){
   var x=Mini(head,"\uE8BB","Закрыть",CloseCard);x.Width=28;x.Background=Brushes.Transparent;DockPanel.SetDock(x,Dock.Right);
   var gear=Mini(head,"\uE713",title=="Звук"?"Параметры звука Windows":"Настройки плеера",preferences);
   gear.Width=28;gear.Background=Brushes.Transparent;DockPanel.SetDock(gear,Dock.Right);
  }else{
   var x=ActionButton(head,"×",CloseCard);x.Padding=new Thickness(10,4,10,4);DockPanel.SetDock(x,Dock.Right);
  }
  if(header==null){
   var caption=Label(head,title,compact?15:18,true);caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;
  }
  var list=new StackPanel();var screen=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(Window.GetWindow(target)).Handle).Bounds;
  var dpi=PresentationSource.FromVisual(target).CompositionTarget.TransformToDevice.M11;
  var scroll=Child(root,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(120,screen.Height/dpi-190)});
  Action position=()=>{
   if(!target.IsLoaded||!w.IsVisible)return;
   var pos=target.PointToScreen(new Point(target.ActualWidth/2,0));
   int wide=(int)Math.Ceiling(w.ActualWidth*dpi),high=(int)Math.Ceiling(w.ActualHeight*dpi);
   AuraDesk.Place(new WindowInteropHelper(w).Handle,AuraDesk.Fit((int)pos.X-wide/2,wide,screen.Left+6,screen.Right-6),
     Math.Max(screen.Top+5,(int)pos.Y-high-(int)(12*dpi)),wide,high);
  };
  w.SizeChanged+=delegate{position();};w.ContentRendered+=delegate{position();};
  w.Deactivated+=delegate{Post(()=>{if(card==w&&!w.IsActive&&!target.IsMouseOver)CloseCard();});};
  w.Closed+=delegate{
   if(card!=w)return;
   if(mixer){AuraAudio.Close();mixer=false;}
   var host=Window.GetWindow(target);
   card=null;anchor=null;preview=false;
   foreach(var bar in bars)if(!bar.closed&&bar.w==host&&!ending)bar.HoldPanel(260);
   foreach(var b in bars)if(!b.closed)b.Wings();
  };
  w.Left=screen.Left;w.Top=screen.Top;
  Defer("Открыть окно",1,()=>{if(w==card&&target.IsLoaded){w.Show();w.Activate();}else if(card==w)CloseCard();},true);
  return list;
 }
 void Calendar(FrameworkElement target){
  var l=Card(target,"Календарь",332);if(l==null)return;
  var date=DateTime.Today;var selected=date;var month=new DateTime(date.Year,date.Month,1);
  Action draw=null;draw=()=>{
   l.Children.Clear();var row=Child(l,new DockPanel());
   var left=ActionButton(row,"‹",()=>{month=month.AddMonths(-1);draw();});DockPanel.SetDock(left,Dock.Left);
   var right=ActionButton(row,"›",()=>{month=month.AddMonths(1);draw();});DockPanel.SetDock(right,Dock.Right);
   Label(row,month.ToString("MMMM yyyy",CultureInfo.GetCultureInfo("ru-RU")),16,true).TextAlignment=TextAlignment.Center;
   var grid=Child(l,new UniformGrid{Columns=7});
   foreach(var day in "Пн Вт Ср Чт Пт Сб Вс".Split(' '))Label(grid,day,12).TextAlignment=TextAlignment.Center;
   var start=month.AddDays(-((int)month.DayOfWeek+6)%7);
   for(int i=0;i<42;i++){
    var d=start.AddDays(i);var btn=ActionButton(grid,d.Day.ToString(),()=>{selected=d;draw();});
    btn.Padding=new Thickness(0);btn.ToolTip=d.ToLongDateString();btn.Opacity=d.Month==month.Month?1:.35;
    btn.Background=d==selected?Paint(Accent,.45):d==date?Paint(Accent,.17):Brushes.Transparent;
   }
   Label(l,selected.ToString("dddd, d MMMM yyyy",CultureInfo.GetCultureInfo("ru-RU"))).TextAlignment=TextAlignment.Center;
   ActionButton(l,"Сегодня",()=>{selected=date;month=new DateTime(date.Year,date.Month,1);draw();});
  };draw();
 }
 void Network(FrameworkElement target){
  var l=Card(target,"Подключение");if(l==null)return;
  Action render=()=>{
   l.Children.Clear();
   foreach(var net in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&n.OperationalStatus==OperationalStatus.Up)){
    Label(l,net.Name,15,true);
    Label(l,net.NetworkInterfaceType+"   ·   "+net.Speed/1000000+" Мбит/с",13).Opacity=.72;
   }
   if(l.Children.Count==0)Label(l,"Нет активных подключений");
   ActionButton(l,"Выбрать Wi-Fi",()=>Open("ms-availablenetworks:"));
   ActionButton(l,"Параметры сети",()=>Open("ms-settings:network-status"));
  };
  var host=card;
  NetworkAddressChangedEventHandler change=(s,e)=>Post(()=>{if(card==host)render();});
  NetworkChange.NetworkAddressChanged+=change;host.Closed+=delegate{NetworkChange.NetworkAddressChanged-=change;};render();
 }
}
