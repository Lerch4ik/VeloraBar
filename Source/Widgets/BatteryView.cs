using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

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
 void BatteryCard(FrameworkElement target){
  var origin=bars.FirstOrDefault(b=>!b.closed&&b.w==Window.GetWindow(target));
  var box=Card(target,"Заряд устройств",384,null,head=>{
   var close=Mini(head,"\uE8BB","Закрыть",CloseCard);close.Width=28;DockPanel.SetDock(close,Dock.Right);
   var settingsButton=Mini(head,"\uE713","Пороги уведомлений",()=>{CloseCard();Settings(5);});
   settingsButton.Width=28;DockPanel.SetDock(settingsButton,Dock.Right);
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
  Child(box,new ScrollViewer{Content=deviceList,MaxHeight=344,Template=(ControlTemplate)host.FindResource("SettingsScroll"),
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
  host.Closed+=delegate{deviceList=null;scanButton=null;scanStatus=null;};
  ScanStatus();DrawDevices();
  if(!checking)ScanDevices();
 }
 void DeviceRow(string name,string kind,string detail,string label,string color,int? percent){
  var tile=Child(deviceList,new Border{CornerRadius=new CornerRadius(14),Background=Paint(color,.075),
   Margin=new Thickness(2,3,2,3),Padding=new Thickness(13,11,13,11)});
  var line=new DockPanel();tile.Child=line;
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
 void DrawDevices(){
  if(deviceList==null)return;
  deviceList.Children.Clear();
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var device in devices.Values.OrderBy(x=>x.Key!="computer").ThenBy(x=>x.Value).ThenBy(x=>x.Name)){
   bool computer=device.Key=="computer";
   string kind=computer?"computer":BatteryKind(device.Kind,device.Name);
   bool low=AuraSystemBattery.Low(device.Value,Profile.Threshold(C.studio,device.Key),device.Charging);
   bool stale=(DateTime.UtcNow-device.Updated).TotalMinutes>2.5;
   string detail=computer?(device.Charging?"От сети":"От батареи"):device.Source??"Устройство";
   if(low)detail+="  ·  Низкий заряд";
   if(device.ChargingNow||(!computer&&device.Charging))detail+="  ·  Заряжается";
   if(stale)detail+="  ·  Данные на "+device.Updated.ToLocalTime().ToShortTimeString();
   DeviceRow(device.Name,kind,detail,device.Value+"%",stale?"#BDC1D4":low?"#FF929D":device.Charging?"#70DFBC":Accent,device.Value);
   names.Add(device.Name);
  }
  foreach(var receiver in hidPads.Where(x=>x.Source=="GameSir"&&!x.Percent.HasValue))
   if(names.Add(receiver.Name))DeviceRow(receiver.Name,"pad",receiver.Charging?"Питание подключено":"Разбуди геймпад и обнови список",receiver.Charging?"Заряжается":"Нет ответа",Accent,null);
  foreach(var pad in controllers){
   if(pad.Percent.HasValue||HasHidReading(pad)||(!pad.Charging&&String.IsNullOrWhiteSpace(pad.Level)))continue;
   if(names.Add(pad.Name))DeviceRow(pad.Name,"pad","Геймпад",pad.Charging?"Заряжается":pad.Level,Accent,null);
  }
  foreach(var bt in accessories.Values.Where(x=>!String.IsNullOrWhiteSpace(x.Name))
   .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderByDescending(x=>x.Ble).First()).OrderBy(x=>x.Name)){
   if(devices.Keys.Any(k=>WirelessKey(k,bt))||bt.Address==null&&!names.Add(bt.Name))continue;
   DeviceRow(bt.Name,BatteryKind(null,bt.Name),"Bluetooth · Подключено",workers.Contains(bt.Key)?"Проверяю…":"Нет данных","#B3BACE",null);
  }
  if(deviceList.Children.Count==0){
   var empty=Child(deviceList,new StackPanel{Margin=new Thickness(12,21,12,21)});
   Child(empty,Glyph("\uE83F",28)).Foreground=Paint(Accent);
   Label(empty,scanning?"Ищу устройства…":"Пока нет данных о заряде",15,true).TextAlignment=TextAlignment.Center;
   Label(empty,"Подключи устройство или выведи его из спящего режима. Список обновится автоматически.",12).TextAlignment=TextAlignment.Center;
  }
 }
}
