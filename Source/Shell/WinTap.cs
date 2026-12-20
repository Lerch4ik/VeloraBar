using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

// No text conversion, storage or transmission. Only remember which Win key
// is held and whether it is part of a chord.
internal sealed class WinGesture {
 int held;
 bool chord;
 internal bool Update(int vk,bool down,bool modified){
  int bit=vk==0x5B?1:vk==0x5C?2:0;
  if(bit==0){if(held!=0)chord=true;return false;}
  if(down){
   if(held==0)chord=modified;
   else if((held&bit)==0||modified)chord=true;
   held|=bit;
   return false;
  }
  bool tap=held==bit&&!chord&&!modified;
  held&=~bit;
  return tap;
 }
}
internal sealed class WinTap:IDisposable {
 delegate IntPtr Proc(int code,IntPtr msg,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookExW(int id,Proc proc,IntPtr module,uint thread);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr handle);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr msg,IntPtr data);
 readonly WinGesture gesture=new WinGesture();
 volatile bool stopped;
 volatile Dispatcher pump;
 internal volatile string Status="запуск";
 Proc callback;
 Action toggle;
 internal void Start(Action action){
  toggle=action;
  var t=new Thread(Listen){IsBackground=true,Name="VeloraBar Win shortcut"};
  t.Start();
 }
 void Listen(){
  IntPtr hook=IntPtr.Zero;
  try{
   pump=Dispatcher.CurrentDispatcher;
   if(stopped)return;
   callback=Handle;
   hook=SetWindowsHookExW(13,callback,GetModuleHandle(null),0);
   if(hook==IntPtr.Zero){Status="недоступна · код "+Marshal.GetLastWin32Error();return;}
   Status="Пуск VeloraBar";
   if(!stopped)Dispatcher.Run();
  }catch{Status="обработчик недоступен";}
  finally{
   if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
   GC.KeepAlive(callback);
  }
 }
 IntPtr Handle(int code,IntPtr msg,IntPtr data){
  if(code==0&&!stopped){
   try{
    int flags=Marshal.ReadInt32(data,8);
    if((flags&0x10)==0){
     int vk=Marshal.ReadInt32(data);
     bool win=vk==0x5B||vk==0x5C;
     bool down=(flags&0x80)==0;
     if(gesture.Update(vk,down,win&&AuraNative.WinModified())&&!stopped){
      if(AuraNative.FinishWinTap((ushort)vk)){
       Status="Пуск VeloraBar";
       toggle();
       return new IntPtr(1);
      }
      Status="Windows отклонила переключение";
     }
    }
   }catch{Status="ошибка переключения";}
  }
  return CallNextHookEx(IntPtr.Zero,code,msg,data);
 }
 public void Dispose(){
  stopped=true;
  var d=pump;
  if(d!=null&&!d.HasShutdownStarted&&!d.HasShutdownFinished)d.BeginInvokeShutdown(DispatcherPriority.Send);
 }
}
