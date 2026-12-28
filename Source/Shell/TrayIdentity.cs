using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

internal sealed partial class Aura {
 // Explorer can expose two anonymous NormalButtons and no NotifyItemIcon
 // after all notification icons have been moved into the overflow.
 sealed class TrayProof {
  readonly IntPtr host;
  readonly uint owner;
  readonly int[] runtime;
  readonly int stamp;
  readonly string name;
  internal TrayProof(IntPtr bar,uint pid,int[] id,string label,int tick){
   host=bar;owner=pid;runtime=id;name=label;stamp=tick;
  }
  internal bool Valid(IntPtr bar,uint pid,int now){
   return owner!=0&&pid==owner&&host!=IntPtr.Zero&&bar==host&&unchecked((uint)(now-stamp))<600000;
  }
  internal bool Same(int[] other,string label){
   if(runtime==null||other==null||runtime.Length==0||runtime.Length!=other.Length||label!=name)return false;
   for(int i=0;i<runtime.Length;i++)if(runtime[i]!=other[i])return false;
   return true;
  }
 }
 static volatile TrayProof confirmedTray;
 sealed class TrayChoice {
  internal bool marker,known,focused,excluded;
  internal AutomationElement wrapper;
 }
 static int PickTrayButton(TrayChoice[] entries,int anchors,int before,bool allowFocus){
  int marker=-1,known=-1,focus=-1;
  for(int i=0;i<entries.Length;i++){
   var e=entries[i];
   if(e.excluded)continue;
   if(e.marker)marker=marker==-1?i:-2;
   if(e.known)known=known==-1?i:-2;
   if(e.focused)focus=focus==-1?i:-2;
  }
  if(marker!=-1)return marker;
  if(anchors>0&&before==1&&!entries[0].excluded)return 0;
  if(known!=-1)return known;
  return allowFocus?focus:-1;
 }
 static bool TrayShortcut(string text){
  if(String.IsNullOrEmpty(text)||text.Length>64)return false;
  string key=text.Replace(" ","").Replace("\u00a0","").ToLowerInvariant();
  return key=="win+b"||key=="windows+b"||key=="windowskey+b"||key=="клавишаwindows+b"||key=="⊞+b";
 }
 static bool TrayMarker(AutomationElement.AutomationElementInformation info){
  // Read alternate accessibility metadata only inside a verified system button.
  const string cls="SystemTray.NormalButton",id="SystemTrayIcon";
  return AuraShell.TrayGlyph(info.Name)||AuraShell.IsChevron(cls,id,info.Name)||
   AuraShell.IsChevron(cls,id,info.HelpText)||TrayShortcut(info.AcceleratorKey)||TrayShortcut(info.AccessKey);
 }
 static TrayChoice InspectTrayButton(AutomationElement button,uint pid,CancellationToken cancel){
  var choice=new TrayChoice();
  var info=button.Current;
  if(!info.IsEnabled||info.ProcessId!=pid){choice.excluded=true;return choice;}
  var parent=button;
  for(int depth=0;depth<4&&!cancel.IsCancellationRequested;depth++){
   parent=TreeWalker.RawViewWalker.GetParent(parent);
   if(parent==null)break;
   var p=parent.Current;
   if(p.ProcessId!=pid)break;
   if(p.ClassName=="SystemTray.NotifyIconView"||p.AutomationId=="NotifyItemIcon"){
    choice.excluded=true;return choice;
   }
   if(p.ClassName=="SystemTray.IconView"||p.ClassName=="SystemTray.ChevronIconView"){
    if(choice.wrapper==null)choice.wrapper=parent;
    if(AuraShell.IsChevron(p.ClassName,p.AutomationId,p.Name)||TrayMarker(p))choice.marker=true;
   }
   if(p.AutomationId=="Chevron")choice.marker=true;
  }
  if(choice.marker||cancel.IsCancellationRequested)return choice;
  if(TrayMarker(info)){choice.marker=true;return choice;}
  var cache=new CacheRequest{TreeFilter=Automation.RawViewCondition};
  foreach(var prop in new[]{AutomationElement.ProcessIdProperty,AutomationElement.AutomationIdProperty,
   AutomationElement.ClassNameProperty,AutomationElement.NameProperty,AutomationElement.HelpTextProperty,
   AutomationElement.AcceleratorKeyProperty,AutomationElement.AccessKeyProperty})cache.Add(prop);
  AutomationElementCollection children;
  using(cache.Activate())children=button.FindAll(TreeScope.Descendants,Automation.RawViewCondition);
  foreach(AutomationElement child in children){
   if(cancel.IsCancellationRequested)break;
   var c=child.Cached;
   if(c.ProcessId!=pid||c.ClassName=="SystemTray.NotifyIconView"||c.AutomationId=="NotifyItemIcon")continue;
   if(c.ClassName=="SystemTray.ChevronIconView"||c.AutomationId=="Chevron"||TrayMarker(c)){
    choice.marker=true;break;
   }
  }
  return choice;
 }
 static void ReadTrayFocus(TrayChoice[] choices,List<AutomationElement> buttons,uint pid,CancellationToken cancel){
  var focus=AutomationElement.FocusedElement;
  for(int i=0;i<buttons.Count;i++){
   if(cancel.IsCancellationRequested)return;
   choices[i].focused=!choices[i].excluded&&buttons[i].Current.HasKeyboardFocus;
  }
  for(int depth=0;depth<7&&focus!=null&&!cancel.IsCancellationRequested;depth++){
   var current=focus.Current;
   if(current.ProcessId!=pid||current.ClassName=="SystemTray.NotifyIconView"||current.AutomationId=="NotifyItemIcon")break;
   bool found=false;
   for(int i=0;i<buttons.Count;i++){
    var wrapper=choices[i].wrapper;
    if(Automation.Compare(focus,buttons[i])||wrapper!=null&&Automation.Compare(focus,wrapper)){
     choices[i].focused=true;found=true;
    }
   }
   if(found||current.ClassName=="SystemTray.IconView"||current.ClassName=="Shell_TrayWnd")break;
   focus=TreeWalker.RawViewWalker.GetParent(focus);
  }
 }
}
