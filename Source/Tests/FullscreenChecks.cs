using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;

internal sealed partial class Aura {
 sealed partial class Bar {
  internal void CheckReservation(){
   // Test the production decision without registering an AppBar on the test desktop.
   if(registered||a.armed)throw new InvalidOperationException();
   try{
    if(UpdateReservation(60,"screen")||!pendingArea||!Positioned||registered||reserved!=0||
       !a.FullscreenInUse())throw new InvalidDataException("Первый запуск поверх игры");
    reserved=60;placement="screen";rect.Top=d.WorkBottom;
    if(UpdateReservation(78,placement)||!pendingArea||
       UpdateReservation(2,placement)||!pendingArea||
       UpdateReservation(60,placement)||pendingArea||
       !UpdateReservation(78,"changed monitor")||pendingArea)
     throw new InvalidDataException("Резервирование рабочей области во время игры");
    lastGamePid++;
    bool stale=UpdateReservation(78,placement);
    lastGamePid--;
    if(!stale||pendingArea)throw new InvalidDataException("Проверка владельца окна игры");
    UpdateReservation(78,placement);
    if(!pendingArea)throw new InvalidDataException("Ожидание выхода из игры");
    int width=d.Right-d.Left,height=d.Bottom-d.Top;
    // The test window has the size of the monitor but its top is above the screen.
    if(!AuraDesk.Place(lastGame,d.Left,d.Top-60,width,height)||
       AuraDesk.FullscreenOffset(lastGame,d.Left,d.Top,width,height)!=60)
     throw new InvalidDataException("Измерение сдвига полноэкранного окна вверх");
    rect.Top=d.Bottom-60;
    if(FullscreenOffset(lastGame)!=60||CoverStillValid())
     throw new InvalidDataException("Сдвиг на высоту панели");
    a.UpdateForeground(lastGame,true);
    if(!hidden||!CoverStillValid()||!a.FullscreenInUse()||
       AuraDesk.AlignShiftedClient(lastGame,lastGamePid+1,d,60,lastGame)||
       AuraDesk.AlignShiftedClient(lastGame,lastGamePid,d,60,h)||
       AuraDesk.AlignShiftedClient(lastGame,lastGamePid,d,48,lastGame))
     throw new InvalidDataException("Проверка окна, владельца и величины сдвига");
    // A non-interactive Windows runner need not grant activation. Supply the
    // simulated foreground event, but verify the actual input focus stays put.
    var before=AuraNative.GetForegroundWindow();
    bool aligned=AuraDesk.AlignShiftedClient(lastGame,lastGamePid,d,60,lastGame);
    int offset=AuraDesk.FullscreenOffset(lastGame,d.Left,d.Top,width,height);
    var after=AuraNative.GetForegroundWindow();
    Console.WriteLine("Fullscreen probe: foreground matched={0}, focus stable={1}, placement={2}, offset={3}",
      before==lastGame,before==after,aligned,offset);
    if(!aligned||offset!=0||before!=after)
     throw new InvalidDataException("Восстановление позиции без изменения размера и фокуса");
    a.UpdateForeground(lastGame,true);
    if(!hidden||!CoverStillValid()||!AuraDesk.Place(lastGame,d.Left,d.Top,width,height-60)||
       !UpdateReservation(78,placement)||pendingArea)
     throw new InvalidDataException("Возврат рабочей области после игры");
   }finally{
    reserved=0;placement=null;rect=new AuraShell.Rect();pendingArea=false;
   }
  }
 }
 void CheckFullscreenReturn(Bar bar){
  var previous=draft;
  var d=bar.d;
  var probe=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
   Width=200,Height=120,ShowInTaskbar=false,AllowsTransparency=true,Opacity=0};
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Полный экран · "+name);};
  try{
   var edited=draft=new Profile("{}");
   edited.options["GameMode"]=false;
   edited.options["FullHide"]=true;
   Navigate(0,2);
   bar.Position();bar.w.UpdateLayout();
   probe.Show();probe.Activate();
   var hwnd=new WindowInteropHelper(probe).Handle;
   int width=d.Right-d.Left,height=d.Bottom-d.Top;
   check(AuraDesk.Place(hwnd,d.Left,d.Top,width,height-2)&&bar.CoveredBy(hwnd),"окно без рамки и округление");
   check(AuraDesk.Place(hwnd,d.Left,d.Top,width,height)&&bar.CoveredBy(hwnd),"размер монитора");
   // Use a real HWND in this process and simulate the foreground notification
   // of a different process. No game, global hook or real AppBar is required.
   settings.IsEnabled=false;
   UpdateForeground(hwnd,true);
   check(SettingsVisible&&!bar.hidden,"модальное окно настроек");
   settings.IsEnabled=true;
   probe.Activate();
   bar.HoldPanel(900);
   check(bar.NeedsFullscreenRefresh(hwnd),"пропущенное событие фокуса");
   UpdateForeground(hwnd,true);
   check(!SettingsVisible&&!editing&&settings.WindowState==WindowState.Minimized&&
    ReferenceEquals(draft,edited),"возврат из редактора с черновиком");
   check(bar.hidden&&!bar.w.Topmost&&bar.w.Opacity==0&&!bar.w.IsHitTestVisible&&!game,
    "скрытие при первом событии независимо от тихого режима");
   UpdateForeground(IntPtr.Zero,false);
   check(bar.hidden,"переход без активного окна");
   OpenSettings(bar);
   UpdateForeground(new WindowInteropHelper(settings).Handle,false);
   check(SettingsVisible&&editing&&ReferenceEquals(draft,edited)&&!bar.hidden&&bar.w.IsHitTestVisible,
    "возобновление редактирования");
   bar.HoldPanel(900);
   settings.WindowState=WindowState.Minimized;
   check(bar.NeedsFullscreenRefresh(hwnd),"возврат после ручного сворачивания");
   traySource=bar;
   UpdateForeground(hwnd,true);
   check(!bar.hidden&&!bar.NeedsFullscreenRefresh(hwnd),"открытый трей");
   traySource=null;
   launchBar=bar;
   UpdateForeground(hwnd,true);
   check(!bar.hidden&&!bar.NeedsFullscreenRefresh(hwnd),"открытый Пуск");
   launchBar=null;
   edited.options["FullHide"]=false;
   UpdateForeground(hwnd,true);
   check(!bar.hidden&&!bar.NeedsFullscreenRefresh(hwnd),"отключённое скрытие");
   edited.options["FullHide"]=true;
   check(bar.NeedsFullscreenRefresh(hwnd),"повторная проверка видимой панели");
   UpdateForeground(hwnd,true);
   check(bar.hidden&&bar.GameCoversMonitor(),"повторное скрытие");
   probe.Activate();
   bar.CheckReservation();
   Console.WriteLine("PASS: first AppBar reservation deferred, 60px upward shift restored, owner and focus guarded");
   UpdateForeground(hwnd,true);
   check(!bar.hidden&&bar.w.Topmost&&bar.w.IsHitTestVisible&&bar.w.Opacity==1,
    "обычное окно с местом под панель");
   Console.WriteLine("PASS: borderless window, editor return, hold recovery, reservation, tray and Start");
  }finally{
   launchBar=traySource=null;
   probe.Close();
   active=bar.cover=bar.lastGame=IntPtr.Zero;activeOwner=bar.lastGamePid=0;
   draft=previous;
   if(bar.hidden)bar.SetHidden(false);
   settings.WindowState=WindowState.Normal;settings.Activate();Navigate(0);
  }
 }
}
