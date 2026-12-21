using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;

internal sealed partial class Aura {
 Action syncCaptions;
 readonly Dictionary<string,Lyrics.Line[]> lyricCache=new Dictionary<string,Lyrics.Line[]>();
 static string LyricKey(string title,string singer,double duration){
  return title+"\n"+singer+"\n"+Math.Round(duration);
 }
 void BindCaptions(Window host,Panel list,Button cc){
  var section=Child(list,new Border{Visibility=Visibility.Collapsed,Margin=new Thickness(1,8,1,1),
   Background=Paint("#15000000"),CornerRadius=new CornerRadius(14),Padding=new Thickness(12,9,12,8)});
  var body=new StackPanel();section.Child=body;
  var current=Label(body,"",17,true);
  current.Height=66;current.Margin=new Thickness(0);current.TextAlignment=TextAlignment.Center;
  current.TextTrimming=TextTrimming.CharacterEllipsis;
  current.LineHeight=22;current.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
  var after=Single(body,"",13);after.TextAlignment=TextAlignment.Center;after.Opacity=.68;
  after.TextWrapping=TextWrapping.Wrap;after.LineHeight=18;after.Height=36;
  after.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
  after.Margin=new Thickness(0,4,0,0);
  var foot=Child(body,new DockPanel{Margin=new Thickness(0,6,0,0),Height=32,LastChildFill=false});
  var shift=Child(foot,new StackPanel{Orientation=Orientation.Horizontal});DockPanel.SetDock(shift,Dock.Right);
  var source=Single(foot,"LRCLIB",11,true);source.Foreground=Paint(Accent);
  string key=null;int delay=0,shown=-2;
  Lyrics.Line[] lines=null;
  CancellationTokenSource request=null;
  var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  Action tick=()=>{
   clock.Stop();
   if(host!=card||lines==null||lines.Length==0)return;
   double ms=Fraction()*length*1000-delay;
   int i=Lyrics.Current(lines,ms);
   if(i!=shown){
    shown=i;
    current.Text=i<0||lines[i].Text==""?"♪":lines[i].Text;
    current.ToolTip=current.Text;
    after.Text=i+1<lines.Length?lines[i+1].Text:"";after.ToolTip=after.Text;
   }
   if(playing&&rate>0&&i+1<lines.Length){
    clock.Interval=TimeSpan.FromMilliseconds(Math.Max(10,Math.Min(30000,(lines[i+1].Time-ms)/rate+1)));
    clock.Start();
   }
  };
  clock.Tick+=delegate{tick();};
  var earlier=Mini(shift,"\uE738","Показать на 0,25 с раньше",()=>{});earlier.Width=28;
  var reset=ActionButton(shift,"0 с",()=>{});reset.Width=72;reset.Height=26;reset.Padding=new Thickness(1);reset.FontSize=12;
  reset.ToolTip="Сбросить сдвиг";
  var later=Mini(shift,"\uE710","Показать на 0,25 с позже",()=>{});later.Width=28;
  Action<int> adjust=value=>{
   delay=Math.Max(-15000,Math.Min(15000,value));
   reset.Content=(delay>0?"+":"")+(delay/1000.0).ToString("0.##")+" с";tick();
  };
  earlier.Click+=delegate{adjust(delay-250);};later.Click+=delegate{adjust(delay+250);};reset.Click+=delegate{adjust(0);};
  Action sync=null;
  var retry=ActionButton(foot,"Повторить",()=>{key=null;sync();});
  DockPanel.SetDock(retry,Dock.Right);
  retry.Height=26;retry.Padding=new Thickness(8,0,8,0);retry.HorizontalAlignment=HorizontalAlignment.Right;
  Action cancel=()=>{if(request!=null){request.Cancel();request.Dispose();request=null;}};
  sync=async ()=>{
   if(host!=card||ending)return;
   string id=LyricKey(track,artist,length);
   if(id==key){tick();return;}
   key=id;cancel();clock.Stop();lines=null;shown=-2;adjust(0);
   after.ToolTip=null;
   current.ToolTip=null;after.Text="";shift.Visibility=retry.Visibility=Visibility.Collapsed;
   if(track.Length==0||artist.Length==0||track.Length+artist.Length>500){current.Text="Нужны название трека и исполнитель";return;}
   if(length<=0){current.Text="Плеер не передаёт время трека";return;}
   if(!lyricCache.TryGetValue(id,out lines)){
    current.Text="Ищу текст с таймкодами…";
    if(checking)return;
    var active=request=new CancellationTokenSource();
    try{
     var result=await Lyrics.Load(track,artist,length,active.Token);
     if(active!=request||host!=card||ending)return;
     lines=result;
     if(lines.Length>0){
      if(lyricCache.Count>=12)lyricCache.Clear();
      lyricCache[id]=lines;
     }
    }catch(Exception){
     if(active==request&&host==card&&!ending){current.Text="Не удалось подключиться к LRCLIB";retry.Visibility=Visibility.Visible;}
     return;
    }
   }
   if(lines.Length==0){current.Text="Для этой версии нет текста с таймкодами";retry.Visibility=Visibility.Visible;return;}
   shift.Visibility=Visibility.Visible;tick();
  };
  var normal=cc.Background;
  const string hint="Показать субтитры · поиск по названию и исполнителю на LRCLIB";
  HintButton(cc,hint);
  Action collapse=()=>{
   clock.Stop();cancel();
   if(syncCaptions==sync)syncCaptions=null;
   section.Visibility=Visibility.Collapsed;
   cc.Background=normal;HintButton(cc,hint);
   if(lines==null)key=null;
  };
  cc.Click+=delegate{
   if(host!=card)return;
   if(section.Visibility==Visibility.Visible){collapse();return;}
   cc.Background=Paint(Accent,.34);HintButton(cc,"Скрыть субтитры");
   section.Visibility=Visibility.Visible;
   syncCaptions=sync;sync();
  };
  host.Closed+=delegate{collapse();};
 }
}
