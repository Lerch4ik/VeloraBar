using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 void CheckAgenda(Bar panel){
  Action<bool,string> check=(ok,message)=>{if(!ok)throw new InvalidDataException("Календарь · "+message);};
  byte[] previous=null;
  for(int tone=0;tone<TimerSound.Names.Length;tone++){
   var wave=TimerSound.Render(tone,100);
   var soft=TimerSound.Render(tone,35);
   var silent=TimerSound.Render(tone,0);
   int peak=0;
   for(int i=44;i<wave.Length;i+=2){
    int sample=BitConverter.ToInt16(wave,i);
    peak=Math.Max(peak,Math.Abs(sample));
    check(BitConverter.ToInt16(silent,i)==0&&Math.Abs(BitConverter.ToInt16(soft,i)-sample*.35)<2,"уровень сигнала");
   }
   check(peak>8000&&peak<24000&&BitConverter.ToInt32(wave,0)==0x46464952&&BitConverter.ToInt32(wave,40)==wave.Length-44&&
    wave.Length==44+22050*2*TimerSound.Milliseconds/1000&&BitConverter.ToInt16(wave,44)==0&&BitConverter.ToInt16(wave,wave.Length-2)==0&&
    (previous==null||!wave.SequenceEqual(previous)),"форма и уровень сигнала "+TimerSound.Names[tone]);
   previous=wave;
  }
  TimeSpan time;
  check(ParseAgendaTime("7:05",false,out time)&&time==TimeSpan.FromMinutes(425)&&
   ParseAgendaTime("01:30",true,out time)&&time==TimeSpan.FromSeconds(90)&&
   ParseAgendaTime("23:59:59",true,out time)&&time==TimeSpan.FromSeconds(86399)&&
   !ParseAgendaTime("24:00",false,out time)&&!ParseAgendaTime("00:00",true,out time)&&
   !ParseAgendaTime("01:67",true,out time),"разбор времени");
  var local=new DateTime(2026,1,7,10,30,0,DateTimeKind.Local);
  var now=local.ToUniversalTime();
  var state=new AgendaState{Duration=75};
  state.Resume(now);state.Pause(now.AddSeconds(12));
  check(state.Left(now.AddDays(1))==TimeSpan.FromSeconds(63).Ticks&&state.NextUtc()==DateTime.MaxValue,"пауза таймера");
  state.Resume(now.AddMinutes(2));
  check(state.Collect(now.AddSeconds(182),false).Count==0&&state.Collect(now.AddSeconds(183),false).Single().Title=="Время вышло"&&
   state.Collect(now.AddSeconds(184),false).Count==0,"окончание таймера один раз");
  check(state.TimerFinished&&state.Left(now.AddSeconds(184))==0,"завершённый таймер остаётся на нуле");
  var countdown=new AgendaState{Duration=90};
  countdown.Resume(now);
  check(!countdown.Collect(now.AddSeconds(45),true).Any()&&countdown.Left(now.AddSeconds(45))==TimeSpan.FromSeconds(45).Ticks&&
   !countdown.Collect(now.AddSeconds(89),false).Any(),"отсчёт при переключении в игру и обратно");
  check(!countdown.Pause(now.AddSeconds(90))&&!countdown.Collect(now.AddSeconds(90),true).Single().Missed,"пауза в момент окончания");
  countdown.Resume(now);
  check(countdown.NextUtc()==now.AddSeconds(90)&&!countdown.TimerFinished,"повтор на полную длительность");
  countdown.Silent=true;
  check(countdown.Collect(now.AddSeconds(90),true).Single().Missed,"явная тишина в игре");
  countdown.Silent=false;countdown.Resume(now);
  check(countdown.Collect(now.AddHours(1),true).Single().Missed,"без запоздалого сигнала после сна");
  countdown.ResetTimer();
  check(!countdown.TimerFinished&&countdown.NextUtc()==DateTime.MaxValue&&countdown.Left(now)==TimeSpan.FromSeconds(90).Ticks,"сброс по кнопке");
  var recurring=new AgendaItem{Title="Каждый день",Alarm=true,Daily=true,LocalTicks=local.Ticks};
  state.Items.Add(recurring);
  state.Items.Add(new AgendaItem{Title="Встреча",LocalTicks=local.AddMinutes(15).Ticks,Lead=15});
  state.Items.Add(new AgendaItem{Title="План",LocalTicks=local.Ticks,Lead=-1});
  state.Items.Add(new AgendaItem{Title="Разовый",LocalTicks=local.Ticks,Alarm=true});
  check(state.NextUtc()==now&&state.Collect(now.AddSeconds(-1),false).Count==0,"напоминание заранее");
  var entries=state.Collect(now,true);
  check(entries.Count==3&&entries.All(x=>x.Missed)&&state.Items.Count==3&&state.Collect(now,false).Count==0,
   "тишина, событие без сигнала и разовый будильник");
  check(state.Collect(now.AddDays(7).AddHours(1),false).Single().Missed&&recurring.Local==local.AddDays(8)&&
   state.NextUtc()==recurring.DueUtc,"возобновление после долгого сна");
  state.Silent=true;state.Resume(now);
  var file=Path.Combine(Path.GetTempPath(),"velora-agenda-"+Guid.NewGuid().ToString("N")+".json");
  try{
   File.WriteAllText(file,"{}");
   var defaults=AgendaState.Read(file);
   check(defaults.TimerVolume==35&&defaults.TimerTone==0,"громкость старого профиля");
   defaults.TimerVolume=170;defaults.TimerTone=-1;defaults.Write(file);
   var bounded=AgendaState.Read(file);
   check(bounded.TimerVolume==100&&bounded.TimerTone==0,"границы громкости и выбор звука");
   state.TimerVolume=24;state.TimerTone=2;
   state.Write(file);
   var loaded=AgendaState.Read(file);
   check(loaded.Items.Count==3&&loaded.History.Count==5&&loaded.Items.Single(x=>x.Alarm).Local==local.AddDays(8)&&
    loaded.TimerVolume==24&&loaded.TimerTone==2&&loaded.Silent&&loaded.TimerEnd==state.TimerEnd,"восстановление событий, сигналов и истории");
   for(int i=0;i<100;i++)loaded.Record("Напоминание",i.ToString(),now,false);
   check(loaded.History.Count==AgendaState.Limit&&loaded.History.First().Detail=="99","ограничение истории");
   loaded.ClearHistory();loaded.Write(file);
   check(AgendaState.Read(file+".bak").History.Count==0,"очистка истории в резервной копии");
  }finally{foreach(string suffix in new[]{"",".new",".bak"})if(File.Exists(file+suffix))File.Delete(file+suffix);}
  var original=agenda;
  var probe=new Aura();
  probe.agenda.Duration=3;
  probe.agenda.Resume(now);
  int rings=0;
  Action ring=()=>rings++;
  check(probe.DeliverAgenda(now.AddSeconds(3),true,ring)&&!probe.DeliverAgenda(now.AddSeconds(4),false,ring)&&
   rings==1&&probe.agendaQueue.Count==0&&probe.agenda.History.Count==1&&!probe.agenda.History[0].Missed,"один сигнал в игре без всплывающего окна");
  probe.agenda.Resume(now);
  probe.DeliverAgenda(now.AddSeconds(3),false,ring);
  check(rings==2&&probe.agendaQueue.Count==1&&probe.agendaQueue.Dequeue().Countdown,"на рабочем столе сигнал и уведомление");
  probe.agenda.Resume(now);
  probe.DeliverAgenda(now.AddSeconds(3),true,ring,true);
  check(rings==2&&probe.agendaQueue.Count==0&&probe.agenda.History.First().Missed,"режим презентации Windows");
  probe.agenda.TimerVolume=0;probe.agenda.Resume(now);
  probe.DeliverAgenda(now.AddSeconds(3),false,ring);
  check(rings==2&&probe.agendaQueue.Dequeue().Countdown,"на нуле уведомление сохраняется без звука");
  probe.agenda.TimerVolume=35;
  probe.agenda.Silent=true;probe.agenda.Resume(now);
  probe.DeliverAgenda(now.AddSeconds(3),true,ring);
  check(rings==2&&probe.agendaQueue.Count==0,"тихий режим без звука и окна");
  try{
   agenda=new AgendaState();
   var device=new Device{Key="demo",Name="Наушники",Value=12};
   var update=new Version("1.2.0");
   RememberNotices(new[]{device},update,true,DateTime.UtcNow);
   RememberNotices(new[]{device},update,false,DateTime.UtcNow);
   check(agenda.History.Count==2&&agenda.History.All(x=>x.Missed),"пропущенные уведомления без повторов");
   Calendar(panel.Btn("CalendarButton"));var host=card;
   host.Show();host.UpdateLayout();
   Action<string> click=name=>{
    var button=Inspect<Button>(host).SingleOrDefault(x=>Equals(x.Content,name)||AutomationProperties.GetName(x)==name);
    check(button!=null&&button.IsEnabled,"кнопка "+name);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));host.UpdateLayout();
   };
   Func<string,TextBox> field=name=>Inspect<TextBox>(host).Single(x=>AutomationProperties.GetName(x)==name);
   click("Следующий месяц");click("Сегодня");click("+  Событие");
   field("Название").Text="Встреча с командой";field("Время").Text="25:00";click("Нет");click("Сохранить");
   check(agenda.Items.Count==0,"ошибка ввода");
   field("Время").Text="15:30";click("Сохранить");
   check(agenda.Items.Count==1&&agenda.Items[0].Lead==-1,"добавление события");
   click("Изменить · Встреча с командой");field("Название").Text="Встреча с командой дизайна";click("Сохранить");
   check(agenda.Items.Single().Title=="Встреча с командой дизайна","правка события");
   Action<string> capture=fileName=>{
    if(Environment.GetEnvironmentVariable("VELORA_PREVIEW")!="1")return;
    var image=new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth*2),(int)Math.Ceiling(host.ActualHeight*2),192,192,PixelFormats.Pbgra32);
    var backdrop=new DrawingVisual();
    using(var drawing=backdrop.RenderOpen())drawing.DrawRoundedRectangle(host.Background,null,new Rect(0,0,host.ActualWidth,host.ActualHeight),12,12);
    image.Render(backdrop);image.Render((FrameworkElement)host.Content);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
    using(var output=File.Create(Path.Combine(Dir,fileName)))png.Save(output);
   };
   capture("agenda.png");
   click("Удалить · Встреча с командой дизайна");click("Будильник");click("+  Будильник");
   Inspect<CheckBox>(host).Single().IsChecked=true;
   click("Сохранить");check(agenda.Items.Single().Daily,"ежедневный сигнал");
   Action reopen=()=>{
    CloseCard();
    check(agendaRefresh==null,"закрытие окна таймера");
    Calendar(panel.Btn("CalendarButton"));host=card;host.Show();host.UpdateLayout();
   };
   click("Таймер");
   Func<Slider> volume=()=>Inspect<Slider>(host).Single(x=>AutomationProperties.GetName(x)=="Громкость таймера");
   Func<Button> listen=()=>Inspect<Button>(host).Single(x=>Equals(x.Content,"Прослушать"));
   check(volume().Value==35&&listen().IsEnabled,"громкость и прослушивание");
   volume().Value=0;
   check(!listen().IsEnabled&&agenda.TimerVolume==0,"выключение звука");
   volume().Value=28;click("Стекло");click("15 мин");reopen();
   check(agenda.TimerTone==1&&volume().Value==28&&listen().IsEnabled,"выбор сигнала после закрытия");
   capture("timer.png");
   check(field("Длительность таймера").Text=="00:15:00","сохранение ввода до запуска");
   click("Запустить");
   var deadline=agenda.TimerEnd;
   click("Импульс");volume().Value=41;
   check(agenda.TimerTone==2&&agenda.TimerVolume==41&&agenda.TimerEnd==deadline,"настройка без перезапуска отсчёта");
   reopen();
   check(deadline>DateTime.UtcNow.Ticks&&agenda.TimerEnd==deadline&&agenda.TimerDraft==null,"повторное открытие без сброса времени окончания");
   click("Пауза");reopen();
   check(agenda.Duration==900&&agenda.TimerPaused>0,"таймер в интерфейсе");
   click("Продолжить");click("Сбросить");
   field("Длительность таймера").Text="00:00:02";click("Запустить");
   var finished=agenda.Collect(new DateTime(agenda.TimerEnd,DateTimeKind.Utc),true).Single(x=>x.Countdown);
   agendaRefresh();host.UpdateLayout();
   check(!finished.Missed&&Inspect<TextBlock>(host).Any(x=>x.Text=="00:00:00"),"окончание на нуле в интерфейсе");
   click("Повторить");check(agenda.TimerEnd>0&&!agenda.TimerFinished,"повтор в интерфейсе");
   click("Сбросить");click("Секундомер");click("Старт");click("Круг");click("Пауза");
   check(watchLaps.Count==1&&!elapsedWatch.IsRunning,"круг секундомера");
   click("Сбросить");click("История");
   var quiet=Inspect<CheckBox>(host).Single();quiet.IsChecked=true;
   quiet.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));host.UpdateLayout();
   click("Очистить");check(agenda.History.Count==3,"подтверждение очистки");
   click("Подтвердить");check(agenda.History.Count==0&&agenda.Silent,"тихий режим и очистка");
  }finally{
   CloseCard();elapsedWatch.Reset();watchLaps.Clear();notedUpdate=null;agenda=original;
  }
  check(agendaRefresh==null&&timerPlaybackChanged==null,"закрытие календаря");
  Console.WriteLine("PASS: timer tones, PCM levels, volume zero, saved settings and live countdown controls");
  Console.WriteLine("PASS: countdown draft, reopen, pause, fullscreen sound once, silent mode, finish and repeat");
  Console.WriteLine("PASS: calendar editing, alarms, timer, stopwatch, persistence and quiet notification history");
 }
}
