using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal sealed partial class Aura {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr CreateWindowExW(int ex,string cls,string title,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32.dll",EntryPoint="DestroyWindow")]
 static extern bool DestroyProbe(IntPtr handle);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]
 static extern int ProbeStyle(IntPtr handle,int index);
 void CheckShell(){
  // An adapter that came online may already have gigabytes in its counters.
  var previous=new Dictionary<string,AuraDesk.Traffic>{
   {"lan",new AuraDesk.Traffic{received=12345,sent=9000}},
   {"disconnected",new AuraDesk.Traffic{received=81234,sent=98765}}};
  var current=new Dictionary<string,AuraDesk.Traffic>{
   {"lan",new AuraDesk.Traffic{received=13369,sent=10}},
   {"wireless",new AuraDesk.Traffic{received=5000000000,sent=2500000000}}};
  var delta=AuraDesk.NetworkDelta(previous,current);
  if(delta.received!=1024||delta.sent!=0)throw new InvalidDataException("Скорость сети после смены адаптера");
  // Exercise staging and idempotent recovery on our own hidden HWND.
  // Never change a real taskbar or tray in the self-test.
  // WPF owns WS_EX_LAYERED on its own windows and can undo this style
  // synchronously. An unshown native popup has no such framework owner.
  var window=CreateWindowExW(0,"STATIC","",0x80000000,0,0,16,16,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
  if(window==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
  try{
   int before=ProbeStyle(window,-20);
   for(int i=0;i<2;i++){
    if(!AuraShell.StageOverflow(window)||(ProbeStyle(window,-20)&0x80000)==0)
     throw new InvalidDataException("Не применена прозрачность трея "+i+" / "+before+" / "+ProbeStyle(window,-20));
    if(AuraShell.StageOverflow(window))throw new InvalidDataException("Двойная обработка трея");
    if(!AuraShell.ReleaseOverflowStage(window)||!AuraShell.ReleaseOverflowStage(window)||ProbeStyle(window,-20)!=before)
     throw new InvalidDataException("Восстановление прозрачности трея "+i+" / "+before+" / "+ProbeStyle(window,-20));
   }
  }finally{DestroyProbe(window);}
  string root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"velora-shell-"+Guid.NewGuid().ToString("N"))).FullName;
  string first=Path.Combine(root,"А.lnk"),second=Path.Combine(root,"Б.lnk");
  IntPtr item=IntPtr.Zero;
  try{
   File.WriteAllText(first,"");File.WriteAllText(second,"");
   paths[first]=second;paths[second]=first;
   if(RevealPath(first)!=first)throw new InvalidDataException("Замкнутая цепочка ярлыков");
   paths.Remove(first);paths.Remove(second);
   uint attributes;
   if(SHParseDisplayName(@"shell:AppsFolder\Microsoft.Windows.Explorer",IntPtr.Zero,out item,0,out attributes)==0&&item!=IntPtr.Zero){
    var link=(IStartLink)(object)new ShellLinkObject();
    try{
     link.SetIDList(item);
     ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(first,true);
    }finally{ReleaseStartObject(link);}
    if(PinKey(first)!=PinKey(ExplorerExecutable))throw new InvalidDataException("Дубли Проводника на панели");
   }
  }finally{
   if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);
   paths.Remove(first);paths.Remove(second);
   Directory.Delete(root,true);
  }
  Console.WriteLine("PASS: network changes, tray staging recovery, shortcut cycles and taskbar identity");
 }
 void CheckGroupedPreview(Bar bar){
  var other=new Window();
  var h=new WindowInteropHelper(other).EnsureHandle();
  try{
   var original=new WindowInteropHelper(settings).Handle;
   var item=new Item{id="check",name="Проверка",path=""};
   titles[h.ToInt64()]="Вторая миниатюра";
   Preview(bar.Btn("Start"),item,new List<IntPtr>{original,h});
   if(peek==null||card==null)throw new InvalidDataException("Группа миниатюр");
   foreach(int state in new[]{0,1,-1}){
    peek.RenderSound(state);card.UpdateLayout();
    string label=state==1?"Включить звук приложения":"Отключить звук приложения";
    var volume=Inspect<Button>(card).Where(b=>Equals(b.ToolTip,label)).ToArray();
    if(volume.Length!=2||volume.Any(b=>b.Visibility!=V(state>=0)||b.IsEnabled!=(state>=0)))
     throw new InvalidDataException("Звук в группе миниатюр");
   }
   Console.WriteLine("PASS: synchronized audio buttons in a two-window WPF preview");
  }finally{CloseCard();titles.Remove(h.ToInt64());other.Close();}
 }
}
