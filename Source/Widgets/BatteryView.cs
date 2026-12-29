using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

internal sealed partial class Aura {
 internal static string BatteryKind(string kind,string name){
  if(!String.IsNullOrEmpty(kind)&&kind!="unknown")return kind;
  string text=(name??"").ToLowerInvariant();
  if(new[]{"мыш","mouse","vxe","deathadder","superlight"}.Any(text.Contains))return "mouse";
  if(new[]{"клавиат","keyboard","keychron"}.Any(text.Contains))return "keyboard";
  if(new[]{"геймпад","игровой контроллер","gamepad","gamesir","xbox","dualsense"}.Any(text.Contains))return "pad";
  if(new[]{"науш","гарнит","headphone","headset","buds","airpods","wh-","audio"}.Any(text.Contains))return "audio";
  return "battery";
 }
 static string BatteryShape(string kind){
  switch(kind){
   case "computer":return "M 3,16 V 5 Q 3,4 4,4 H 20 Q 21,4 21,5 V 16 Z M 1,19 H 23";
   case "mouse":return "M 5,10 A 7,7 0 0 1 19,10 V 14 A 7,7 0 0 1 5,14 Z M 12,7 V 10";
   case "keyboard":return "M 2,6 H 22 V 19 H 2 Z M 6,10 h .3 M 10,10 h .3 M 14,10 h .3 M 18,10 h .3 M 8,15 H 16";
   case "audio":return "M 3,16 V 12 A 9,9 0 0 1 21,12 V 16 M 3,13 H 7 V 20 H 5 Q 3,20 3,18 Z M 21,13 H 17 V 20 H 19 Q 21,20 21,18 Z";
   case "pad":return "M 6,6 Q 4,6 3,10 L 1.5,17 Q 1,22 5,19 L 9,15 H 15 L 19,19 Q 23,22 22.5,17 L 21,10 Q 20,6 18,6 Z M 6,11 H 10 M 8,9 V 13 M 15,12 h .3 M 18,10 h .3";
   default:return "M 2,7 H 20 V 17 H 2 Z M 23,10 V 14 M 6,10 V 14 M 10,10 V 14";
  }
 }
 static readonly string[] batteryIcons={"","mouse","keyboard","audio","pad","computer","battery"};
 Action batteryPage;
 Button hiddenDevices;
 ScrollViewer deviceScroll;
 void BatteryCard(FrameworkElement target){
  var origin=bars.FirstOrDefault(b=>!b.closed&&b.w==Window.GetWindow(target));
  var box=Card(target,"Заряд устройств",384,null,head=>{
   var close=Mini(head,"\uE8BB","Закрыть",CloseCard);close.Width=28;DockPanel.SetDock(close,Dock.Right);
   var settingsButton=Mini(head,"\uE713","Пороги уведомлений",()=>{CloseCard();Settings(5);});
   settingsButton.Width=28;DockPanel.SetDock(settingsButton,Dock.Right);
   hiddenDevices=Mini(head,"\uE7B3","Скрытые устройства",HiddenDevices);
   hiddenDevices.Width=28;DockPanel.SetDock(hiddenDevices,Dock.Right);
   if(origin!=null&&!C.Widget(origin.primary,"Devices")){
    var pin=Mini(head,"\uE718","Показывать заряд на панели",()=>{
     C.options[Profile.WidgetKey(origin.primary,"Devices")]=true;
     CloseCard();
     if(draft!=null){Changed();RefreshPage();}else Save();
     foreach(var bar in bars.Where(x=>!x.closed))bar.Style();
     SetBadges();ScanDevices();
    });
    pin.Width=28;DockPanel.SetDock(pin,Dock.Right);
   }
   Label(head,"Заряд устройств",17,true);
  });
  if(box==null)return;
  var host=card;
  deviceList=new StackPanel();
  deviceScroll=Child(box,new ScrollViewer{Content=deviceList,MaxHeight=344,Template=(ControlTemplate)host.FindResource("SettingsScroll"),
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var actions=Child(box,new DockPanel{Margin=new Thickness(2,8,2,0)});
  var bluetooth=ActionButton(actions,"Bluetooth",()=>{
   CloseCard();if(!demo)Open("ms-settings:bluetooth");
  });
  bluetooth.FontSize=12;bluetooth.Padding=new Thickness(11,5,11,5);DockPanel.SetDock(bluetooth,Dock.Right);
  scanButton=Mini(actions,"\uE72C","Найти устройства",()=>{
   if(checking)return;
   foreach(var bt in accessories.Values)bt.ReadAfter=DateTime.MinValue;
   ScanDevices();
  });
  scanButton.Width=34;scanButton.Height=33;scanButton.Background=Paint(Accent,.18);scanButton.Foreground=Paint(Accent);
  scanStatus=Single(actions,"",12);scanStatus.Opacity=.76;scanStatus.Margin=new Thickness(9,0,2,0);
  host.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&batteryPage!=null){e.Handled=true;BatteryBack();}};
  host.Closed+=delegate{deviceList=null;scanButton=null;scanStatus=null;batteryPage=null;hiddenDevices=null;deviceScroll=null;};
  ScanStatus();DrawDevices();
  if(!checking)ScanDevices();
 }
 void DeviceRow(BatteryRecord record,string original,string kind,string detail,string label,string color,int? percent){
  if(record.Hidden)return;
  string name=record.Title(original);
  kind=record.Shape(kind);
  var tile=Child(deviceList,new Border{CornerRadius=new CornerRadius(14),Background=Paint(color,.075),Margin=new Thickness(2,3,2,3)});
  var edit=ActionButton(null,"",()=>BatteryDetails(record,original));
  HintButton(edit,name+" · История и настройки");
  edit.Background=Brushes.Transparent;edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  edit.Padding=new Thickness(13,11,13,11);edit.Margin=new Thickness(0);
  var line=new DockPanel();tile.Child=edit;edit.Content=line;
  var icon=new System.Windows.Shapes.Path{Width=24,Height=24,Data=Geometry.Parse(BatteryShape(kind)),
    Stroke=Paint(color),StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  Child(line,new Border{Width=40,Height=40,Child=icon,CornerRadius=new CornerRadius(12),Background=Paint(color,.14),Margin=new Thickness(0,0,12,0)});
  var info=Child(line,new StackPanel{VerticalAlignment=VerticalAlignment.Center});
  var top=Child(info,new DockPanel());
  var number=Single(top,label,percent.HasValue?17:12,true);DockPanel.SetDock(number,Dock.Right);
  number.Foreground=Paint(color);number.Margin=new Thickness(6,0,0,0);
  var title=Single(top,name,14,true);title.ToolTip=name;
  if(percent.HasValue){
   var track=Child(info,new Border{Height=5,Background=Paint("#FFFFFF",.105),CornerRadius=new CornerRadius(3),Margin=new Thickness(0,5,0,5)});
   var fill=new Border{Background=Paint(color),CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left};
   track.Child=fill;track.SizeChanged+=delegate{fill.Width=track.ActualWidth*percent.Value/100d;};
  }
  var sub=Single(info,detail,11.5);sub.Opacity=.78;sub.ToolTip=detail;
 }
 static string LastMeasurement(BatteryRecord record,string fallback){
  var last=record.Points.LastOrDefault();
  int now=BatteryRecord.Minute(DateTime.UtcNow);
  if(last==null||last.Minute>now||now-last.Minute>BatteryRecord.Day)return fallback;
  var time=new DateTime((long)last.Minute*TimeSpan.TicksPerMinute,DateTimeKind.Utc).ToLocalTime();
  return "Последний замер · "+last.Level+"% в "+time.ToString("HH:mm");
 }
 void DrawDevices(){
  if(deviceList==null)return;
  if(hiddenDevices!=null)hiddenDevices.Visibility=V(BatteryRecords.Values.Any(x=>x.Hidden));
  if(batteryPage!=null){batteryPage();return;}
  deviceList.Children.Clear();
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var device in devices.Values.OrderBy(x=>x.Key!="computer").ThenBy(x=>x.Value).ThenBy(x=>x.Name)){
   bool computer=device.Key=="computer";
   string kind=computer?"computer":BatteryKind(device.Kind,device.Name);
   bool charging=IsCharging(device);
   bool low=AuraSystemBattery.Low(device.Value,Profile.Threshold(C.studio,device.Key),charging);
   bool stale=(DateTime.UtcNow-device.Updated).TotalMinutes>2.5;
   string detail=computer?(device.Charging?"От сети":"От батареи"):device.Source??"Устройство";
   if(low)detail+="  ·  Низкий заряд";
   if(device.UsbPower&&device.Value==100)detail+="  ·  Полный заряд";
   else if(device.ChargingNow||(!computer&&!device.UsbPower&&charging))detail+="  ·  Заряжается";
   else if(device.UsbPower)detail+="  ·  Питание подключено";
   if(stale)detail+="  ·  Данные на "+device.Updated.ToLocalTime().ToShortTimeString();
   var record=BatteryInfo(device);
   string estimate=record.Estimate(BatteryRecord.Minute(DateTime.UtcNow));
   if(!stale&&!charging&&estimate!="")detail=estimate+"  ·  "+detail;
   if(device.Approximate)detail="От мыши "+device.Value+"%  ·  "+(charging?"Заряжается":low?"Низкий заряд":device.Millivolts+" мВ");
   DeviceRow(record,device.Name,kind,detail,device.LevelText,stale?"#BDC1D4":low?"#FF929D":charging?"#70DFBC":Accent,
    device.Approximate?device.Estimated.Value:device.Value);
   names.Add(device.Name);
  }
  foreach(var device in ChargingWithoutLevel()){
   var record=BatteryInfo(device);
   names.Add(device.Name);
   DeviceRow(record,device.Name,BatteryKind(device.Kind,device.Name),LastMeasurement(record,"Устройство не передаёт процент"),
    "Заряжается","#70DFBC",null);
  }
  foreach(var receiver in hidPads.Where(x=>x.Source=="GameSir"&&!x.Percent.HasValue&&!x.Charging)){
   if(!AuraBatteryHid.NovaCable(receiver.Id))continue;
   if(!names.Add(receiver.Name))continue;
   var record=BatteryInfo(PadKey(receiver));
   DeviceRow(record,receiver.Name,"pad",LastMeasurement(record,receiver.Status),"Нет данных",Accent,null);
  }
  foreach(var pad in controllers){
   if(pad.Percent.HasValue||HasHidReading(pad)||UsbPadStatus(pad)!=null||(!AuraBatteryHid.NovaCable(pad.Hardware)&&!pad.Charging&&String.IsNullOrWhiteSpace(pad.Level)))continue;
   if(!names.Add(pad.Name))continue;
   var record=BatteryInfo(pad.Key);
   DeviceRow(record,pad.Name,"pad",LastMeasurement(record,pad.Wired?"USB · Уровень не передаётся":"Геймпад"),
    pad.Charging?"Заряжается":pad.Level??"Нет данных",pad.Charging?"#70DFBC":Accent,null);
  }
  foreach(var bt in accessories.Values.Where(x=>!String.IsNullOrWhiteSpace(x.Name))
   .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderByDescending(x=>x.Ble).First()).OrderBy(x=>x.Name)){
   if(devices.Values.Any(x=>x.Endpoint==bt.Key)||chargingOnly.Values.Any(x=>x.Endpoint==bt.Key)||bt.Address==null&&!names.Add(bt.Name))continue;
   DeviceRow(BatteryInfo(bt.Key),bt.Name,BatteryKind(null,bt.Name),"Bluetooth · Подключено",workers.Contains(bt.Key)?"Проверяю…":"Нет данных","#B3BACE",null);
  }
  if(deviceList.Children.Count==0){
   var empty=Child(deviceList,new StackPanel{Margin=new Thickness(12,21,12,21)});
   Child(empty,Glyph("\uE83F",28)).Foreground=Paint(Accent);
   Label(empty,scanning?"Ищу устройства…":"Пока нет данных о заряде",15,true).TextAlignment=TextAlignment.Center;
   if(BatteryRecords.Values.Any(x=>x.Hidden))ActionButton(empty,"Скрытые устройства",HiddenDevices);
   else Label(empty,"Подключи устройство или выведи его из спящего режима. Список обновится автоматически.",12).TextAlignment=TextAlignment.Center;
  }
 }

 void BatteryBack(){
  batteryPage=null;
  if(deviceScroll!=null)deviceScroll.ScrollToTop();
  DrawDevices();
 }
 void DevicePageTitle(string name){
  deviceList.Children.Clear();
  if(deviceScroll!=null)deviceScroll.ScrollToTop();
  var head=Child(deviceList,new DockPanel{Margin=new Thickness(2,0,2,5)});
  Mini(head,"\uE72B","Назад",BatteryBack).Width=28;
  var title=Single(head,name,14,true);
  title.ToolTip=name;title.Margin=new Thickness(8,0,0,0);
 }
 void RestoreDevices(Panel parent,bool preferences){
  foreach(var record in BatteryRecords.Values.Where(x=>x.Hidden).OrderBy(x=>x.Title(x.HiddenName))){
   var button=ActionButton(parent,"",()=>{
    if(!preferences)batteryPage=null;
    SetBatteryHidden(record,null,false);
    if(preferences)RefreshPage();
   });
   string name=record.Title(String.IsNullOrEmpty(record.HiddenName)?"Устройство":record.HiddenName);
   HintButton(button,"Показать · "+name);
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   var line=new DockPanel();button.Content=line;
   var show=Single(line,"Показать",12,true);show.Margin=new Thickness(8,0,0,0);
   show.Foreground=Paint(Accent);DockPanel.SetDock(show,Dock.Right);
   Single(line,name,13);
  }
 }
 void HiddenDevices(){
  DevicePageTitle("Скрытые устройства");
  batteryPage=delegate{};
  RestoreDevices(deviceList,false);
 }
 void BatteryThresholds(){
  var visible=devices.Values.Where(x=>!BatteryInfo(x).Hidden).ToList();
  foreach(var device in visible)SliderRow(DeviceName(device),C.studio,"alert:"+device.Key,5,50,15,"%");
  if(visible.Count==0)Hint("Пока нет данных о заряде. Подключи устройство и открой раздел ещё раз.");
  Hint("Нажми на устройство в окне заряда, чтобы посмотреть график за сутки, изменить имя или значок.");
  if(controllers.Any(x=>!String.IsNullOrEmpty(x.Hardware))||hidPads.Any(x=>x.Source=="GameSir")){
   Heading("Подключённые геймпады");
   foreach(var gamepad in hidPads.Where(x=>x.Source=="GameSir"))
    Hint(gamepad.Name+" · "+(AuraBatteryHid.NovaCable(gamepad.Id)?"3537:100F":"3537:1098")+" · "+
     (gamepad.Percent.HasValue?gamepad.Percent+"%":gamepad.Status));
   foreach(var pad in controllers.Where(x=>!String.IsNullOrEmpty(x.Hardware)&&!hidPads.Any(h=>h.Source=="GameSir"&&x.Matches(h.Id))))
    Hint(pad.Name+" · "+pad.Details);
  }
  if(BatteryRecords.Values.Any(x=>x.Hidden)){
   Label(content,"Скрытые устройства",15,true);
   RestoreDevices(content,true);
  }
 }
 void BatteryDetails(BatteryRecord record,string original){
  DevicePageTitle(original);
  var status=Single(deviceList,"",12,true);
  status.Foreground=Paint(Accent);status.Margin=new Thickness(6,0,6,6);
  var report=Single(deviceList,"",12);
  report.Opacity=.8;report.Margin=new Thickness(6,0,6,6);
  var chart=Child(deviceList,new StackPanel());
  batteryPage=delegate{
   var current=devices.Values.FirstOrDefault(x=>BatteryInfo(x)==record);
   int now=BatteryRecord.Minute(DateTime.UtcNow);
   string estimate=record.Estimate(now);
   bool charging=ChargingWithoutLevel().Any(x=>BatteryInfo(x)==record);
   report.Visibility=V(current!=null&&current.Millivolts>0);
   report.Text=current!=null&&current.Millivolts>0?current.MouseReport:"";
   status.Text=current==null?(charging?"Заряжается  ·  "+LastMeasurement(record,"Уровень не передаётся"):LastMeasurement(record,"Нет текущего показания")):
    current.LevelText+"  ·  "+(current.ChargingNow||current.Endpoint!=null&&IsCharging(current)?"Заряжается":current.Charging?"Питание подключено":
    (DateTime.UtcNow-current.Updated).TotalMinutes>3?"Показание устарело":estimate!=""?"Осталось "+estimate:"Оценка появится по мере разряда");
   DrawBatteryChart(chart,record,now);
  };
  batteryPage();
  if(record.Gauge!=null){
   var estimateSwitch=Child(deviceList,new CheckBox{Content="Оценка заряда с шагом 1%",IsChecked=!record.ExactOnly,
    Margin=new Thickness(5,6,5,0),Style=(Style)card.FindResource("SettingsSwitch"),
    ToolTip="≈ означает оценку по напряжению. График и уведомления используют процент от мыши."});
   estimateSwitch.Click+=delegate{
    record.ExactOnly=estimateSwitch.IsChecked!=true;
    WriteBatteryRecords();SetBadges();DrawDevices();
   };
  }
  Label(deviceList,"Название и значок",12,true).Margin=new Thickness(5,5,5,1);
  var input=Child(deviceList,new TextBox{MaxLength=40,Text=record.Title(original),Padding=new Thickness(8,5,8,5),
   ToolTip="Очисти поле, чтобы вернуть исходное название"});
  System.Windows.Automation.AutomationProperties.SetName(input,"Название устройства");
  var choices=Child(deviceList,new UniformGrid{Rows=1});
  string selected=record.Icon;
  string[] names={"Автоматически","Мышь","Клавиатура","Наушники","Геймпад","Ноутбук","Батарея"};
  for(int i=0;i<batteryIcons.Length;i++){
   string kind=batteryIcons[i];
   var pick=ActionButton(choices,"Авто",()=>{
    selected=kind;
    foreach(Button b in choices.Children)MarkChoice(b,Equals(b.Tag,selected));
   });
   pick.FontSize=11;pick.Margin=new Thickness(2);pick.Padding=new Thickness(0);
   pick.Tag=kind;HintButton(pick,names[i]);MarkChoice(pick,kind==selected);
   if(kind!="")pick.Content=new System.Windows.Shapes.Path{Width=24,Height=24,Data=Geometry.Parse(BatteryShape(kind)),
    Stroke=Brushes.White,StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  }
  var row=Child(deviceList,new UniformGrid{Rows=1,Margin=new Thickness(0,6,0,0)});
  var hide=ActionButton(row,"Скрыть",()=>{batteryPage=null;SetBatteryHidden(record,original,true);});
  hide.ToolTip="Скрыть в списке и на значке устройств, отключить предупреждения";
  var save=ActionButton(row,"Сохранить",()=>{
   string value=input.Text.Trim();
   record.Alias=value==original?"":value;record.Icon=selected;
   WriteBatteryRecords();BatteryBack();SetBadges();
  });
  save.Background=Paint(Accent,.24);
  input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
 }
 void DrawBatteryChart(StackPanel parent,BatteryRecord record,int now){
  parent.Children.Clear();
  var samples=record.Points.Where(x=>x.Minute>=now-BatteryRecord.Day&&x.Minute<=now).ToArray();
  var graph=Child(parent,new Border{CornerRadius=new CornerRadius(10),Margin=new Thickness(3,0,3,0),
   Background=Paint(Accent,.07),Padding=new Thickness(10,8,10,8),Height=96});
  if(samples.Length<2){
   graph.Child=Label(null,"График за последние сутки появится после нескольких измерений.",12);
   return;
  }
  var stack=new StackPanel();graph.Child=stack;
  var plot=Child(stack,new Canvas{Height=56,Margin=new Thickness(1,2,1,1)});
  int from=samples[0].Minute,to=samples[samples.Length-1].Minute;
  var dates=Child(stack,new DockPanel());
  Func<int,string> local=min=>new DateTime(min*TimeSpan.TicksPerMinute,DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");
  var end=Single(dates,local(to),11);DockPanel.SetDock(end,Dock.Right);
  Single(dates,local(from),11);Single(dates,"Заряд за сутки",11).TextAlignment=TextAlignment.Center;
  plot.SizeChanged+=delegate{
   plot.Children.Clear();
   for(int i=0;i<=2;i++)Child(plot,new System.Windows.Shapes.Line{X2=plot.ActualWidth,Y1=i*28,Y2=i*28,Stroke=Paint("#FFFFFF",.09)});
   var line=new StreamGeometry();var dots=new GeometryGroup();
   using(var context=line.Open()){
    foreach(var point in samples){
     var pos=new Point((point.Minute-from)*plot.ActualWidth/Math.Max(1,to-from),56*(1-point.Level/100d));
     if(point.Break||point==samples[0])context.BeginFigure(pos,false,false);else context.LineTo(pos,true,false);
     if(point.Break||point==samples[0]||point==samples[samples.Length-1])dots.Children.Add(new EllipseGeometry(pos,2.4,2.4));
    }
   }
   line.Freeze();dots.Freeze();
   Child(plot,new System.Windows.Shapes.Path{Data=line,Stroke=Paint(Accent),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round});
   Child(plot,new System.Windows.Shapes.Path{Data=dots,Fill=Paint(Accent)});
  };
 }
}
