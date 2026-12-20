using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 readonly Dictionary<string,Action<BitmapSource>> mixerImages=new Dictionary<string,Action<BitmapSource>>();
 static TextBlock Single(Panel parent,string value,double size,bool bold=false){
  return Child(parent,new TextBlock{Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
   TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
 }
 static Slider MediaSlider(Panel parent,Window host,string name,double max){
  var slider=Child(parent,new Slider{Style=(Style)host.FindResource("MediaSlider"),Minimum=0,Maximum=max});
  AutomationProperties.SetName(slider,name);return slider;
 }
 static void HintButton(Button button,string title){
  button.ToolTip=title;AutomationProperties.SetName(button,title);
 }
 void MixerIcon(AuraAudio.Row row,Grid icon){
  var app=items.FirstOrDefault(it=>row.Pid!=0&&it.windows.Any(h=>AuraNative.ProcessId(h)==row.Pid));
  if(app==null&&!String.IsNullOrEmpty(row.Path))
   app=items.FirstOrDefault(it=>String.Equals(row.Path,it.path,StringComparison.OrdinalIgnoreCase));
  IntPtr window=app==null?IntPtr.Zero:app.windows.FirstOrDefault();
  string path=String.IsNullOrEmpty(row.Path)&&app!=null?app.path:row.Path;
  string id="mixer:"+row.Key+":"+row.Pid+":"+row.IconPath;
  Action<BitmapSource> render=bmp=>{
   icon.Children.Clear();Child(icon,new Image{Source=bmp,Stretch=Stretch.Uniform,Width=21,Height=21});
  };
  BitmapSource image;
  if((app!=null&&icons.TryGetValue(app.id,out image))||icons.TryGetValue(id,out image)||
     (!String.IsNullOrEmpty(path)&&icons.TryGetValue(Profile.Id(path),out image))){render(image);return;}
  if(row.Pid==0&&String.IsNullOrEmpty(row.IconPath)&&String.IsNullOrEmpty(path))return;
  mixerImages[id]=render;
  if(pending.Add(id))AuraNative.QueueIcon(id,path,window,row.Pid,row.IconPath??"");
 }
 void Sound(FrameworkElement target,AuraAudio.Row[] sample=null){
  var body=Card(target,"Звук",334,()=>{CloseCard();Open("ms-settings:sound");});
  if(body==null)return;
  var host=card;mixer=true;
  host.Closed+=delegate{mixerImages.Clear();};
  var toolbar=Child(body,new DockPanel{Margin=new Thickness(0,0,0,3)});
  var mic=Mini(toolbar,"\uE720","Микрофон",()=>{});
  DockPanel.SetDock(mic,Dock.Right);mic.Width=34;mic.Height=30;mic.Margin=new Thickness(6,0,0,0);
  var output=ActionButton(toolbar,"",()=>{});output.Margin=new Thickness(0);output.MinHeight=30;output.Padding=new Thickness(9,3,9,3);
  output.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  var deviceCaption=new DockPanel();output.Content=deviceCaption;
  var arrow=Single(deviceCaption,"\uE70D",11);arrow.FontFamily=mic.FontFamily;DockPanel.SetDock(arrow,Dock.Right);
  var headphone=Single(deviceCaption,"\uE7F6",14);headphone.FontFamily=mic.FontFamily;headphone.Margin=new Thickness(0,0,8,0);
  var deviceName=Single(deviceCaption,"Устройство вывода",12);
  var main=Child(body,new StackPanel());
  var divider=Child(body,new Border{Height=1,Margin=new Thickness(1,4,1,4),Background=Paint("#22FFFFFF")});
  var list=Child(body,new ScrollViewer{MaxHeight=200,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false});
  var rows=new StackPanel();list.Content=rows;
  var outputRows=new StackPanel();
  var note=Single(body,"",12);note.Visibility=Visibility.Collapsed;
  Action<string> message=text=>{note.Text=text;note.ToolTip=text;note.Visibility=V(text!="");};
  var fields=new Dictionary<string,Action<AuraAudio.Row>>();
  bool sync=false;Action load=null;
  Action<bool> updateMic=toggle=>{
   try{
    bool off=AuraAudio.Microphone(toggle);mic.Content=off?"\uEC54":"\uE720";
    mic.Foreground=off?Brushes.LightCoral:Brushes.White;
    HintButton(mic,off?"Включить основной микрофон":"Выключить основной микрофон");
   }catch{mic.Content="\uEC54";mic.Foreground=Brushes.Gray;HintButton(mic,"Микрофон недоступен");}
  };
  mic.Click+=delegate{updateMic(true);};
  Action<bool> showOutputs=on=>{
   list.Content=on?outputRows:rows;arrow.Text=on?"\uE70E":"\uE70D";list.ScrollToTop();
   divider.Visibility=V(on||rows.Children.Count>0);
  };
  Action<bool> devices=expand=>{
   outputRows.Children.Clear();
   try{
    foreach(var dev in AuraAudio.Outputs()){
     if(dev.Current){deviceName.Text=dev.Name;output.ToolTip=dev.Name;}
     if(!expand)continue;
     var b=ActionButton(outputRows,"",()=>{
      try{AuraAudio.ChooseOutput(dev.Id);deviceName.Text=dev.Name;output.ToolTip=dev.Name;AuraAudio.StopMeter();showOutputs(false);load();}
      catch{message("Не удалось сменить устройство вывода");}
     });
     b.Content=new TextBlock{Text=(dev.Current?"✓  ":"")+dev.Name,TextTrimming=TextTrimming.CharacterEllipsis};
     b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.ToolTip=dev.Name;b.FontSize=12;
     b.Padding=new Thickness(8,3,8,3);b.MinHeight=29;b.Margin=new Thickness(0,2,4,2);
     if(dev.Current)b.Background=Paint(Accent,.24);
    }
   }catch{}
   if(expand){if(outputRows.Children.Count==0)message("Нет доступных устройств вывода");else showOutputs(true);}
  };
  output.Click+=delegate{if(list.Content==outputRows)showOutputs(false);else devices(true);};
  load=()=>{
   fields.Clear();rows.Children.Clear();main.Children.Clear();mixerImages.Clear();message("");
   try{
    var data=sample??AuraAudio.Open(AuraNative.ProcessFile);
    foreach(var r in data.OrderByDescending(x=>x.Key=="master").ThenByDescending(x=>x.Active).ThenBy(x=>x.Name)){
     string key=r.Key;bool master=key=="master",system=key=="system";
     var row=Child(master?main:rows,new DockPanel{Height=master?43:40,Margin=new Thickness(1,0,4,0)});
     var mute=Mini(row,"\uE767","Звук",()=>{
      try{AuraAudio.Mute(key,!r.Muted);r.Muted=!r.Muted;fields[key](r);}catch{load();}
     });
     DockPanel.SetDock(mute,Dock.Right);mute.Width=27;mute.Background=Brushes.Transparent;
     if(!master&&!system){
      var pick=Mini(row,"\uE9D9","Источник индикатора плеера",()=>{
       C.studio["App"]=Profile.Get(C.studio,"App")==r.Name?"":r.Name;C.options["AudioMeter"]=true;
       Save();RefreshSong();if(settings!=null&&page==3)RefreshPage();load();
      });
      pick.Width=26;DockPanel.SetDock(pick,Dock.Right);
      bool selected=Profile.Get(C.studio,"App")==r.Name;
      pick.Background=selected?Paint(Accent,.23):Brushes.Transparent;
      pick.Foreground=selected?Paint(Accent):Paint("#A7ADBC");
      if(selected)HintButton(pick,"Вернуть весь звук в индикатор");
     }
     var icon=Child(row,new Grid{Width=21,Height=21,Margin=new Thickness(1,0,9,0)});
     var mark=Single(icon,master?"\uE994":system?"\uE782":"\uE8B7",16);
     mark.FontFamily=mic.FontFamily;mark.HorizontalAlignment=HorizontalAlignment.Center;mark.Foreground=master?Paint(Accent):Paint("#BBC1CF");
     if(!master&&!system){
      string caption=String.IsNullOrWhiteSpace(r.Name)?"?":r.Name.Trim();
      string[] swatches={"#6452AE","#167769","#805194","#2E629A","#8E4B59","#6B602C"};
      icon.Children.Clear();
      var tile=Child(icon,new Border{CornerRadius=new CornerRadius(6),Background=Paint(swatches[caption[0]%swatches.Length])});
      tile.Child=new TextBlock{Text=System.Globalization.StringInfo.GetNextTextElement(caption).ToUpperInvariant(),
       Foreground=Brushes.White,FontSize=12,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
      if(sample==null)MixerIcon(r,icon);
     }
     var stack=Child(row,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
     var header=Child(stack,new DockPanel());
     var percentage=Single(header,"",11,true);percentage.MinWidth=36;percentage.TextAlignment=TextAlignment.Right;
     DockPanel.SetDock(percentage,Dock.Right);
     var name=Single(header,r.Name,master?13:12,master);name.ToolTip=r.Name;
     var slider=MediaSlider(stack,host,r.Name,100);slider.IsSnapToTickEnabled=true;slider.TickFrequency=1;
     var percentColor=Paint(Accent);
     fields[key]=val=>{
      if(slider.IsMouseCaptureWithin||val==null)return;
      r.Muted=val.Muted;sync=true;slider.Value=val.Percent;sync=false;
      percentage.Text=val.Percent+"%";
      mute.Content=r.Muted?"\uE74F":val.Percent<35?"\uE993":"\uE767";
      mute.Foreground=r.Muted?Brushes.LightCoral:Brushes.White;
      HintButton(mute,(r.Muted?"Включить звук · ":"Отключить звук · ")+r.Name);
      slider.Opacity=r.Muted?.5:1;percentage.Foreground=r.Muted?Brushes.LightCoral:percentColor;
     };
     fields[key](r);
     slider.ValueChanged+=delegate{if(!sync&&sample==null)try{
      AuraAudio.SetLevel(key,(int)slider.Value);percentage.Text=(int)slider.Value+"%";
     }catch{message("Устройство недоступно");}};
    }
    divider.Visibility=V(list.Content==outputRows||rows.Children.Count>0);
   }catch{message("Устройство вывода недоступно");}
  };
  load();if(sample!=null)return;
  updateMic(false);devices(false);
  int tickNumber=0;Action tick=null;tick=()=>{
   if(card!=host)return;
   if(!body.IsMouseCaptureWithin)try{
    if(++tickNumber%5==0){
     updateMic(false);
     if(AuraAudio.OutputChanged()){showOutputs(false);devices(false);load();}
     else if(AuraAudio.SessionsChanged())load();
    }
    foreach(var pair in fields)pair.Value(AuraAudio.ReadLevel(pair.Key));
   }catch{load();}
   Defer("Микшер",550,tick,true);
  };
  Defer("Микшер",550,tick,true);
 }
}
