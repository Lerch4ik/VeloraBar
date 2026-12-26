using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

internal sealed partial class Aura {
 void CheckMediaControls(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Плеер · "+name);};
  var slider=new Slider{Minimum=0,Maximum=100};
  string source="one",writtenTo=null;
  int level=17,shown=-1,writes=0;
  Action read=BindPlayerLevel(slider,()=>source,(id,desired)=>{
   if(desired>=0){writtenTo=id;writes++;level=desired;}
   return level;
  },v=>shown=v);
  read();check(shown==17&&slider.Value==17&&writes==0,"начальная синхронизация");
  source="two";level=94;read();
  check(writes==0&&slider.Value==94&&shown==94,"смена источника без записи и включения звука");
  level=41;read();check(writes==0&&slider.Value==41,"внешнее изменение громкости");
  slider.Value=85;check(writes==1&&level==85&&shown==85&&writtenTo=="two","действие пользователя");
  source="three";level=63;slider.Value=86;
  check(writes==1&&slider.Value==63&&shown==63,"смена приложения между событиями");
  level=-1;read();check(!slider.IsEnabled&&shown<0,"нет аудиосеанса");
  level=99;read();check(slider.IsEnabled&&slider.Value==99&&writes==1,"поздний запуск сеанса");
  slider.Value=100;check(level==100&&writes==2&&writtenTo=="three","максимум");
  source=null;read();check(!slider.IsEnabled&&shown<0&&writes==2,"закрытие приложения");

  check(AuraAudio.MediaProcess(@"C:\Tools\Media.exe","media")&&
        AuraAudio.MediaProcess("SpotifyAB.SpotifyMusic_123!Spotify","Spotify")&&
        AuraAudio.MediaProcess("Microsoft.ZuneMusic_123!App","Microsoft.Media.Player","Microsoft.ZuneMusic_123!App")&&
        !AuraAudio.MediaProcess("Microsoft.ZuneMusic_123!App","app")&&
        !AuraAudio.MediaProcess("SpotifyAB.SpotifyMusic_123!Spotify","Spotify","Other_123!Spotify"),"привязка по идентификатору Windows");
  check(PlayCommand(true,true,false,false)=="toggle"&&PlayCommand(true,false,true,true)=="pause"&&
   PlayCommand(false,false,true,false)=="play"&&PlayCommand(false,false,false,true)=="","раздельные команды плеера");
  string metadata="[{\"duration\":\"invalid\"},{\"trackName\":\"X\",\"artistName\":\"Y\",\"duration\":\"12.5\",\"syncedLyrics\":\"[00:02.30]Test\"}]";
  check(Lyrics.MatchSong(metadata,"X","Y",12.5).Single().Time==2300,"обработка неверной строки результатов");

  var test=new Aura{demo=true,checking=true,p=new Profile("{}")};
  test.draft=test.p.Copy();test.draft.options["ClockSeconds"]=true;
  test.SelectMeterSource("Player");
  check(Profile.Get(test.p.studio,"App")=="Player"&&test.p.On("AudioMeter",false)&&test.draft.On("AudioMeter",false)
    &&Profile.Get(test.draft.studio,"App")=="Player"&&!test.p.On("ClockSeconds",false),"выбор из микшера при открытых настройках");
  test.draft=null;test.SelectMeterSource("player");
  check(Profile.Get(test.p.studio,"App")=="","возврат к системному индикатору");

  // Exercise the real inline caption controls using local, synthetic data.
  test.card=new System.Windows.Window();
  var panel=new StackPanel();var cc=new Button();
  test.track="X";test.artist="Y";test.length=100;test.position=3;
  test.lyricCache[LyricKey(test.track,test.artist,test.length)]=Lyrics.Parse("[00:01.00]A\n[00:03.10]B");
  test.BindCaptions(test.card,panel,cc);
  cc.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
  var line=Inspect<TextBlock>(panel).Single(t=>Equals(t.ToolTip,"A"));
  var earlier=Inspect<Button>(panel).Single(b=>Equals(b.ToolTip,"Показать на 0,25 с раньше"));
  earlier.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
  check(line.Text=="B","смещение субтитров");
  test.position=1.5;test.syncCaptions();
  check(line.Text=="A","перемотка субтитров назад");
  cc.RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
  check(test.syncCaptions==null,"скрытие субтитров");
  test.card.Close();test.card=null;

  // Test all filters with generated sensor samples. Nothing is sent to any audio device.
  int[] hz={50,250,900,2600,9000};
  var buffer=new float[9600];var bands=new double[5];
  for(int n=0;n<hz.Length;n++){
   for(int i=0;i<buffer.Length/2;i++){
    buffer[i*2]=(float)(.1*Math.Sin(2*Math.PI*hz[n]*i/48000));
    buffer[i*2+1]=-buffer[i*2];
   }
   var filter=new AuraAudio.Bands(48000,2);
   filter.Measure(buffer,buffer.Length/2,bands);
   check(bands[n]>0&&bands[n]==bands.Max()&&bands.All(v=>v>=0&&v<=1),"полоса "+n);
   Array.Clear(buffer,0,buffer.Length);
   filter.Measure(buffer,buffer.Length/2,bands);
   filter.Measure(buffer,buffer.Length/2,bands);
   check(bands.All(v=>v==0),"тишина "+n);
  }
  Console.WriteLine("PASS: media slider sync, source changes, packaged apps, mixer settings and five stereo meter bands");
 }
}
