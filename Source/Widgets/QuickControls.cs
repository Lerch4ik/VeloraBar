using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Windows.Devices.Radios;

internal sealed partial class Aura {
 // Windows has no public WinRT setter for the system airplane or saver switch.
 // Treat these shell interfaces as optional and always re-read the resulting state.
 [ComImport,Guid("DB3AFBFB-08E6-46C6-AA70-BF9A34C30AB7"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IRadioManager {
  [PreserveSig] int IsSupported(out uint flags);
  [PreserveSig] int Instances(out IntPtr collection);
  [PreserveSig] int GetSystemRadioState(out int enabled,out int flags,out int reason);
  [PreserveSig] int SetSystemRadioState(int enabled);
 }
 static bool? Airplane(bool? desired=null){
  object server=null;
  try{
   server=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("581333F6-28DB-41BE-BC7A-FF201F12F3F6")));
   var manager=(IRadioManager)server;
   if(desired.HasValue&&manager.SetSystemRadioState(desired.Value?0:1)<0)return null;
   int state,flags,reason;
   if(manager.GetSystemRadioState(out state,out flags,out reason)<0||state<0||state>1)return null;
   return state==0;
  }catch(COMException){return null;}catch(InvalidCastException){return null;}
  finally{if(server!=null)Marshal.ReleaseComObject(server);}
 }
 [DllImport("ntdll.dll")]
 static extern int RtlPublishWnfStateData(ulong state,IntPtr type,ref int value,int size,IntPtr scope);
 static bool RequestSaver(bool on){
  // WNF_PO_ENERGY_SAVER_OVERRIDE, enable or disable temporarily.
  int value=on?1:0;
  return RtlPublishWnfStateData(0x41C6013DA3BC3075UL,IntPtr.Zero,ref value,4,IntPtr.Zero)==0;
 }
 sealed class SwitchTile {
  internal Button button;
  internal bool? state;
  internal string uri,title;
  internal TextBlock status;
  internal Control glyph;
  internal Border dot;
  internal Radio radio;
 }
 void PaintSwitch(SwitchTile tile,bool? state,bool busy=false){
  if(tile.uri=="network-wifi"&&state==false&&tile.state!=false){
   // The radio can be disabled on the main tile without opening the picker.
   recentWifi.Clear();wifiJobs.Clear();
  }
  tile.state=state;
  bool active=state==true;
  tile.button.Background=Paint(active?Accent:"#FFFFFF",active?.20:.065);
  tile.dot.Background=tile.glyph.Foreground=active?Paint(Accent):Paint("#BCBED0");
  tile.status.Text=busy?"Обновление…":state==null?"Параметры  ›":active?"Включено":"Выключено";
  HintButton(tile.button,tile.title+" · "+tile.status.Text+" · ПКМ — параметры Windows");
 }
 string networkSymbol="\uE774";
 void NetworkUpdated(object sender){
  Post(()=>Defer("Состояние подключения",300,ReadNetwork,true));
 }
 void ReadNetwork(){
  if(ending||demo)return;
  try{
   var profile=Windows.Networking.Connectivity.NetworkInformation.GetInternetConnectionProfile();
   networkSymbol=profile==null||profile.GetNetworkConnectivityLevel()==Windows.Networking.Connectivity.NetworkConnectivityLevel.None?"\uE774":
    profile.IsWlanConnectionProfile?"\uE701":profile.NetworkAdapter!=null&&profile.NetworkAdapter.IanaInterfaceType==6?"\uE839":"\uE968";
   foreach(var bar in bars)bar.UpdateNetwork();
  }catch(Exception ex){Log(ex);}
 }
 readonly LaptopPower laptopModes=new LaptopPower(AuraSystemBattery.Plugged);
 enum QuickPage{Main,Bluetooth,Display}
 void QuickControls(FrameworkElement target,QuickPage firstPage=QuickPage.Main){
  Button back=null,reload=null,powerSwitch=null,edit=null,display=null;
  var thumb=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(7),Margin=new Thickness(3,0,3,0)};
  var track=new Border{Child=thumb,Width=38,Height=20,CornerRadius=new CornerRadius(10)};
  TextBlock caption=null;
  var root=Card(target,"Быстрые настройки",392,null,head=>{
   back=Mini(head,"\uE72B","Назад",()=>{});back.Width=30;back.Visibility=Visibility.Collapsed;
   var close=Mini(head,"\uE8BB","Закрыть",CloseCard);close.Width=29;DockPanel.SetDock(close,Dock.Right);
   edit=Mini(head,"\uE70F","Изменить плитки",()=>{});edit.Width=30;DockPanel.SetDock(edit,Dock.Right);
   display=Mini(head,"\uE7F4","Управление экраном",()=>{});display.Width=30;DockPanel.SetDock(display,Dock.Right);
   reload=Mini(head,"\uE72C","Обновить список",()=>{});reload.Width=30;reload.Visibility=Visibility.Collapsed;DockPanel.SetDock(reload,Dock.Right);
   powerSwitch=Child(head,new Button{Content=track,Width=48,Height=28,Padding=new Thickness(0),Background=Brushes.Transparent,
    Tag="RadioSwitch",Visibility=Visibility.Collapsed});
   DockPanel.SetDock(powerSwitch,Dock.Right);
   caption=Label(head,"Быстрые настройки",17,true);
  });
  if(root==null)return;
  var host=card;
  var body=Child(root,new StackPanel());
  var page=Child(root,new StackPanel{Visibility=Visibility.Collapsed});
  var picker=new ConnectionPicker(this,host,page);
  SwitchTile selectedRadio=null;
  bool? shown=null;
  bool pending=false;
  Action refreshPower=()=>{};
  Action syncRadio=()=>{
   if(selectedRadio==null||host!=card)return;
   bool on=selectedRadio.state==true;
   bool known=selectedRadio.state.HasValue;
   track.Background=Paint(on?Accent:"#66697A");
   thumb.Background=Paint(on?"#181A24":"#FFFFFF");
   thumb.HorizontalAlignment=known?(on?HorizontalAlignment.Right:HorizontalAlignment.Left):HorizontalAlignment.Center;
   powerSwitch.IsEnabled=known&&!pending;
   powerSwitch.Opacity=powerSwitch.IsEnabled?1:.55;
   reload.IsEnabled=!pending&&selectedRadio.state!=false;
   string hint=(pending?"Обновление · ":!known?"Недоступно · ":on?"Выключить ":"Включить ")+selectedRadio.title;
   powerSwitch.ToolTip=hint;
   System.Windows.Automation.AutomationProperties.SetName(powerSwitch,hint);
   if((!pending||selectedRadio.state==false)&&shown!=selectedRadio.state){
    shown=selectedRadio.state;picker.Stop();picker.Refresh();
   }
  };
  powerSwitch.Click+=delegate{
   if(selectedRadio!=null&&!pending&&!picker.Busy&&selectedRadio.state.HasValue)
    selectedRadio.button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
  Action closeDisplay=null;
  Action disposePage=()=>{
   if(closeDisplay!=null){closeDisplay();closeDisplay=null;}
   picker.Stop();
  };
  Action<string> enter=title=>{
   body.Visibility=display.Visibility=edit.Visibility=Visibility.Collapsed;
   page.Visibility=back.Visibility=Visibility.Visible;caption.Text=title;back.Focus();
  };
  Action poll=null;bool polling=false;
  Action leave=()=>{
   selectedRadio=null;powerSwitch.Visibility=Visibility.Collapsed;
   disposePage();page.Visibility=back.Visibility=reload.Visibility=Visibility.Collapsed;
   display.Visibility=edit.Visibility=Visibility.Visible;refreshPower();
   caption.Text="Быстрые настройки";body.Visibility=Visibility.Visible;
   if(poll!=null&&!polling)Defer("Быстрые настройки",1,poll,true);
  };
  back.Click+=delegate{leave();};
  host.Closed+=delegate{disposePage();};
  host.PreviewKeyDown+=(s,e)=>{
   if(e.Key!=System.Windows.Input.Key.Escape)return;
   e.Handled=true;if(page.IsVisible)leave();else CloseCard();
  };
  reload.Click+=delegate{picker.Refresh();};
  var grid=Child(body,new Grid());
  grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
  var layoutTiles=new QuickLayout(Profile.Get(p.data,"quickTiles",QuickLayout.Default));
  var cells=new Grid[quickIds.Length];
  edit.Click+=delegate{
   enter("Плитки");
   EditQuickTiles(page,layoutTiles,updated=>{
    layoutTiles=updated;
    p.data["quickTiles"]=updated.Save();
    if(draft!=null)draft.data["quickTiles"]=updated.Save();
    Save();layoutTiles.Arrange(grid,cells);leave();
   });
  };
  var urls=new[]{"network-wifi","bluetooth","network-airplanemode","powersleep"};
  var tiles=new SwitchTile[4];
  Action bluetooth=null;
  Action<string> system=uri=>{if(!demo&&host==card){CloseCard();Open("ms-settings:"+uri);}};
  Action<bool> screenPage=rate=>{
   enter("Экран");
   closeDisplay=QuickDisplayPage(page,host,target,rate,system);
  };
  display.Click+=delegate{screenPage(false);};
  Action refresh=()=>{
   bool main=body.Visibility==Visibility.Visible;
   for(int i=0;i<2;i++){
    if(!pending&&selectedRadio!=tiles[i]&&(!main||!layoutTiles.order.Contains(i)))continue;
    var radio=tiles[i].radio;
    RadioState state=radio==null?RadioState.Unknown:radio.State;
    PaintSwitch(tiles[i],state==RadioState.On?true:state==RadioState.Off?false:(bool?)null);
   }
   syncRadio();
   if(pending||main&&layoutTiles.order.Contains(2))PaintSwitch(tiles[2],Airplane());
   if(pending||main&&layoutTiles.order.Contains(3))PaintSwitch(tiles[3],AuraSystemBattery.Saver());
  };
  for(int n=0;n<4;n++){
   int index=n;
   var tile=tiles[n]=new SwitchTile{title=quickNames[n],uri=urls[n]};
   var cell=cells[n]=new Grid();
   var b=tile.button=Child(cell,new Button{Height=78,Padding=new Thickness(12,9,n<2?49:12,9),HorizontalContentAlignment=HorizontalAlignment.Stretch});
   if(n<2){
    Action devicesPage=()=>{
     if(pending)return;
     enter(index==0?"Сети Wi-Fi":"Bluetooth");reload.Visibility=Visibility.Visible;
     selectedRadio=tile;shown=tile.state;powerSwitch.Visibility=Visibility.Visible;
     syncRadio();picker.Show(index,tile);
    };
    if(n==1)bluetooth=devicesPage;
    var arrow=Mini(cell,"\uE76C",n==0?"Сети Wi-Fi":"Устройства Bluetooth",devicesPage);
    arrow.Width=36;arrow.Height=66;arrow.HorizontalAlignment=HorizontalAlignment.Right;
    arrow.Margin=new Thickness(0,0,9,0);arrow.Background=Paint("#FFFFFF",.06);
   }
   var layout=new StackPanel();b.Content=layout;
   var top=Child(layout,new DockPanel());
   tile.dot=Child(top,new Border{CornerRadius=new CornerRadius(4),Width=7,Height=7,Margin=new Thickness(0,0,2,0)});
   DockPanel.SetDock(tile.dot,Dock.Right);
   var symbol=Child(top,new ContentControl{HorizontalAlignment=HorizontalAlignment.Left,Height=18,Width=19});
   tile.glyph=symbol;
   if(n<3)symbol.Content=Glyph(quickGlyphs[n],17);
   else{
    var leaf=new System.Windows.Shapes.Path{
     Data=Geometry.Parse("M 4,14 C -1,5 8,5 16,1 C 17,11 14,17 4,14 M 1,17 L 11,8"),
     StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,StrokeEndLineCap=PenLineCap.Round};
    leaf.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=symbol});
    symbol.Content=leaf;
   }
   Single(layout,quickNames[n],13,true).Margin=new Thickness(0,5,0,0);
   tile.status=Single(layout,"",11);tile.status.Opacity=.78;
   PaintSwitch(tile,demo?(bool?)(n<2):null,!demo);
   b.PreviewMouseRightButtonUp+=(s,e)=>{e.Handled=true;system(tile.uri);};
   b.Click+=async delegate{
    if(pending||card!=host)return;
    if(demo){PaintSwitch(tile,tile.state!=true);syncRadio();return;}
    if(tile.state==null){system(tile.uri);return;}
    bool next=!tile.state.Value;
    pending=true;page.IsEnabled=false;syncRadio();PaintSwitch(tile,tile.state,true);
    try{
     if(index<2){
      var access=await Await(Radio.RequestAccessAsync());
      if(host!=card)return;
      if(access!=RadioAccessStatus.Allowed||await Await(tile.radio.SetStateAsync(next?RadioState.On:RadioState.Off))!=RadioAccessStatus.Allowed){
       system(tile.uri);return;
      }
     }else if(index==2)Airplane(next);
     else RequestSaver(next);
     for(int i=0;i<6&&host==card;i++){
      await Task.Delay(180);if(card!=host)return;
      if(index<2&&i==2)await LoadRadios(host,tiles);
      if(host!=card)return;
      refresh();if(tile.state==next)return;
     }
     system(tile.uri);
    }catch(Exception ex){Log(ex);system(tile.uri);}
    finally{pending=false;page.IsEnabled=true;syncRadio();ReadNetwork();if(host==card&&index==3)refreshPower();}
   };
  }
  for(int n=4;n<cells.Length;n++){
   int index=n;
   var cell=cells[n]=new Grid();
   var button=ActionButton(cell,"",()=>{if(index==6)system("nightlight");else screenPage(index==5);});
   button.Height=78;button.Padding=new Thickness(12,9,12,9);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   var layout=new StackPanel();button.Content=layout;
   var top=Child(layout,new DockPanel());
   Child(top,Glyph(quickGlyphs[n],17)).Foreground=Paint(Accent);
   var arrow=Child(top,Glyph(n==6?"\uE8A7":"\uE76C",12));arrow.HorizontalAlignment=HorizontalAlignment.Right;
   Single(layout,quickNames[n],13,true).Margin=new Thickness(0,5,0,0);
   Single(layout,n==6?"Параметры Windows":"Этот монитор",11).Opacity=.78;
   HintButton(button,quickNames[n]);
  }
  layoutTiles.Arrange(grid,cells);
  var sound=Child(body,new DockPanel{Margin=new Thickness(4,11,5,10)});
  bool muted=false,sync=false;
  var speaker=Mini(sound,"\uE767","Выключить или включить звук",()=>{});speaker.Width=34;speaker.Height=32;
  var level=Single(sound,"—",13,true);level.Width=43;level.TextAlignment=TextAlignment.Right;DockPanel.SetDock(level,Dock.Right);
  var slider=MediaSlider(sound,host,"Общая громкость",100);
  slider.Margin=new Thickness(10,0,3,0);slider.TickFrequency=1;slider.IsSnapToTickEnabled=true;slider.VerticalAlignment=VerticalAlignment.Center;
  Action<bool> readSound=init=>{
   if(demo){level.Text=(int)slider.Value+"%";}
   else try{
    mixer=true;
    var row=init||AuraAudio.OutputChanged()?AuraAudio.OpenMaster().First():AuraAudio.ReadLevel("master");
    sync=true;slider.Value=row.Percent;muted=row.Muted;level.Text=row.Percent+"%";
    slider.IsEnabled=speaker.IsEnabled=true;
   }catch{slider.IsEnabled=speaker.IsEnabled=false;level.Text="—";return;}
   finally{sync=false;}
   speaker.Content=muted?"\uE74F":"\uE767";speaker.Foreground=muted?Paint("#FF9A9F"):Brushes.White;
  };
  if(demo)slider.Value=42;
  readSound(true);
  slider.ValueChanged+=delegate{
   if(sync||host!=card)return;
   level.Text=(int)slider.Value+"%";
   if(!demo)try{AuraAudio.SetLevel("master",(int)slider.Value);}catch{readSound(true);}
  };
  speaker.Click+=delegate{
   if(host!=card)return;
   try{if(!demo)AuraAudio.Mute("master",!muted);muted=!muted;}catch{}
   readSound(false);
  };
  if(devices.ContainsKey("computer")){
   var tint=((SolidColorBrush)Paint(Accent)).Color;
   var box=Child(body,new Border{Margin=new Thickness(3,0,3,8),Padding=new Thickness(8,10,8,8),CornerRadius=new CornerRadius(14),
    BorderBrush=Paint(Accent,.14),BorderThickness=new Thickness(1),
    Background=new LinearGradientBrush(Color.FromArgb(33,tint.R,tint.G,tint.B),Color.FromArgb(8,tint.R,tint.G,tint.B),28)});
   var power=new StackPanel();box.Child=power;
   var line=Child(power,new DockPanel{Margin=new Thickness(5,1,5,7)});
   var percent=Single(line,"",12,true);percent.Foreground=Paint(Accent);DockPanel.SetDock(percent,Dock.Right);
   Single(line,"Режим питания",13,true);
   var rail=Child(power,new Border{Height=4,Background=Paint("#FFFFFF",.1),CornerRadius=new CornerRadius(2),Margin=new Thickness(5,2,5,8)});
   var charge=new Border{Background=Paint(Accent),CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left};
   rail.Child=charge;
   int remaining=0;
   rail.SizeChanged+=delegate{charge.Width=rail.ActualWidth*remaining/100d;};
   var modes=Child(power,new UniformGrid{Columns=3});
   int selected=demo?1:-1,revision=0;
   bool sampling=false;
   string failure="";
   var hint=ActionButton(power,"",()=>system("powersleep"));
   hint.Margin=new Thickness(0,4,0,0);hint.Padding=new Thickness(3);
   hint.Background=Brushes.Transparent;hint.Foreground=Paint(Accent);hint.FontSize=12;
   hint.Visibility=Visibility.Collapsed;
   HintButton(hint,"Открыть параметры питания Windows");
   refreshPower=async ()=>{
    if(host!=card)return;
    modes.IsEnabled=!laptopModes.Busy;
    if(!modes.IsEnabled){percent.Text="Применение…";return;}
    if(sampling)return;
    Device current;
    devices.TryGetValue("computer",out current);
    bool? ac;int? levelNow;string note="";
    if(demo){
     ac=current==null?(bool?)null:current.Charging;
     levelNow=current==null?(int?)null:current.Value;
    }else ac=AuraSystemBattery.Supply(out levelNow);
    percent.Text=(levelNow.HasValue?levelNow+"%  ·  ":"")+(ac==true?"От сети":ac==false?"От батареи":"Питание неизвестно");
    remaining=levelNow??0;
    charge.Width=rail.ActualWidth*remaining/100d;
    if(!demo){
     int stamp=revision;
     sampling=true;
     var state=await LaptopPower.Query(ac);
     sampling=false;
     if(host!=card)return;
     // A click or a cable change can invalidate a pending background read.
     if(stamp!=revision||ac!=AuraSystemBattery.Plugged()){refreshPower();return;}
     selected=state.Selected;note=state.Hint;
    }
    if(failure!="")note=failure;
    hint.Content=note+"  ›";
    hint.Visibility=V(note!="");
    for(int i=0;i<3;i++){
     var chip=(Button)modes.Children[i];
     chip.Background=i==selected?Paint(Accent):Paint("#FFFFFF",.055);
     chip.Foreground=i==selected?Brushes.Black:Paint("#E7E8F4");
     chip.FontWeight=i==selected?FontWeights.SemiBold:FontWeights.Normal;
    }
   };
   foreach(var title in LaptopPower.Names){
    int i=modes.Children.Count;
    var button=ActionButton(modes,title,async ()=>{
     if(host!=card||laptopModes.Busy)return;
     failure="";
     if(demo){selected=i;refreshPower();return;}
     revision++;
     var change=laptopModes.Select(i);
     refreshPower();
     failure=await change;
     if(host!=card)return;
     refreshPower();
     if(failure!="")Defer("Ответ режима питания",5000,()=>{failure="";refreshPower();},true);
    });
    var face=new StackPanel();
    button.Content=face;button.Tag=title;
    string[] paths={"M 4,14 C -1,5 8,5 16,1 C 17,11 14,17 4,14 M 1,17 L 11,8","M 1,6 H 17 M 1,13 H 17 M 6,3 V 9 M 12,10 V 16","M 11,1 L 3,10 H 9 L 7,17 L 16,7 H 10 Z"};
    var icon=Child(face,new System.Windows.Shapes.Path{Data=Geometry.Parse(paths[i]),Width=18,Height=18,StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
    icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=button});
    Child(face,new TextBlock{Text=title,FontSize=12,Margin=new Thickness(0,4,0,0),TextAlignment=TextAlignment.Center});
    button.Padding=new Thickness(2,7,2,7);button.HorizontalContentAlignment=HorizontalAlignment.Center;
    HintButton(button,new[]{"Экономия энергии","Сбалансированная работа","Максимальная производительность"}[i]);
   }
   refreshPower();
   if(!demo){
    // Radio enumeration can take several seconds. Keep power feedback independent.
    var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};
    timer.Tick+=delegate{if(body.IsVisible)refreshPower();};
    host.Closed+=delegate{timer.Stop();};timer.Start();
   }
  }
  var links=Child(body,new UniformGrid{Columns=3});
  Action<string,string,Action> link=(icon,title,open)=>{
   var b=ActionButton(links,"",()=>{
    if(host!=card)return;
    CloseCard();Post(()=>{if(!ending&&card==null&&target.IsLoaded)open();});
   });
   b.Padding=new Thickness(3,9,3,9);HintButton(b,title);
   var line=new StackPanel{Orientation=Orientation.Horizontal};b.Content=line;
   Child(line,Glyph(icon,14)).Margin=new Thickness(0,0,7,0);Single(line,title,12,true);
  };
  link("\uE701","Сеть",()=>Network(target));
  link("\uE9D9","Микшер",()=>Sound(target));
  link("\uE83F","Заряд",()=>BatteryCard(target));
  if(firstPage==QuickPage.Display)screenPage(false);
  if(firstPage==QuickPage.Bluetooth)bluetooth();
  if(demo)return;
  Windows.Networking.Connectivity.NetworkStatusChangedEventHandler changed=sender=>Post(()=>{
   if(host==card&&selectedRadio==tiles[0])picker.NetworkChanged();
  });
  try{
   Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged+=changed;
   host.Closed+=delegate{try{Windows.Networking.Connectivity.NetworkInformation.NetworkStatusChanged-=changed;}catch(Exception ex){Log(ex);}};
  }catch(Exception ex){Log(ex);}
  int pass=0;
  // The tile editor and display page use none of the live control data.
  Func<bool> needsPoll=()=>host==card&&(selectedRadio!=null||body.Visibility==Visibility.Visible);
  poll=async ()=>{
   if(polling||!needsPoll())return;
   polling=true;
   try{
    bool radios=selectedRadio!=null||layoutTiles.order.Contains(0)||layoutTiles.order.Contains(1);
    if(!pending&&radios&&pass++%3==0)await LoadRadios(host,tiles);
    if(!needsPoll())return;
    if(!pending)try{refresh();}catch(Exception ex){Log(ex);}
    if(body.Visibility==Visibility.Visible&&!slider.IsMouseCaptureWithin)readSound(false);
   }finally{
    polling=false;
    if(needsPoll())Defer("Быстрые настройки",1800,poll,true);
   }
  };
  poll();

 }
 async Task LoadRadios(Window host,SwitchTile[] tiles){
  try{
   var radios=await Await(Radio.GetRadiosAsync());
   if(host!=card)return;
   tiles[0].radio=radios.FirstOrDefault(r=>r.Kind==RadioKind.WiFi);
   tiles[1].radio=radios.FirstOrDefault(r=>r.Kind==RadioKind.Bluetooth);
  }catch(Exception ex){Log(ex);}

 }
}
