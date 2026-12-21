using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading;

internal sealed partial class Aura {
 Window captions;
 Action syncCaptions;
 readonly Dictionary<string,Lyrics.Line[]> lyricCache=new Dictionary<string,Lyrics.Line[]>();
 static string LyricKey(string title,string singer,double duration){
  return title+"\n"+singer+"\n"+Math.Round(duration);
 }
 void ToggleCaptions(Window host){
  if(captions!=null){captions.Close();return;}
  var area=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(host).Handle).WorkingArea;
  double dpi=PresentationSource.FromVisual(host).CompositionTarget.TransformToDevice.M11;
  var w=captions=Frame("Субтитры трека",Math.Min(530,area.Width/dpi-20));
  w.ShowActivated=false;w.Opacity=.96;
  var body=new StackPanel{Margin=new Thickness(16,10,16,12)};w.Content=body;
  var head=Child(body,new DockPanel());
  var close=Mini(head,"\uE8BB","Закрыть субтитры",w.Close);close.Width=28;DockPanel.SetDock(close,Dock.Right);
  var title=Single(head,"",12,true);title.Opacity=.8;title.TextTrimming=TextTrimming.CharacterEllipsis;
  var current=Label(body,"",20,true);
  current.Height=78;current.TextAlignment=TextAlignment.Center;current.TextTrimming=TextTrimming.CharacterEllipsis;
  current.LineHeight=25;current.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
  var after=Single(body,"",14);after.TextAlignment=TextAlignment.Center;after.Opacity=.62;after.Height=22;
  var foot=Child(body,new DockPanel{Margin=new Thickness(0,8,0,0)});
  var shift=Child(foot,new StackPanel{Orientation=Orientation.Horizontal});DockPanel.SetDock(shift,Dock.Right);
  var source=Single(foot,"Текст · LRCLIB",12);source.Foreground=Paint(Accent);
  string key=null;int delay=0,shown=-2;
  Lyrics.Line[] lines=null;
  CancellationTokenSource request=null;
  var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  Action tick=()=>{
   clock.Stop();
   if(w!=captions||lines==null||lines.Length==0)return;
   double ms=Fraction()*length*1000-delay;
   int i=Lyrics.Current(lines,ms);
   if(i!=shown){
    shown=i;
    current.Text=i<0||lines[i].Text==""?"♪":lines[i].Text;
    current.ToolTip=current.Text;
    after.Text=i+1<lines.Length?lines[i+1].Text:"";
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
  var retry=ActionButton(foot,"Повторить",()=>{key=null;syncCaptions();});
  retry.Height=26;retry.Padding=new Thickness(8,0,8,0);retry.HorizontalAlignment=HorizontalAlignment.Right;
  Action cancel=()=>{if(request!=null){request.Cancel();request.Dispose();request=null;}};
  syncCaptions=async ()=>{
   if(w!=captions||ending)return;
   string id=LyricKey(track,artist,length);
   if(id==key){tick();return;}
   key=id;cancel();clock.Stop();lines=null;shown=-2;adjust(0);
   title.Text=track.Length==0?"Субтитры":track+"  ·  "+artist;
   current.ToolTip=null;after.Text="";shift.Visibility=retry.Visibility=Visibility.Collapsed;
   if(track.Length==0||artist.Length==0||track.Length+artist.Length>500){current.Text="Нужны название трека и исполнитель";return;}
   if(length<=0){current.Text="Плеер не передаёт время трека";return;}
   if(!lyricCache.TryGetValue(id,out lines)){
    current.Text="Ищу текст с таймкодами…";
    if(checking)return;
    var active=request=new CancellationTokenSource();
    try{
     var result=await Lyrics.Load(track,artist,length,active.Token);
     if(active!=request||captions!=w||ending)return;
     lines=result;
     if(lines.Length>0){
      if(lyricCache.Count>=12)lyricCache.Clear();
      lyricCache[id]=lines;
     }
    }catch(Exception){
     if(active==request&&captions==w&&!ending){current.Text="Не удалось подключиться к LRCLIB";retry.Visibility=Visibility.Visible;}
     return;
    }
   }
   if(lines.Length==0){current.Text="Для этой версии нет текста с таймкодами";retry.Visibility=Visibility.Visible;return;}
   shift.Visibility=Visibility.Visible;tick();
  };
  w.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed)w.DragMove();};
  w.Closed+=delegate{clock.Stop();cancel();captions=null;syncCaptions=null;};
  w.Left=(area.Left+area.Width/2)/dpi-w.Width/2;w.Top=(area.Bottom-12)/dpi-240;
  w.Show();w.UpdateLayout();
  int width=(int)Math.Ceiling(w.ActualWidth*dpi),height=(int)Math.Ceiling(w.ActualHeight*dpi);
  AuraDesk.Place(new WindowInteropHelper(w).Handle,area.Left+(area.Width-width)/2,Math.Max(area.Top,area.Bottom-height-(int)(64*dpi)),width,height);
  syncCaptions();
 }
}
