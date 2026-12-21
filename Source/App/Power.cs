using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

internal sealed partial class Aura {
 enum PowerAction { Lock,Sleep,Off,Restart,UpdateOff,UpdateRestart,Updates }

 static class WindowsPower {
  [DllImport("user32.dll",SetLastError=true)] static extern bool LockWorkStation();
  [DllImport("powrprof.dll")] [return:MarshalAs(UnmanagedType.U1)]
  internal static extern bool IsPwrSuspendAllowed();
  [DllImport("powrprof.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.U1)]
  static extern bool SetSuspendState(byte hibernate,byte force,byte disableWake);
  [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
  [DllImport("advapi32.dll",SetLastError=true)]
  static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
  [StructLayout(LayoutKind.Sequential)] struct Privilege {public uint count,low;public int high;public uint attributes;}
  [StructLayout(LayoutKind.Sequential)] struct Luid {public uint low;public int high;}
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
  static extern bool LookupPrivilegeValue(string system,string name,out Luid id);
  [DllImport("advapi32.dll",SetLastError=true)]
  static extern bool AdjustTokenPrivileges(IntPtr token,bool all,ref Privilege state,int size,out Privilege old,out int used);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
  static extern uint InitiateShutdown(string machine,string message,uint grace,uint flags,uint reason);

  internal static bool UpdatesPending(){
   try{
    using(var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
     if(key!=null)return true;
   }catch{}
   object info=null;
   try{
    info=Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.SystemInfo",true));
    return (bool)((dynamic)info).RebootRequired;
   }catch{return false;}
   finally{if(info!=null&&Marshal.IsComObject(info))Marshal.ReleaseComObject(info);}
  }
  internal static uint Flags(PowerAction action){
   const uint restart=4,powerOff=8,installUpdates=0x40;
   switch(action){
    case PowerAction.Off:return powerOff;
    case PowerAction.Restart:return restart;
    case PowerAction.UpdateOff:return powerOff|installUpdates;
    case PowerAction.UpdateRestart:return restart|installUpdates;
    default:throw new ArgumentOutOfRangeException("action");
   }
  }
  internal static void Execute(PowerAction action){
   if(action==PowerAction.Lock){
    if(!LockWorkStation())throw new Win32Exception();
    return;
   }
   if(action==PowerAction.Updates){Open("ms-settings:windowsupdate");return;}
   // Temporarily enable only the local shutdown right already assigned by Windows.
   IntPtr token;
   if(!OpenProcessToken(GetCurrentProcess(),0x20|0x8,out token))throw new Win32Exception();
   try{
    Luid id;
    if(!LookupPrivilegeValue(null,"SeShutdownPrivilege",out id))throw new Win32Exception();
    var grant=new Privilege{count=1,low=id.low,high=id.high,attributes=2};
    Privilege previous;int used;
    if(!AdjustTokenPrivileges(token,false,ref grant,Marshal.SizeOf(typeof(Privilege)),out previous,out used))throw new Win32Exception();
    int error=Marshal.GetLastWin32Error();
    if(error!=0)throw new Win32Exception(error);
    try{
     if(action==PowerAction.Sleep){
      if(!SetSuspendState(0,0,0))throw new Win32Exception();
     }else{
      uint result=InitiateShutdown(null,null,0,Flags(action),0x80000000);
      if(result!=0)throw new Win32Exception((int)result);
     }
    }finally{
     if(previous.count!=0)AdjustTokenPrivileges(token,false,ref previous,Marshal.SizeOf(typeof(Privilege)),out grant,out used);
    }
   }finally{CloseHandle(token);}
  }
 }

 static void PowerOptions(ContextMenu menu,bool sleep,bool updates,Action<PowerAction> run){
  menu.Items.Clear();
  LaunchAction(menu,"\uE72E","Заблокировать",()=>run(PowerAction.Lock));
  if(sleep)LaunchAction(menu,"\uE708","Спящий режим",()=>run(PowerAction.Sleep));
  LaunchAction(menu,"\uE7E8","Завершение работы",()=>run(PowerAction.Off));
  LaunchAction(menu,"\uE777","Перезагрузка",()=>run(PowerAction.Restart));
  if(updates){
   LaunchAction(menu,"\uE895","Обновить и завершить работу",()=>run(PowerAction.UpdateOff));
   LaunchAction(menu,"\uE895","Обновить и перезагрузить",()=>run(PowerAction.UpdateRestart));
  }
  LaunchAction(menu,"\uE72C","Центр обновления Windows",()=>run(PowerAction.Updates));
 }
 Task<bool> updateProbe;
 DateTime lastProbe;
 void AddPowerButton(Window owner,Panel footer){
  var button=Mini(footer,"\uE7E8","Питание",()=>{});
  button.Width=38;button.Height=34;button.FontSize=17;
  button.Margin=new Thickness(9,0,0,0);button.Background=Paint(Accent,.14);
  DockPanel.SetDock(button,Dock.Right);
  var menu=LaunchMenu(owner);
  menu.PlacementTarget=button;menu.Placement=PlacementMode.Top;
  menu.VerticalOffset=-6;
  Action<PowerAction> run=action=>{
   if(ending||checking||demo||launcher!=owner)return;
   CloseLauncher();
   WindowsPower.Execute(action);
  };
  if(checking||demo){
   button.IsEnabled=false;HintButton(button,"Питание недоступно в деморежиме");return;
  }
  owner.ContentRendered+=async delegate{
   if(await ProbeUpdates()&&launcher==owner){
    button.Foreground=Paint(Accent);HintButton(button,"Питание · доступны обновления");
   }
  };
  button.Click+=async delegate{
   if(menu.IsOpen){menu.IsOpen=false;return;}
   if(launcher!=owner||!button.IsEnabled)return;
   button.IsEnabled=false;
   try{
    var status=ProbeUpdates();
    // Build once before showing so a late reply cannot move power actions under the cursor.
    if(!status.IsCompleted)await Task.WhenAny(status,Task.Delay(300));
    if(launcher!=owner||ending)return;
    PowerOptions(menu,WindowsPower.IsPwrSuspendAllowed(),status.IsCompleted&&await status,run);
    menu.IsOpen=true;
   }catch(Exception e){Log(e);Error("Не удалось открыть меню питания.");}
   finally{button.IsEnabled=true;}
  };
  owner.Closed+=delegate{menu.IsOpen=false;};
 }
 Task<bool> ProbeUpdates(){
  if(updateProbe==null||updateProbe.IsCompleted&&(DateTime.UtcNow-lastProbe).TotalSeconds>=30){
   lastProbe=DateTime.UtcNow;updateProbe=Task.Run(()=>WindowsPower.UpdatesPending());
  }
  return updateProbe;
 }
}
