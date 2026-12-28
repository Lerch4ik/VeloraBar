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
   icon.Children.Clear();Child(icon,new Image{Source=bmp,Stretch=Stretch.Uniform,Width=24,Height=24});
  };
  BitmapSource image;
  if((app!=null&&icons.TryGetValue(app.id,out image))||icons.TryGetValue(id,out image)||
     (!String.IsNullOrEmpty(path)&&icons.TryGetValue(Profile.Id(path),out image))){render(image);return;}
  if(row.Pid==0&&String.IsNullOrEmpty(row.IconPath)&&String.IsNullOrEmpty(path))return;
  mixerImages[id]=render;
  if(pending.Add(id))AuraNative.QueueIcon(id,path,window,row.Pid,row.IconPath??"");
 }
 Button DeviceButton(Panel parent,bool input,out TextBlock name,out TextBlock arrow){
  var button=Child(parent,new Button{Margin=new Thickness(0),MinHeight=36,Padding=new Thickness(10,4,10,4),
   HorizontalContentAlignment=HorizontalAlignment.Stretch});
  var line=new DockPanel();button.Content=line;
  arrow=Single(line,"\uE70D",12);arrow.FontFamily=new FontFamily("Segoe MDL2 Assets");DockPanel.SetDock(arrow,Dock.Right);
  var icon=Single(line,input?"\uE720":"\uE767",16);icon.FontFamily=arrow.FontFamily;icon.Foreground=Paint(Accent);icon.Width=26;
  var label=Single(line,input?"Ввод":"Вывод",13,true);label.Width=56;
  name=Single(line,input?"Выбрать микрофон":"Выбрать устройство",13);
  name.Margin=new Thickness(0,0,8,0);name.Opacity=.86;
  return button;
 }
 void SelectMeterSource(string name){
  // Choosing in the mixer is an immediate action, independent of unsaved settings.
  string selected=String.Equals(Profile.Get(C.studio,"App"),name,StringComparison.OrdinalIgnoreCase)?"":name;
  p.studio["App"]=selected;p.options["AudioMeter"]=true;
  if(draft!=null){draft.studio["App"]=selected;draft.options["AudioMeter"]=true;}
  Save();
 }
 void Sound(FrameworkElement target,AuraAudio.Row[] sample=null){
  var body=Card(target,"Звук",382,()=>{CloseCard();Open("ms-settings:sound");});
  if(body==null)return;
  var host=card;mixer=true;
  host.Closed+=delegate{mixerImages.Clear();};
  TextBlock inputName,outputName,inputArrow,outputArrow;
  var output=DeviceButton(body,false,out outputName,out outputArrow);
  var toolbar=Child(body,new DockPanel{Margin=new Thickness(0,5,0,4)});
  var mic=Mini(toolbar,"\uE720","Микрофон",()=>{});
  DockPanel.SetDock(mic,Dock.Right);mic.Width=38;mic.Height=36;mic.Margin=new Thickness(6,0,0,0);
  var input=DeviceButton(toolbar,true,out inputName,out inputArrow);
  var main=Child(body,new StackPanel());
  var divider=Child(body,new Border{Height=1,Margin=new Thickness(1,4,1,4),Background=Paint("#22FFFFFF")});
  var list=Child(body,new ScrollViewer{MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false});
  var rows=new StackPanel();list.Content=rows;
  var deviceRows=new StackPanel();
  var note=Single(body,"",12);note.Visibility=Visibility.Collapsed;
  Action<string> message=text=>{note.Text=text;note.ToolTip=text;note.Visibility=V(text!="");};
  var fields=new Dictionary<string,Action<AuraAudio.Row>>();
  var levels=new Dictionary<string,ScaleTransform>();
  bool sync=false;Action load=null;
  string micId=null;
  Action<bool> updateMic=toggle=>{
   try{
    bool off=AuraAudio.Microphone(toggle,out micId);mic.Content=off?"\uEC54":"\uE720";
    mic.IsEnabled=true;mic.Foreground=off?Brushes.LightCoral:Brushes.White;
    HintButton(mic,off?"Включить микрофон":"Выключить микрофон");
   }catch{micId=null;mic.IsEnabled=false;mic.Content="\uEC54";mic.Foreground=Brushes.Gray;HintButton(mic,"Микрофон недоступен");}
  };
  Button expanded=null;
  Action<Button> showList=button=>{
   expanded=button;list.Content=button==null?rows:deviceRows;list.ScrollToTop();
   inputArrow.Text=button==input?"\uE70E":"\uE70D";
   outputArrow.Text=button==output?"\uE70E":"\uE70D";
   divider.Visibility=V(button!=null||rows.Children.Count>0);
  };
  Action<bool,bool> devices=null;
  devices=(capture,expand)=>{
   var selector=capture?input:output;
   var caption=capture?inputName:outputName;
   string kind=capture?"ввода":"вывода";
   if(expand){message("");deviceRows.Children.Clear();}
   AuraAudio.AudioDevice[] options;
   try{options=AuraAudio.Devices(capture);}
   catch{if(expand){showList(null);message("Не удалось получить устройства "+kind);}return;}
   var current=options.FirstOrDefault(x=>x.Current);
   caption.Text=current!=null?current.Name:options.Length==0?"Нет устройств":"Выбрать устройство";
   HintButton(selector,"Устройство "+kind+" · "+caption.Text);
   if(!expand)return;
   if(options.Length==0){showList(null);message("Нет доступных устройств "+kind);return;}
   foreach(var dev in options){
    var b=ActionButton(deviceRows,"",()=>{
     try{
      AuraAudio.ChooseDevice(dev.Id);
      showList(null);message("");
      if(capture)updateMic(false);
      else{AuraAudio.StopMeter();load();}
      devices(capture,false);
     }catch{message("Не удалось сменить устройство "+kind);}
    });
    b.Content=new TextBlock{Text=(dev.Current?"✓  ":"")+dev.Name,TextTrimming=TextTrimming.CharacterEllipsis};
    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;HintButton(b,dev.Name);b.FontSize=13;
    b.Padding=new Thickness(10,5,10,5);b.MinHeight=36;b.Margin=new Thickness(0,2,4,2);
    if(dev.Current)b.Background=Paint(Accent,.24);
   }
   showList(selector);
  };
  Action<bool> refreshMic=toggle=>{
   string previous=micId;updateMic(toggle);
   if(previous!=micId)devices(true,expanded==input);
  };
  mic.Click+=delegate{refreshMic(true);};
  input.Click+=delegate{if(expanded==input)showList(null);else devices(true,true);};
  output.Click+=delegate{if(expanded==output)showList(null);else devices(false,true);};
  load=()=>{
   fields.Clear();levels.Clear();rows.Children.Clear();main.Children.Clear();mixerImages.Clear();if(expanded==null)message("");
   try{
    var data=sample??AuraAudio.Open(AuraNative.ProcessFile);
    foreach(var r in data.OrderByDescending(x=>x.Key=="master").ThenByDescending(x=>x.Active).ThenBy(x=>x.Name)){
     string key=r.Key;bool master=key=="master",system=key=="system";
     var row=Child(master?main:rows,new DockPanel{Height=master?50:46,Margin=new Thickness(1,0,4,0)});
     var mute=Mini(row,"\uE767","Звук",()=>{
      try{
       if(sample==null)AuraAudio.Mute(key,!r.Muted);
       r.Muted=!r.Muted;
       fields[key](sample==null?AuraAudio.ReadLevel(key):r);
      }catch{load();}
     });
     DockPanel.SetDock(mute,Dock.Right);mute.Width=32;mute.Background=Brushes.Transparent;
     if(!master&&!system){
      Button route=null;
      route=Mini(row,"\uE7F6","Вывод и громкость · "+r.Name,()=>{
       OutputChoices(deviceRows,r,sample!=null,()=>{showList(null);message("");},message);
       showList(route);
      });
      route.Width=28;route.Background=Brushes.Transparent;route.Foreground=Paint("#CACEDB");DockPanel.SetDock(route,Dock.Right);
      var pick=Mini(row,"\uE9D9","Источник индикатора плеера",()=>{
       SelectMeterSource(r.Name);RefreshSong();if(settings!=null&&page==3)RefreshPage();load();
      });
      pick.Width=28;DockPanel.SetDock(pick,Dock.Right);
      bool selected=String.Equals(Profile.Get(C.studio,"App"),r.Name,StringComparison.OrdinalIgnoreCase);
      pick.Background=selected?Paint(Accent,.23):Brushes.Transparent;
      pick.Foreground=selected?Paint(Accent):Paint("#A7ADBC");
      if(selected)HintButton(pick,"Вернуть весь звук в индикатор");
     }
     var icon=Child(row,new Grid{Width=24,Height=24,Margin=new Thickness(1,0,9,0)});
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
     var percentage=Single(header,"",12,true);percentage.MinWidth=36;percentage.TextAlignment=TextAlignment.Right;
     DockPanel.SetDock(percentage,Dock.Right);
     if(!master){
      var scale=new ScaleTransform(0,1);levels[key]=scale;
      var track=Child(header,new Border{Width=39,Height=4,Background=Paint("#26FFFFFF"),CornerRadius=new CornerRadius(2),
       Margin=new Thickness(6,0,3,0),VerticalAlignment=VerticalAlignment.Center,ToolTip="Уровень сигнала · "+r.Name});
      DockPanel.SetDock(track,Dock.Right);
      track.Child=new Border{Background=Paint("#76DFBB"),CornerRadius=track.CornerRadius,RenderTransform=scale};
     }
     var name=Single(header,r.Name,master?14:13,master);name.ToolTip=r.Name;
     var slider=MediaSlider(stack,host,r.Name,100);slider.IsSnapToTickEnabled=true;slider.TickFrequency=1;
     var percentColor=Paint(Accent);
     fields[key]=val=>{
      if(slider.IsMouseCaptureWithin||val==null)return;
      r.Muted=val.Muted;r.Percent=val.Percent;sync=true;
      try{slider.Value=val.Percent;}finally{sync=false;}
      percentage.Text=val.Percent+"%";
      mute.Content=r.Muted?"\uE74F":val.Percent<35?"\uE993":"\uE767";
      mute.Foreground=r.Muted?Brushes.LightCoral:Brushes.White;
      HintButton(mute,(r.Muted?"Включить звук · ":"Отключить звук · ")+r.Name);
      slider.Opacity=r.Muted?.5:1;percentage.Foreground=r.Muted?Brushes.LightCoral:percentColor;
     };
     fields[key](r);
     slider.ValueChanged+=delegate{if(!sync)try{
      int level=(int)Math.Round(slider.Value);
      if(sample==null){AuraAudio.SetLevel(key,level);RememberMixerLevel(r.Identity,level);}
      r.Percent=level;percentage.Text=level+"%";
     }catch{message("Устройство недоступно");}};
    }
    divider.Visibility=V(list.Content==deviceRows||rows.Children.Count>0);
   }catch{message("Устройство вывода недоступно");}
  };
  load();if(sample!=null)return;
  updateMic(false);devices(true,false);devices(false,false);
  var meter=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,ui){
   Interval=TimeSpan.FromMilliseconds(66)};
  meter.Tick+=delegate{
   if(card!=host||!host.IsVisible||expanded!=null)return;
   foreach(var entry in levels){
    var scale=entry.Value;
    double peak=AuraAudio.Peak(entry.Key);
    scale.ScaleX=peak<.001&&scale.ScaleX<.01?0:Math.Max(peak,scale.ScaleX*.68);
   }
  };
  host.Closed+=delegate{meter.Stop();};if(!C.On("Economy",false))meter.Start();
  int tickNumber=0;Action tick=null;tick=()=>{
   if(card!=host)return;
   if(!body.IsMouseCaptureWithin)try{
    if(++tickNumber%5==0){
     refreshMic(false);
     if(AuraAudio.OutputChanged()){devices(false,expanded==output);load();}
     else if(AuraAudio.SessionsChanged())load();
    }
    foreach(var pair in fields)pair.Value(AuraAudio.ReadLevel(pair.Key));
   }catch{load();}
   Defer("Микшер",550,tick,true);
  };
  Defer("Микшер",550,tick,true);
 }
}
