using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class Aura {
 PrivacyUsage privacy;
 bool privacyBusy;
 Action drawPrivacy;
 bool PrivacyNeeded{
  get{return !ending&&!demo&&!checking&&(drawPrivacy!=null||bars.Any(b=>!b.closed&&C.Widget(b.primary,"Privacy",b.key)));}
 }
 void StopPrivacy(){
  if(privacy!=null)privacy.Dispose();
  privacy=null;
 }
 void ApplyPrivacy(PrivacyUsage next){
  bool changed=!next.Matches(privacy);
  StopPrivacy();privacy=next;
  if(!changed)return;
  // A widget can live in any of the three lanes, including an otherwise
  // empty centre lane when using the Windows taskbar.
  foreach(var bar in bars)bar.Style();
  if(drawPrivacy!=null)drawPrivacy();
 }
 async void SyncPrivacy(bool refresh=false){
  if(checking)return;
  if(!PrivacyNeeded){StopPrivacy();return;}
  if(privacyBusy||!refresh&&privacy!=null)return;
  privacyBusy=true;
  try{
   var next=await Task.Run(()=>PrivacyUsage.Read());
   if(!PrivacyNeeded){next.Dispose();return;}
   Action retry=()=>{if(privacy==next)SyncPrivacy(true);};
   if(!next.Watch(()=>Post(()=>{
    if(privacy==next)Defer("Микрофон и камера",120,retry,true);
   })))Defer("Микрофон и камера",5000,retry,true);
   ApplyPrivacy(next);
  }finally{privacyBusy=false;}
 }
 sealed partial class Bar {
  void PrivacyIndicator(){
   var button=Btn("Privacy");
   bool enabled=c.Widget(primary,"Privacy",key);
   var state=enabled?a.privacy:null;
   bool mic=state!=null&&state.MicOn,camera=state!=null&&state.CameraOn;
   Show("PrivacyMic",mic);Show("PrivacyCamera",camera);Show("PrivacyIdle",!mic&&!camera);
   Show("Privacy",enabled&&(mic||camera||a.editing||a.anchor==button));
   string hint=mic?"Микрофон · "+String.Join(", ",state.Microphone):"";
   if(camera)hint+=(mic?"\n":"")+"Камера · "+String.Join(", ",state.Camera);
   if(hint=="")hint="Микрофон и камера";
   if(!Equals(button.ToolTip,hint))HintButton(button,hint);
  }
 }

 Action<string[]> PrivacySection(StackPanel body,bool mic){
  string title=mic?"Микрофон":"Камера",color=mic?"#FFD184":"#78E6BB";
  string uri=mic?"ms-settings:privacy-microphone":"ms-settings:privacy-webcam";
  var area=Child(body,new Border{CornerRadius=new CornerRadius(14),Background=Paint("#FFFFFF",.055),
   Padding=new Thickness(13,12,13,9),Margin=new Thickness(2,1,2,7)});
  var row=new DockPanel();area.Child=row;
  var icon=Glyph(mic?"\uE720":"\uE722",17);
  var tile=Child(row,new Border{Width=34,Height=34,Child=icon,CornerRadius=new CornerRadius(12),
   VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,0,11,0)});
  var info=Child(row,new StackPanel());
  var header=Child(info,new DockPanel());
  var status=Single(header,"",12,true);DockPanel.SetDock(status,Dock.Right);
  Single(header,title,15,true);
  var names=Child(info,new StackPanel());
  var link=ActionButton(info,"",()=>{if(!demo&&!checking){CloseCard();Open(uri);}});
  link.HorizontalAlignment=HorizontalAlignment.Left;link.Background=System.Windows.Media.Brushes.Transparent;
  link.Margin=new Thickness(-5,5,0,0);link.Padding=new Thickness(5,3,5,3);link.MinHeight=25;
  var caption=new StackPanel{Orientation=Orientation.Horizontal};link.Content=caption;
  Single(caption,"Настроить доступ",12,true).Foreground=Paint(Accent);
  var arrow=Child(caption,Glyph("\uE8A7",11));arrow.Margin=new Thickness(7,1,0,0);arrow.Foreground=Paint(Accent);
  HintButton(link,title+" · параметры конфиденциальности Windows");link.Tag=uri;
  link.IsEnabled=!demo||checking;
  return apps=>{
   bool active=apps!=null&&apps.Length>0;
   tile.Background=Paint(active?color:"#FFFFFF",active?.15:.07);
   icon.Foreground=status.Foreground=Paint(active?color:"#BDC0D0");
   status.Text=privacy==null&&!demo?"Проверка…":apps==null?"Нет данных":active?"Используется":"Нет активности";
   names.Children.Clear();
   if(active)foreach(string name in apps){
    var app=Single(names,name,14);app.Margin=new Thickness(0,5,0,0);app.ToolTip=name;
   }
  };
 }
 void PrivacyCard(FrameworkElement target){
  var body=Card(target,"Микрофон и камера",372);if(body==null)return;
  var mic=PrivacySection(body,true);var camera=PrivacySection(body,false);
  var note=Label(body,demo&&!checking?"В деморежиме проверка доступа отключена.":
   "Windows может показывать не все приложения. VeloraBar не записывает звук и видео.",12);
  note.Foreground=Paint("#BDC0D0");note.LineHeight=18;note.Margin=new Thickness(6,3,6,0);
  drawPrivacy=()=>{
   mic(privacy==null?null:privacy.Microphone);
   camera(privacy==null?null:privacy.Camera);
  };
  card.Closed+=delegate{
   drawPrivacy=null;
   if(ending)return;
   // Hold the anchor while the card is open, even if the session ends.
   if(target.Name=="Privacy"&&(privacy==null||!privacy.Active))foreach(var bar in bars)bar.Style();
   SyncPrivacy();
  };
  drawPrivacy();SyncPrivacy(true);
 }
}
