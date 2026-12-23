using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Map=System.Collections.Generic.Dictionary<string,object>;
internal sealed partial class Aura {
 Manager player;
 Session session;
 string track="",artist="",mediaId="";
 bool playing,seeking,starting;
 double position,length,rate,startTime;
 DateTime stamp;
 BitmapSource art;
 Brush gradient;
 int generation;
 static Task<T> Await<T>(IAsyncOperation<T> operation){
  var done=new TaskCompletionSource<T>();
  operation.Completed=(op,status)=>{
   try{if(status==AsyncStatus.Canceled)done.TrySetCanceled();else done.TrySetResult(op.GetResults());}
   catch(Exception ex){done.TrySetException(ex);}
  };
  return done.Task;
 }
 async void StartMedia(){
  if(ending||starting)return;
  if(!bars.Any(b=>C.Widget(b.primary,"PlayerCapsule"))&&!C.Rule("Info")){StopMedia();RefreshSong();return;}
  if(player!=null){Connect();return;}
  starting=true;
  try{
   var result=await Await(Manager.RequestAsync());if(ending)return;
   player=result;player.CurrentSessionChanged+=SessionChanged;Connect();
  }catch(Exception e){Log(e);Defer("Сеанс",60000,StartMedia);}
  finally{starting=false;}
 }
 void SessionChanged(Manager sender,CurrentSessionChangedEventArgs args){Post(Connect);}
 void TrackChanged(Session sender,MediaPropertiesChangedEventArgs args){Post(()=>Defer("Метаданные",60,ReadSong,true));}
 void StateChanged(Session sender,PlaybackInfoChangedEventArgs args){Post(Playback);}
 void TimeChanged(Session sender,TimelinePropertiesChangedEventArgs args){Post(Timeline);}
 void ReleaseSession(){
  generation++;mediaId="";track="";artist="";playing=false;length=0;art=null;gradient=null;
  var old=session;session=null;
  if(old!=null)try{old.MediaPropertiesChanged-=TrackChanged;old.PlaybackInfoChanged-=StateChanged;old.TimelinePropertiesChanged-=TimeChanged;}catch{}
 }
 void StopMedia(){
  ReleaseSession();if(player!=null)try{player.CurrentSessionChanged-=SessionChanged;}catch{}player=null;AuraAudio.StopMeter();
  if(frames!=null)frames.Stop();
 }
 void Connect(){
  if(ending||player==null)return;
  try{
   var next=player.GetCurrentSession();
   if(session!=next){
    ReleaseSession();session=next;
    if(next!=null){next.MediaPropertiesChanged+=TrackChanged;next.PlaybackInfoChanged+=StateChanged;next.TimelinePropertiesChanged+=TimeChanged;}
   }
   Playback();ReadSong();
  }catch(Exception ex){Log(ex);StopMedia();Defer("Сеанс",12000,StartMedia);}
 }
 void Playback(){
  try{
   var info=session==null?null:session.GetPlaybackInfo();
   playing=info!=null&&info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   seeking=info!=null&&info.Controls.IsPlaybackPositionEnabled;
   rate=info!=null&&info.PlaybackRate.HasValue?info.PlaybackRate.Value:1;
   Timeline();RefreshSong();
  }catch{Defer("Сеанс",1000,Connect);}
 }
 void Timeline(){
  length=0;
  if(session!=null)try{
   var timeline=session.GetTimelineProperties();
   position=timeline.Position.TotalSeconds;startTime=timeline.StartTime.TotalSeconds;
   length=(timeline.EndTime-timeline.StartTime).TotalSeconds;
   stamp=timeline.LastUpdatedTime.UtcDateTime;
   if(stamp<DateTime.UtcNow.AddDays(-1)||stamp>DateTime.UtcNow)stamp=DateTime.UtcNow;
  }catch{}
  Progress();if(syncCaptions!=null)syncCaptions();
 }
 double Fraction(){return Profile.Fraction(position+(playing?(DateTime.UtcNow-stamp).TotalSeconds*rate:0),startTime,startTime+length);}
 void Progress(){
  bool update=false;
  foreach(var b in bars){
   // Keep the same layout on every display even when no frames are needed.
   bool show=session!=null&&length>0&&C.Rule("Progress",true);
   bool compact=b.Find<StackPanel>("BarDetails").Visibility!=Visibility.Visible;
   b.Show("TrackLine",show&&!compact);b.Show("CompactLine",show&&compact);
   if(show&&b.VisiblePlayer){
    var fill=b.Find<Border>(compact?"CompactFill":"TrackFill");
    var scale=fill.RenderTransform as ScaleTransform;
    if(scale==null||scale.IsFrozen)fill.RenderTransform=scale=new ScaleTransform();
    scale.ScaleX=Fraction();update=true;
    b.Find<Grid>(compact?"CompactLine":"TrackLine").Cursor=seeking?System.Windows.Input.Cursors.Hand:System.Windows.Input.Cursors.Arrow;
   }
  }
  if(playerTime!=null){playerTime();update|=length>0;}
  if(update&&playing)Defer("Позиция",C.On("Economy",false)?1000:330,Progress);
 }
 async void Transport(string cmd,double fraction=0){
  if(session==null)return;
  try{
   if(cmd=="play"){
    var controls=session.GetPlaybackInfo().Controls;
    if(controls.IsPlayPauseToggleEnabled)await Await(session.TryTogglePlayPauseAsync());
    else if(playing&&controls.IsPauseEnabled)await Await(session.TryPauseAsync());
    else if(!playing&&controls.IsPlayEnabled)await Await(session.TryPlayAsync());
   }
   if(cmd=="back")await Await(session.TrySkipPreviousAsync());
   if(cmd=="next")await Await(session.TrySkipNextAsync());
   if(cmd=="seek"&&seeking&&length>0)await Await(session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(startTime+length*Math.Max(0,Math.Min(1,fraction))).Ticks));
   if(!ending)Defer("Плеер",160,Playback,true);
  }catch(Exception e){Log(e);}
 }
 static BitmapSource Decode(byte[] bytes,int width){
  var pic=new BitmapImage();
  using(var s=new MemoryStream(bytes)){pic.BeginInit();pic.CacheOption=BitmapCacheOption.OnLoad;pic.DecodePixelWidth=width;pic.StreamSource=s;pic.EndInit();pic.Freeze();}
  return pic;
 }
 static Brush Gradient(BitmapSource source){
  var pixels=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
  var rgb=new byte[4];int r=0,g=0,b=0;
  for(int x=0;x<5;x++)for(int y=0;y<5;y++){
   pixels.CopyPixels(new Int32Rect(x*pixels.PixelWidth/5,y*pixels.PixelHeight/5,1,1),rgb,4,0);r+=rgb[2];g+=rgb[1];b+=rgb[0];
  }
  var first=Color.FromRgb((byte)(20+r/90),(byte)(20+g/90),(byte)(25+b/90));
  var brush=new LinearGradientBrush(first,Color.FromRgb(28,30,40),0);brush.Freeze();return brush;
 }
 async void ReadSong(){
  int token=++generation;var source=session;
  if(source==null){RefreshSong();return;}
  try{
   var data=await Await(source.TryGetMediaPropertiesAsync());
   if(token!=generation||ending)return;
   track=data.Title??"";artist=string.IsNullOrEmpty(data.Artist)?data.AlbumArtist??"":data.Artist;
   string id=track+"|"+artist+"|"+data.AlbumTitle;
   if(mediaId!=id){mediaId=id;art=null;gradient=null;RefreshSong();}
   if(art!=null)return;
   byte[] bytes=null;
   if(data.Thumbnail!=null)try{
    using(var stream=await Await(data.Thumbnail.OpenReadAsync())){
     if(stream.Size>0&&stream.Size<=8388608)
     using(var reader=new DataReader(stream.GetInputStreamAt(0))){
      uint n=await Await(reader.LoadAsync((uint)stream.Size));bytes=new byte[n];reader.ReadBytes(bytes);
     }
    }
   }catch{}
   if(bytes==null&&token==generation&&!game&&p.On("AutoArt",false)&&C.On("AutoArt",false)&&track.Length>0&&artist.Length>0)bytes=await FindArt(track,artist);
   if(bytes==null||token!=generation||ending)return;
   var image=await Task.Run(()=>Decode(bytes,136));if(token!=generation||ending)return;
   art=image;gradient=Gradient(image);RefreshSong();
  }catch(Exception ex){Log(ex);}
 }
 void RefreshSong(){if(syncCaptions!=null)syncCaptions();foreach(var b in bars)b.Music();if(playerCard!=null)playerCard();Progress();Meter();ClockInfo();}
 DispatcherTimer frames;
 readonly double[] bands=new double[5];
 bool MeterEnabled{get{return C.On("AudioMeter",false)&&!C.On("Economy",false);}}
 void Meter(){
  bool on=!ending&&playing&&MeterEnabled&&bars.Any(b=>b.VisiblePlayer);
  if(!on){if(frames!=null&&frames.IsEnabled){frames.Stop();AuraAudio.StopMeter();Array.Clear(bands,0,5);}return;}
  AuraAudio.MeterApp(Profile.Get(C.studio,"App"));
  if(frames==null){
   frames=new DispatcherTimer(DispatcherPriority.Background,ui){Interval=TimeSpan.FromMilliseconds(30)};
   frames.Tick+=delegate{
    bool ok=AuraAudio.ReadBands(bands);
    var interval=TimeSpan.FromMilliseconds(ok?30:750);
    if(frames.Interval!=interval)frames.Interval=interval;
    foreach(var bar in bars)if(bar.VisiblePlayer)bar.Bands(bands);
   };
  }
  if(!frames.IsEnabled){frames.Interval=TimeSpan.FromMilliseconds(30);frames.Start();}
 }
 Action playerCard,playerTime;
 Button TransportButton(StackPanel row,string label,string command,string shape,bool primary=false){
  var b=ActionButton(row,"",()=>Transport(command));
  b.Style=(Style)card.FindResource("RoundTransport");
  b.Height=b.Width=primary?48:36;
  b.Background=primary?Paint("#FAF9FF"):Paint("#18FFFFFF");
  b.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(shape),Fill=primary?Paint("#141523"):Brushes.White};
  HintButton(b,label);
  return b;
 }
 int PlayerVolume(int desired){
  try{return session==null?-1:AuraAudio.MediaVolume(session.SourceAppUserModelId,desired);}
  catch(Exception ex){Log(ex);return -1;}
 }
 void VolumeCard(FrameworkElement target){
  var list=Card(target,"Громкость плеера",260,()=>Settings(3));if(list==null)return;
  var text=Single(list,"",13);text.Margin=new Thickness(2,4,2,6);
  var slider=MediaSlider(list,card,"Громкость плеера",100);
  int now=PlayerVolume(-1);
  slider.IsEnabled=now>=0;slider.Value=Math.Max(0,now);
  text.Text=now<0?"Не удалось найти звук этого плеера":now+"%";
  slider.ValueChanged+=delegate{int set=PlayerVolume((int)Math.Round(slider.Value));if(set>=0)text.Text=set+"%";};
 }
 void Player(FrameworkElement target){
  var list=Card(target,"Плеер",342,()=>Settings(3));if(list==null)return;
  var host=card;
  var top=Child(list,new Grid{Margin=new Thickness(1,4,1,0)});
  top.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(104)});
  top.ColumnDefinitions.Add(new ColumnDefinition());
  var sleeve=Child(top,new Border{Height=104,Width=104,CornerRadius=new CornerRadius(14)});
  var note=new TextBlock{Text="\uEC4F",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=38,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Paint(Accent)};
  sleeve.Child=note;
  var details=Child(top,new StackPanel{Margin=new Thickness(15,0,3,0),VerticalAlignment=VerticalAlignment.Center});
  Grid.SetColumn(details,1);
  var status=Single(details,"",11,true);status.Foreground=Paint(Accent);status.Margin=new Thickness(0,0,0,5);
  var name=Single(details,"",17,true);
  name.TextWrapping=TextWrapping.Wrap;name.LineHeight=21;name.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;name.MaxHeight=42;
  var by=Single(details,"",13);by.Margin=new Thickness(0,4,0,0);by.Opacity=.76;
  var timeline=Child(list,new StackPanel{Margin=new Thickness(2,10,2,0)});
  var slider=MediaSlider(timeline,host,"Позиция воспроизведения",1000);slider.SmallChange=10;slider.LargeChange=100;
  var labels=Child(timeline,new DockPanel());
  var total=Single(labels,"",11);DockPanel.SetDock(total,Dock.Right);
  var at=Single(labels,"",11);labels.Opacity=.78;
  var transportRow=Child(list,new Grid{Margin=new Thickness(0,8,0,3)});
  var controls=Child(transportRow,new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center});
  var cc=Child(transportRow,new Button{Content="CC"});
  cc.HorizontalAlignment=HorizontalAlignment.Right;cc.Width=40;cc.Height=32;cc.Padding=new Thickness(2);
  cc.FontWeight=FontWeights.SemiBold;cc.FontSize=13;
  BindCaptions(host,list,cc);
  var prev=TransportButton(controls,"Предыдущий трек","back","M0,0 H2 V14 H0 Z M3,7 L14,0 V14 Z");
  const string triangle="M1,0 L16,9 L1,18 Z",pause="M0,0 H5 V18 H0 Z M10,0 H15 V18 H10 Z";
  var play=TransportButton(controls,"Воспроизвести","play",triangle,true);
  var next=TransportButton(controls,"Следующий трек","next","M12,0 H14 V14 H12 Z M11,7 L0,0 V14 Z");
  var loudness=Child(list,new StackPanel{Margin=new Thickness(2,4,2,4)});
  var loudnessText=Single(loudness,"Громкость плеера",11);loudnessText.Opacity=.78;
  var loudnessSlider=MediaSlider(loudness,host,"Громкость плеера",100);
  int volumeNow=PlayerVolume(-1);
  loudness.Visibility=V(volumeNow>=0);loudnessSlider.Value=Math.Max(0,volumeNow);
  string volumeSource=session==null?null:session.SourceAppUserModelId;
  loudnessSlider.ValueChanged+=delegate{PlayerVolume((int)Math.Round(loudnessSlider.Value));};
  var links=Child(list,new StackPanel());
  string linked=null;BitmapSource previous=null;bool dragging=false;string dragId=null;
  Action seek=()=>{if(host==card&&dragId==mediaId&&seeking&&length>0)Transport("seek",slider.Value/slider.Maximum);};
  // Slider handles track presses in its class handler before instance events.
  slider.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent,new System.Windows.Input.MouseButtonEventHandler((sender,e)=>{
   if(e.Handled&&slider.IsMoveToPointEnabled){dragId=mediaId;seek();}
  }),true);
  slider.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((sender,e)=>{
   dragging=true;dragId=mediaId;
  }),true);
  slider.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((sender,e)=>{
   if(!dragging)return;
   dragging=false;if(!e.Canceled)seek();
  }),true);
  slider.KeyUp+=(sender,e)=>{
   if(e.Key==System.Windows.Input.Key.Left||e.Key==System.Windows.Input.Key.Right||e.Key==System.Windows.Input.Key.Up||
      e.Key==System.Windows.Input.Key.Down||e.Key==System.Windows.Input.Key.Home||e.Key==System.Windows.Input.Key.End||
      e.Key==System.Windows.Input.Key.PageUp||e.Key==System.Windows.Input.Key.PageDown){dragId=mediaId;seek();}
  };
  slider.ValueChanged+=delegate{if(dragging)at.Text=Profile.DurationText(length*slider.Value/slider.Maximum);};
  playerTime=()=>{
   if(host!=card)return;
   timeline.Visibility=V(length>0);
   slider.IsEnabled=seeking&&length>0;
   if(length<=0||dragging||slider.IsMouseCaptureWithin)return;
   double fraction=Fraction();slider.Value=fraction*slider.Maximum;
   at.Text=Profile.DurationText(fraction*length);total.Text=Profile.DurationText(length);
  };
  playerCard=()=>{
   if(host!=card)return;
   bool loaded=session!=null||(checking&&track.Length>0);
   // Another player took over: show its volume without writing the old value to it.
   string source=session==null?null:session.SourceAppUserModelId;
   if(source!=volumeSource){
    volumeSource=source;int level=PlayerVolume(-1);
    loudness.Visibility=V(level>=0);if(level>=0)loudnessSlider.Value=level;
   }
   status.Text=!loaded?"НЕТ ВОСПРОИЗВЕДЕНИЯ":playing?"СЕЙЧАС ИГРАЕТ":"ПАУЗА";
   name.Text=track!=""?track:loaded?"Аудио":"Включи музыку";
   name.ToolTip=track;by.Text=loaded?artist:"В любом плеере Windows";by.ToolTip=by.Text;
   by.Visibility=V(!String.IsNullOrWhiteSpace(by.Text));
   if(previous!=art||sleeve.Background==null){
    previous=art;
    sleeve.Background=art==null?(Brush)Paint(Accent,.14):new ImageBrush(art){Stretch=Stretch.UniformToFill};
    note.Visibility=V(art==null);
    var wash=gradient as LinearGradientBrush;
    Color tint=wash!=null&&C.On("CoverColor")?wash.GradientStops[0].Color:((SolidColorBrush)Paint(Accent)).Color;
    var baseColor=((SolidColorBrush)Paint(Surface)).Color;
    if(wash==null||!C.On("CoverColor"))tint=Color.FromRgb((byte)((tint.R+baseColor.R*4)/5),(byte)((tint.G+baseColor.G*4)/5),(byte)((tint.B+baseColor.B*4)/5));
    host.Background=new LinearGradientBrush(tint,baseColor,new Point(0,0),new Point(.75,.85));
   }
   var symbol=(System.Windows.Shapes.Path)play.Content;symbol.Data=Geometry.Parse(playing?pause:triangle);
   symbol.Margin=playing?new Thickness(0):new Thickness(3,0,0,0);
   HintButton(play,playing?"Пауза":"Воспроизвести");
   transportRow.Visibility=V(loaded);
   if(session!=null)try{
    var supported=session.GetPlaybackInfo().Controls;
    prev.IsEnabled=supported.IsPreviousEnabled;next.IsEnabled=supported.IsNextEnabled;
    play.IsEnabled=supported.IsPlayPauseToggleEnabled||(playing?supported.IsPauseEnabled:supported.IsPlayEnabled);
   }catch{prev.IsEnabled=next.IsEnabled=play.IsEnabled=false;}
   string key=art==null&&track!=""?mediaId:"";
   if(linked!=key){links.Children.Clear();linked=key;if(key!="")CoverLink(links);}
  };
  host.Closed+=delegate{playerCard=null;playerTime=null;};
  playerCard();Progress();
 }
 sealed partial class Bar {
  internal bool VisiblePlayer{get{return !closed&&!hidden&&!tucked&&E("PlayerCapsule").Visibility==Visibility.Visible;}}
  static Geometry PlayShape(bool pause){
   var g=Geometry.Parse(pause?"M1,0 H5 V14 H1 Z M9,0 H13 V14 H9 Z":"M1,0 L12,7 L1,14 Z");g.Freeze();return g;
  }
  static readonly Geometry pauseShape=PlayShape(true),playShape=PlayShape(false);
  internal void Music(){
   bool song=a.session!=null;
   Show("PlayerCapsule",c.PlayerVisible(primary,song));
   int mode=c.Rule("Music")&&a.playing?0:c.N("PlayerMode",0,0,2);
   var pic=Find<Image>("BarPicture");
   if(pic.Source!=a.art&&a.art!=null&&a.Effects&&SystemParameters.ClientAreaAnimation)pic.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(210)){FillBehavior=FillBehavior.Stop});
   pic.Source=a.art;Show("BarPicture",a.art!=null);Show("BarNote",a.art==null);
   Find<Border>("PlayerCapsule").Background=c.On("CoverColor")&&a.gradient!=null?a.gradient:Paint("#24FFFFFF");
   Txt("BarTitle").Text=a.track;Txt("BarArtist").Text=a.artist;
   int size=mode==1?92:w.ActualWidth<1150?99:128;
   E("BarDetails").Width=size;E("Media").Width=song&&mode!=2?size+44:34;
   HintButton(Btn("BarVolume"),"Громкость плеера");
   Show("BarDetails",song&&mode!=2);Show("BarArtist",mode==0&&!String.IsNullOrWhiteSpace(a.artist));
   foreach(string id in new[]{"BarBack","BarNext","BarPlay","BarVolume"})Show(id,song);
   Show("LevelBars",song&&a.MeterEnabled&&a.playing);
   HintButton(Btn("BarPlay"),a.playing?"Пауза":"Воспроизвести");
   Find<System.Windows.Shapes.Path>("PlaySymbol").Data=a.playing?pauseShape:playShape;
   Fit();
  }
  internal void Bands(double[] levels){
   int style=Profile.Number(c.studio,"Visual",0,0,2);
   var bars=Find<Panel>("LevelBars").Children;
   for(int i=0;i<5;i++){
    var elt=(FrameworkElement)bars[i];double v=levels[i];
    if(style==1)v=(2*v+levels[Math.Max(0,i-1)]+levels[Math.Min(4,i+1)])/4;
    var tr=elt.RenderTransform as ScaleTransform;
    if(tr==null||tr.IsFrozen){elt.Height=24;elt.RenderTransformOrigin=new Point(.5,.5);elt.RenderTransform=tr=new ScaleTransform();}
    tr.ScaleY=style==2?.125:.125+.875*v;tr.CenterY=style==2?-12*v:0;elt.Opacity=style==2?.32+.68*v:1;
   }
  }
 }
}
