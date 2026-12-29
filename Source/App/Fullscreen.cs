using System;
using System.Diagnostics;

internal sealed partial class Aura {
 // The update installer may still own the foreground while a game is behind it.
 // Take this snapshot before changing Explorer's taskbar state.
 void DetectRunningGame(Bar main){
  main.CheckFirstPlacement();
  if(main.GameCoversMonitor())return;
  Process[] games;
  try{games=Process.GetProcessesByName("dota2");}
  catch(InvalidOperationException){return;}
  catch(System.ComponentModel.Win32Exception){return;}
  foreach(var proc in games){
   using(proc)try{
    var window=proc.MainWindowHandle;
    if(window==IntPtr.Zero||AuraNative.ProcessId(window)!=(uint)proc.Id)continue;
    int offset=main.FullscreenOffset(window);
    if(offset>=0)main.RememberGame(window,(uint)proc.Id,offset);
   }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
 }
 sealed partial class Bar {
  int shift;
  bool recoveryAttempted;
  static bool DotaWindow(IntPtr window){
   return AuraNative.ProcessPath(window).EndsWith(@"\dota2.exe",StringComparison.OrdinalIgnoreCase);
  }
  internal int FullscreenOffset(IntPtr window){
   int offset=AuraDesk.FullscreenOffset(window,d.Left,d.Top,d.Right-d.Left,d.Bottom-d.Top);
   if(offset<=0)return offset;
   // An arbitrary window being moved between displays is not a game.
   bool known=window==lastGame&&lastGamePid!=0&&AuraNative.ProcessId(window)==lastGamePid;
   if(known&&(offset==shift||reserved>0&&Math.Abs(d.Bottom-rect.Top-offset)<=3))return offset;
   return DotaWindow(window)?offset:-1;
  }
  internal void RememberGame(IntPtr window,uint owner,int offset){
   if(lastGame!=window||lastGamePid!=owner||offset!=shift)recoveryAttempted=false;
   lastGame=window;lastGamePid=owner;shift=offset;
  }
  internal void CheckFirstPlacement(){
   var window=AuraNative.GetForegroundWindow();
   if(window==IntPtr.Zero)return;
   uint owner=AuraNative.ProcessId(window);
   if(owner==0||owner==Pid)return;
   int offset=FullscreenOffset(window);
   if(offset<0)return;
   RememberGame(window,owner,offset);
   if(hidden||!FullHide||a.SettingsVisible||a.launchBar==this||a.traySource==this||HoldForSwitch())return;
   cover=window;
   SetHidden(true);
  }
  internal void RecoverShift(IntPtr window,uint owner,int offset){
   if(!a.Replacing||recoveryAttempted||a.positioning)return;
   // Remove our own reservation first. Give Windows time to restore the position
   // before considering a single, position-only correction for Dota.
   if(registered)ReleaseArea();
   pendingArea=true;
   var display=d;
   a.Defer("Смещение игры "+key,180,()=>{
    if(closed||!hidden||!FullHide||!a.Replacing||window!=lastGame||owner!=lastGamePid||
       offset!=shift||recoveryAttempted||AuraNative.GetForegroundWindow()!=window)return;
    recoveryAttempted=true;
    if(!DotaWindow(window))return;
    if(AuraDesk.AlignShiftedClient(window,owner,display,offset,AuraNative.GetForegroundWindow())){
     a.SwitchNote("Полный экран · Dota 2 · сдвиг вверх на "+offset+" пкс, запрошен возврат к краю экрана");
     a.Defer("Проверка положения игры "+key,120,a.UpdateActive,true);
    }
   });
  }
 }
}
