using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class Aura {
 void CheckBatteryConnections(Bar panel){
  var model=new Aura{demo=true,checking=true,p=new Profile("{}"),deviceList=new StackPanel()};
  model.bars.Add(panel);
  Action<bool,string> check=(ok,message)=>{if(!ok)throw new InvalidDataException("Заряд · "+message);};
  Func<int> rows=()=>model.deviceList.Children.OfType<Border>().Count();
  const string mac="aabbccddee01";
  var classic=new Accessory{Id="classic",Address=mac,Name="Headset",Container=Guid.NewGuid()};
  var le=new Accessory{Id="ble",Address=mac,Name="Headset",Ble=true};
  var audio=new AuraSystemBattery.Reading{Id=@"BTHENUM\DEV_AABBCCDDEE01\7&123",Name="Headset",Percent=7};
  var stored=new[]{audio};
  check(RemoteAddress(null,"BluetoothLE#BluetoothLE01:23:45:67:89:00-aa:bb:cc:dd:ee:01")==mac,"адрес наушников");
  model.ApplyWindowsReadings(stored);
  check(model.devices.Count==0,"запомненное сопряжение до подключения");
  int initial=model.batteryRevision;
  model.EndpointChanged(classic.Id,null);
  check(!model.ApplyConnections(initial,false,new List<Accessory>{classic})&&model.accessories.Count==0,
   "отключение раньше первого результата сканирования");
  model.EndpointChanged(classic.Id,classic);model.EndpointChanged(le.Id,le);
  model.ApplyWindowsReadings(stored);model.DrawDevices();model.SetBadges();
  check(rows()==1&&panel.Txt("DeviceChargeText").Text=="7%","заряд подключённой гарнитуры");
  model.AcknowledgeBattery(model.devices[audio.Id]);
  model.EndpointChanged(le.Id,null);
  check(rows()==1&&model.devices.ContainsKey(audio.Id),"второй интерфейс ещё подключён");
  int revision=model.batteryRevision;
  model.EndpointChanged(classic.Id,null);
  check(rows()==0&&model.PendingBatteryNotices(DateTime.UtcNow).Length==0&&panel.Txt("DeviceChargeText").Visibility==Visibility.Collapsed,"удаление из списка, с панели и из предупреждений");
  model.ApplyWindowsReadings(stored);model.Reading(le.Key,le.Name,7,false);
  check(!model.ApplyConnections(revision,false,new List<Accessory>{classic})&&model.devices.Count==0&&model.accessories.Count==0,
   "ответы PnP, BLE и поиска после отключения");
  model.EndpointChanged(classic.Id,classic);
  model.Reading(classic.Key,classic.Name,7,false);
  check(model.PendingBatteryNotices(DateTime.UtcNow).Length==0,"смена интерфейса после переподключения");
  audio.Percent=81;model.ApplyWindowsReadings(stored);
  check(model.devices.Values.Single().Value==81,"повторное подключение");
  var child=new AuraSystemBattery.Reading{Id=@"HID\VID_0001&PID_1234\1",Percent=73,
   Link=new AuraSystemBattery.BluetoothLink{Path=@"BTHLEDEVICE\service",Container=classic.Container}};
  model.ApplyWindowsReadings(new[]{child});
  check(model.devices.Values.Single().Value==73,"дочернее HID-устройство по контейнеру");
  check(model.ApplyConnections(model.batteryRevision,false,new List<Accessory>()),"пропущенное отключение");
  model.ApplyWindowsReadings(new[]{child});
  check(model.devices.Count==0,"дочернее устройство после отключения");
  var usb=new AuraSystemBattery.Reading{Id=@"USB\VID_1000\AABBCCDDEE01",Name="USB",Percent=56};
  model.EndpointChanged(classic.Id,classic);model.ApplyWindowsReadings(new[]{usb,audio});
  model.EndpointChanged(classic.Id,null);
  check(model.devices.Count==1&&model.devices.ContainsKey(usb.Id),"серийный номер USB совпадает с адресом Bluetooth");
  var mouse=new AuraBatteryHid.Reading{Id=@"hid\vid_3554&pid_f58a\1",Name="VXE",Percent=0};
  model.ApplyHidReadings(true,new[]{mouse});
  check(model.devices[mouse.Id].Value==0,"нулевой заряд");
  mouse.Percent=null;model.ApplyHidReadings(true,new[]{mouse});
  check(!model.devices.ContainsKey(mouse.Id)&&model.devices.ContainsKey(usb.Id),"приёмник без ответа");
  model.ApplyWindowsReadings(new AuraSystemBattery.Reading[0]);
  model.SetBadges();
  var picture=panel.Find<Viewbox>("DevicePictureHost");
  check(Equals(picture.Tag,"mouse")&&panel.Txt("DeviceChargeText").Visibility==Visibility.Collapsed,
   "мышь спит, процент не подставляется");
  Action<int?,bool> sample=(level,charging)=>{
   mouse.Percent=level;mouse.Charging=charging;
   model.ApplyHidReadings(true,new[]{mouse});model.SetBadges();
   check(Equals(picture.Tag,"mouse"),"значок при опросе приёмника");
  };
  sample(15,false);
  var pending=model.PendingBatteryNotices(DateTime.UtcNow);
  check(pending.Length==1&&pending[0].Key==mouse.Id,"первое предупреждение о 15%");
  model.RememberNotices(pending,null,true,DateTime.UtcNow);
  sample(null,false);sample(15,false);
  model.RememberNotices(model.PendingBatteryNotices(DateTime.UtcNow),null,false,DateTime.UtcNow);
  check(model.agenda.History.Count==1,"нет дублей в истории до доставки");
  model.AcknowledgeBattery(model.devices[mouse.Id]);
  for(int i=0;i<4;i++){
   sample(null,false);sample(15,false);sample(15,true);sample(16,false);sample(20,false);sample(15,false);
   check(model.PendingBatteryNotices(DateTime.UtcNow).Length==0,"повторное предупреждение при 15%");
  }
  model.ApplyHidReadings(true,new AuraBatteryHid.Reading[0]);model.SetBadges();
  check(Equals(picture.Tag,"battery")&&model.devices.Count==0,"приёмник действительно отключён");
  model.batteryRecords=ReadBatteryRecords(Profile.Json.Serialize(model.BatteryRecords),BatteryRecord.Minute(DateTime.UtcNow));
  sample(15,false);
  check(model.PendingBatteryNotices(DateTime.UtcNow).Length==0,"защита от повтора после перезапуска");
  sample(38,true);
  model.BatteryInfo(mouse.Id).Recovery=DateTime.UtcNow.AddSeconds(-20);
  sample(43,true);sample(14,false);
  check(model.PendingBatteryNotices(DateTime.UtcNow).Length==1,"новый разряд после зарядки");
  model.ApplyHidReadings(true,new AuraBatteryHid.Reading[0]);
  var receiver=new AuraBatteryHid.Reading{Source="GameSir",Id=@"hid\vid_3537&pid_1098\1",Name="GameSir",Percent=62};
  model.ApplyHidReadings(false,new[]{receiver});
  check(model.devices.Values.Single().Value==62,"геймпад подключён");
  receiver.Percent=null;model.ApplyHidReadings(false,new[]{receiver});model.DrawDevices();
  check(rows()==0&&model.devices.Count==0,"приёмник без геймпада");
  receiver.Charging=true;model.ApplyHidReadings(false,new[]{receiver});model.DrawDevices();
  check(rows()==1,"подтверждённая зарядка без процентов");
  model.ApplyHidReadings(false,new AuraBatteryHid.Reading[0]);model.DrawDevices();
  check(rows()==0,"приёмник отключён");
  receiver.PadToken="one";receiver.Percent=62;receiver.Charging=false;
  model.ApplyHidReadings(false,new[]{receiver});
  var cable=new AuraBatteryHid.Reading{Source="GameSir",Id=@"hid\vid_3537&pid_100f\1",PadToken="one",
   Name="GameSir · USB",Charging=true};
  var rawPad=new ControllerBattery.Pad{Key="pad:raw:one",Hardware="VID_3537&PID_100F",Name=cable.Name,Wired=true};
  model.ApplyControllers(new List<ControllerBattery.Pad>{rawPad});
  model.ApplyHidReadings(false,new[]{receiver,cable});model.DrawDevices();model.SetBadges();
  model.deviceList.Measure(new Size(360,Double.PositiveInfinity));
  model.deviceList.Arrange(new Rect(model.deviceList.DesiredSize));
  model.deviceList.UpdateLayout();
  check(rows()==1&&model.devices.Count==0&&Equals(picture.Tag,"pad")&&
   Inspect<TextBlock>(model.deviceList).Any(x=>x.Text.Contains("Последний замер · 62%")),"история при зарядке без ложного процента");
  cable.Percent=9;
  model.ApplyHidReadings(false,new[]{receiver,cable});model.DrawDevices();model.SetBadges();
  check(rows()==1&&model.devices.Values.Single().UsbPower&&panel.Txt("DeviceChargeText").Text=="9%"&&
   model.PendingBatteryNotices(DateTime.UtcNow).Length==0,"USB в приоритете, без уведомления при зарядке");
  cable.Percent=82;model.ApplyHidReadings(false,new[]{cable});model.DrawDevices();
  check(rows()==1&&model.devices.Values.Single().Value==82,"обновление процента по USB");
  model.ApplyControllers(new List<ControllerBattery.Pad>());
  model.ApplyHidReadings(false,new[]{receiver});model.DrawDevices();
  check(rows()==1&&model.devices.Values.Single().Value==62&&!model.devices.Values.Single().Charging,"возврат на приёмник");
  model.ApplyHidReadings(false,new AuraBatteryHid.Reading[0]);model.DrawDevices();
  check(rows()==0,"отключение геймпада");
  Console.WriteLine("PASS: GameSir USB, last measurement, live charging, no duplicate receiver, unplug");
  SetBadges();
  Console.WriteLine("PASS: live Bluetooth presence, late results, reconnection, battery rows, badge, alerts and USB receivers");
 }
}
