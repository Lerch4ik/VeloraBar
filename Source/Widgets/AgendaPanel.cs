using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class Aura {
 sealed class AgendaPanel {
  readonly Aura app;
  readonly Window host;
  readonly StackPanel root;
  readonly DispatcherTimer pulse;
  AgendaState data{get{return app.agenda;}}
  DateTime selected=DateTime.Today;
  int tab;
  bool editing;
  TextBlock digits;
  internal AgendaPanel(Aura owner,Window w,StackPanel body){
   app=owner;host=w;root=body;
   if(data.TimerEnd!=0||data.TimerPaused!=0||data.TimerDraft!=null)tab=2;
   pulse=new DispatcherTimer(DispatcherPriority.Background,app.ui);
   pulse.Tick+=delegate{TickDisplay();};
   app.agendaRefresh=Refresh;
   host.Closed+=delegate{
    pulse.Stop();
    if(app.agendaRefresh==Refresh){LeaveSoundControls();app.agendaRefresh=null;}
   };
   host.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&editing){e.Handled=true;Draw();}};
   Draw();
  }
  void Refresh(){
   if(editing||tab==3||tab==2&&digits==null)return;
   Draw();
  }
  void Save(){
   app.PersistAgenda();app.AgendaTick();Draw();
  }
  Button Small(Panel box,string text,Action click,bool highlight=false){
   var b=ActionButton(box,text,click);b.Padding=new Thickness(9,5,9,5);b.FontSize=13;
   if(highlight){b.Background=Paint(app.Accent);b.Foreground=Paint("#18172B");b.FontWeight=FontWeights.SemiBold;}
   return b;
  }
  TextBlock Hint(string text){
   var t=Label(root,text,12);t.Opacity=.7;return t;
  }
  StackPanel List(double max){
   var content=new StackPanel();
   Child(root,new ScrollViewer{Content=content,MaxHeight=max,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Template=(ControlTemplate)host.FindResource("SettingsScroll")});
   return content;
  }
  void Draw(){
   LeaveSoundControls();
   pulse.Stop();digits=null;editing=false;root.Children.Clear();
   var tabs=Child(root,new UniformGrid{Columns=5,Margin=new Thickness(0,0,0,8)});
   // Keep the five clock tools distinct even if a Windows build lacks a symbol.
   string[] glyphs={
    "M5,5 H19 Q21,5 21,7 V19 Q21,21 19,21 H5 Q3,21 3,19 V7 Q3,5 5,5 M3,10 H21 M8,3 V7 M16,3 V7 M8,15 H10",
    "M12,5 A8,8 0 1 1 11.99,5 M12,9 V13 L15,15 M3,6 L6,3 M18,3 L21,6 M7,20 L5,22 M17,20 L19,22",
    "M5,3 H19 M5,21 H19 M7,3 V6 Q7,9 12,12 Q17,15 17,18 V21 M17,3 V6 Q17,9 12,12 Q7,15 7,18 V21 M10,7 H14",
    "M12,6 A8,8 0 1 1 11.99,6 M12,2 V6 M9,2 H15 M12,14 L16,10 M18,8 L20,6",
    "M4,9 A9,9 0 1 1 4,16 M4,4 V9 H9 M12,7 V12 L16,15"
   };
   string[] names={"Дата","Будильник","Таймер","Секундомер","История"};
   for(int i=0;i<names.Length;i++){
    int page=i;
    var b=ActionButton(tabs,"",()=>{tab=page;Draw();});b.Padding=new Thickness(0,8,0,6);b.Margin=new Thickness(1);
    var face=new StackPanel();b.Content=face;
    var icon=Child(face,new System.Windows.Shapes.Path{
     Data=Geometry.Parse(glyphs[i]),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
     StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=17,Height=17,HorizontalAlignment=HorizontalAlignment.Center});
    var name=Single(face,names[i],11,true);name.Margin=new Thickness(0,4,0,0);name.TextAlignment=TextAlignment.Center;
    b.Background=tab==i?Paint(app.Accent,.19):Brushes.Transparent;b.Foreground=tab==i?Paint(app.Accent):Paint("#D7D8EC");
    icon.Stroke=b.Foreground;
    AutomationProperties.SetName(b,names[i]);
    if(i==4)b.ToolTip="История уведомлений VeloraBar";
   }
   if(app.agendaSaveFailed)Hint("Не удалось записать календарь. Изменения доступны до выхода из программы.").Foreground=Paint("#FFAC9B");
   if(tab==0)Month();
   else if(tab==1)Entries(true);
   else if(tab==2){Countdown();SoundControls();}
   else if(tab==3)StopwatchPage();
   else History();
  }
  void Month(){
   var month=new DateTime(selected.Year,selected.Month,1);
   var head=Child(root,new DockPanel{Margin=new Thickness(1,0,1,6)});
   var next=Mini(head,"\uE76C","Следующий месяц",()=>{selected=selected.AddMonths(1);Draw();});
   next.Width=29;next.IsEnabled=month.Year<9998;DockPanel.SetDock(next,Dock.Right);
   var prev=Mini(head,"\uE76B","Предыдущий месяц",()=>{selected=selected.AddMonths(-1);Draw();});
   prev.Width=29;prev.IsEnabled=month.Year>2;DockPanel.SetDock(prev,Dock.Right);
   var today=Small(head,"Сегодня",()=>{selected=DateTime.Today;Draw();});DockPanel.SetDock(today,Dock.Right);
   today.Background=Brushes.Transparent;today.Foreground=Paint(app.Accent);
   Label(head,agendaCulture.TextInfo.ToTitleCase(month.ToString("MMMM yyyy",agendaCulture)),17,true);
   var week=Child(root,new UniformGrid{Columns=7});
   foreach(var day in "Пн Вт Ср Чт Пт Сб Вс".Split(' ')){
    var label=Label(week,day,12);label.TextAlignment=TextAlignment.Center;label.Opacity=.64;
   }
   var grid=Child(root,new UniformGrid{Columns=7,Margin=new Thickness(0,0,0,8)});
   var first=month.AddDays(-((int)month.DayOfWeek+6)%7);
   var dates=data.Items.Where(x=>!x.Alarm).Select(x=>x.Local.Date).Distinct().ToList();
   for(int i=0;i<42;i++){
    var date=first.AddDays(i);
    var b=ActionButton(grid,"",()=>{selected=date;Draw();});
    b.MinHeight=0;b.Height=34;b.Width=40;b.Margin=new Thickness(0,1,0,1);b.Padding=new Thickness(0);
    var face=new Grid{Width=40,Height=34};b.Content=face;
    var number=Label(face,date.Day.ToString(),14,date==selected||date==DateTime.Today);
    number.TextAlignment=TextAlignment.Center;number.Margin=new Thickness(0);
    b.ToolTip=date.ToString("dddd, d MMMM yyyy",agendaCulture);AutomationProperties.SetName(b,(string)b.ToolTip);
    b.Opacity=date.Month==month.Month?1:.42;
    b.Background=date==selected?Paint(app.Accent):date==DateTime.Today?Paint(app.Accent,.19):Brushes.Transparent;
    b.Foreground=date==selected?Paint("#17162A"):date==DateTime.Today?Paint(app.Accent):Brushes.White;
    if(dates.Contains(date))Child(face,new Border{Background=date==selected?b.Foreground:Paint(app.Accent),Width=4,Height=4,
     CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,3)});
   }
   Child(root,new Border{Height=1,Background=Paint("#FFFFFF",.09),Margin=new Thickness(3,0,3,7)});
   Entries(false);
  }
  void Entries(bool alarms){
   var head=Child(root,new DockPanel());
   var add=Small(head,alarms?"+  Будильник":"+  Событие",()=>Editor(alarms,null));DockPanel.SetDock(add,Dock.Right);
   add.Foreground=Paint(app.Accent);add.Background=Paint(app.Accent,.15);
   Label(head,alarms?"Будильники":selected.ToString("d MMMM, dddd",agendaCulture),15,true);
   var rows=data.Items.Where(x=>alarms?x.Alarm:!x.Alarm&&x.Local.Date==selected).OrderBy(x=>x.Local).ToArray();
   if(rows.Length==0)Hint(alarms?"Добавь разовый или ежедневный будильник.":"На этот день событий нет.");
   else{
    var list=List(alarms?260:138);
    foreach(var item in rows){
     var entry=Child(list,new DockPanel{Margin=new Thickness(0,3,0,1)});
     var del=Mini(entry,"\uE74D","Удалить · "+item.Title,()=>{data.Items.Remove(item);Save();});
     del.Width=32;DockPanel.SetDock(del,Dock.Right);
     var open=ActionButton(entry,"",()=>Editor(alarms,item));open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
     open.Padding=new Thickness(10,6,9,6);AutomationProperties.SetName(open,"Изменить · "+item.Title);
     var box=new DockPanel();open.Content=box;
     var time=Label(box,item.Local.ToString("HH:mm"),17,true);time.Foreground=Paint(app.Accent);
     time.Margin=new Thickness(0,0,12,0);
     var details=Child(box,new StackPanel());
     Single(details,item.Title,14,true).ToolTip=item.Title;
     var note=alarms?(item.Daily?"Ежедневно":item.Local.ToString("d MMMM",agendaCulture)):
      item.Fired?"Напоминание отправлено":item.Lead<0?"Без напоминания":item.Lead==0?"В момент начала":"За "+item.Lead+" мин до начала";
     Single(details,note,11.5).Opacity=.7;
    }
   }
   if(alarms)Hint(data.Silent?"Тихий режим включён. Сигнал останется в истории без звука.":"Сигнал прозвучит при работающей VeloraBar. В тихом режиме он останется в истории.");
  }
  static TextBox Field(Panel box,string name,string text,int limit){
   var field=Child(box,new TextBox{Text=text,MaxLength=limit,VerticalContentAlignment=VerticalAlignment.Center,Height=38,ToolTip=name});
   AutomationProperties.SetName(field,name);return field;
  }
  void Editor(bool alarm,AgendaItem existing){
   root.Children.Clear();editing=true;
   var top=Child(root,new DockPanel());
   Mini(top,"\uE72B","Назад",Draw).Width=32;
   Label(top,alarm?"Будильник":selected.ToString("d MMMM yyyy",agendaCulture),16,true);
   var now=DateTime.Now;
   var proposed=existing!=null?existing.Local:alarm?DateTime.Today.AddHours(7):
    selected==now.Date?now.AddMinutes(15).Date==selected?now.AddMinutes(15):selected.AddDays(1).AddMinutes(-1):selected.AddHours(10);
   Hint("Название");
   var title=Field(root,"Название",existing!=null?existing.Title:alarm?"Будильник":"",90);
   Hint("Время в 24-часовом формате");
   var clock=Field(root,"Время",proposed.ToString("HH:mm"),5);
   CheckBox daily=null;
   int lead=existing==null?0:existing.Lead;
   if(alarm){
    daily=Child(root,new CheckBox{Content="Каждый день",IsChecked=existing!=null&&existing.Daily});
    Hint("Ближайшее указанное время, сегодня или завтра.");
   }else{
    Hint("Напомнить");
    var row=Child(root,new UniformGrid{Columns=4});
    if(existing==null&&selected<now.Date)lead=-1;
    var amounts=new[]{-1,0,15,60};
    Action mark=()=>{for(int j=0;j<row.Children.Count;j++)app.MarkChoice((Button)row.Children[j],amounts[j]==lead);};
    foreach(var n in amounts)Small(row,n<0?"Нет":n==0?"В начале":n==15?"За 15 мин":"За час",()=>{lead=n;mark();}).Padding=new Thickness(2,5,2,5);
    mark();Hint("Напоминания срабатывают, пока запущена VeloraBar.");
   }
   var error=Hint("");error.Foreground=Paint("#FFAEA2");
   Action accept=()=>{
    TimeSpan time;
    if(!ParseAgendaTime(clock.Text,false,out time)){error.Text="Укажи время в формате ЧЧ:ММ, например 09:30.";return;}
    if(String.IsNullOrWhiteSpace(title.Text)){error.Text="Укажи название.";return;}
    var at=(alarm?DateTime.Today:selected)+time;
    if(alarm&&at<=DateTime.Now)at=at.AddDays(1);
    if(TimeZoneInfo.Local.IsInvalidTime(at)){error.Text="Это время пропускается при переводе часов. Выбери другое.";return;}
    if(!alarm&&lead>=0&&at.AddMinutes(-lead)<=DateTime.Now){
     error.Text="Время напоминания уже прошло. Выбери другое время или «Нет».";return;
    }
    var item=existing??new AgendaItem();
    item.LocalTicks=at.Ticks;item.Alarm=alarm;item.Daily=alarm&&daily.IsChecked==true;
    item.Title=title.Text.Trim();item.Lead=alarm?0:lead;item.Fired=false;
    if(existing==null)data.Items.Add(item);
    Save();
   };
   var buttons=Child(root,new UniformGrid{Columns=2});
   Small(buttons,"Отмена",Draw);Small(buttons,"Сохранить",accept,true).IsDefault=true;
   title.Focus();title.SelectAll();
  }
  void LargeTime(){
   digits=Label(root,"",38,true);digits.TextAlignment=TextAlignment.Center;digits.Foreground=Paint(app.Accent);
   digits.Margin=new Thickness(4,17,4,17);Typography.SetNumeralAlignment(digits,FontNumeralAlignment.Tabular);
   TickDisplay();
  }
  void TickDisplay(){
   if(digits==null)return;
   if(tab==2){
    var seconds=Math.Ceiling(data.Left(DateTime.UtcNow)/(double)TimeSpan.TicksPerSecond);
    digits.Text=AgendaDuration(TimeSpan.FromSeconds(seconds));
   }else{
    var elapsed=app.elapsedWatch.Elapsed;
    digits.Text=AgendaDuration(elapsed)+elapsed.ToString(@"\.ff");
   }
  }
  void LeaveSoundControls(){
   app.timerPlaybackChanged=null;
   if(app.previewingTimer)app.StopTimerSound();
  }
  void SoundControls(){
   var card=Child(root,new Border{CornerRadius=new CornerRadius(14),Background=Paint("#FFFFFF",.045),
    Padding=new Thickness(10,6,10,9),Margin=new Thickness(2,8,2,2)});
   var body=new StackPanel();card.Child=body;
   var head=Child(body,new DockPanel());
   var preview=Child(head,new Button{Content="Прослушать",Padding=new Thickness(9,5,9,5),FontSize=13});
   DockPanel.SetDock(preview,Dock.Right);
   preview.Foreground=Paint(app.Accent);preview.Background=Brushes.Transparent;
   Label(head,"Сигнал таймера",14,true);
   var tones=Child(body,new UniformGrid{Columns=TimerSound.Names.Length,Margin=new Thickness(0,2,0,6)});
   var row=Child(body,new DockPanel{Margin=new Thickness(4,4,4,2)});
   var percent=Single(row,"",13,true);
   percent.Width=49;percent.TextAlignment=TextAlignment.Right;
   DockPanel.SetDock(percent,Dock.Right);
   var slider=MediaSlider(row,host,"Громкость таймера",100);
   slider.Height=24;slider.IsSnapToTickEnabled=true;slider.TickFrequency=1;slider.Value=data.TimerVolume;
   Action update=()=>{
    preview.Content=app.timerWave.IsAllocated?"Остановить":"Прослушать";
    preview.IsEnabled=!data.Silent&&data.TimerVolume>0;
    percent.Text=data.TimerVolume+"%";
    slider.ToolTip=data.TimerVolume==0?"Звук выключен":"Громкость таймера · "+percent.Text;
    for(int i=0;i<tones.Children.Count;i++)app.MarkChoice((Button)tones.Children[i],data.TimerTone==i);
   };
   app.timerPlaybackChanged=update;
   preview.Click+=delegate{
    if(app.timerWave.IsAllocated)app.StopTimerSound();
    else if(!app.PlayTimerSound(true))preview.Content="Нет звука";
   };
   for(int i=0;i<TimerSound.Names.Length;i++){
    int tone=i;
    Small(tones,TimerSound.Names[i],()=>{
     app.StopTimerSound();data.TimerTone=tone;update();app.PersistAgenda();
    }).Margin=new Thickness(2);
   }
   slider.ValueChanged+=delegate{
    app.StopTimerSound();data.TimerVolume=(int)Math.Round(slider.Value);update();
    app.Defer(TimerVolumeJob,300,app.PersistAgenda,true);
   };
   update();
  }
  void Countdown(){
   bool running=data.TimerEnd!=0,active=running||data.TimerPaused!=0;
   TextBox field=null;
   if(data.TimerFinished){
    LargeTime();
    var done=Label(root,"Время вышло  ·  "+AgendaDuration(TimeSpan.FromSeconds(data.Duration)),15,true);
    done.TextAlignment=TextAlignment.Center;
    var repeat=Child(root,new UniformGrid{Columns=2,Margin=new Thickness(0,12,0,4)});
    Small(repeat,"Изменить",()=>{data.ResetTimer();Save();});
    Small(repeat,"Повторить",()=>{app.StopTimerSound();data.Resume(DateTime.UtcNow);Save();},true);
    return;
   }
   if(active){
    LargeTime();
    if(running){pulse.Interval=TimeSpan.FromMilliseconds(250);pulse.Start();}
   }else{
    Hint("Часы, минуты и секунды");
    field=Field(root,"Длительность таймера",data.TimerDraft??AgendaDuration(TimeSpan.FromSeconds(data.Duration)),8);
    field.TextChanged+=delegate{data.TimerDraft=field.Text;};
    field.Height=66;field.FontSize=30;field.TextAlignment=TextAlignment.Center;
    var presets=Child(root,new UniformGrid{Columns=4});
    foreach(int mins in new[]{5,15,30,60})Small(presets,mins==60?"1 час":mins+" мин",()=>field.Text=AgendaDuration(TimeSpan.FromMinutes(mins)));
   }
   var actions=Child(root,new UniformGrid{Columns=2,Margin=new Thickness(0,12,0,4)});
   Small(actions,"Сбросить",()=>{data.ResetTimer();Save();}).IsEnabled=active;
   var status=Hint(data.Silent?"Тихий режим включён. Сигнал останется в истории без звука.":"Таймер продолжит отсчёт, даже если закрыть календарь.");
   Small(actions,running?"Пауза":active?"Продолжить":"Запустить",()=>{
    if(!active){
     TimeSpan duration;
     if(!ParseAgendaTime(field.Text,true,out duration)){status.Text="Укажи длительность от 00:00:01 до 23:59:59.";status.Foreground=Paint("#FFAEA2");return;}
     app.StopTimerSound();data.Duration=(int)duration.TotalSeconds;
    }
    if(running){
     if(!data.Pause(DateTime.UtcNow)){app.AgendaTick();return;}
    }else data.Resume(DateTime.UtcNow);
    Save();
   },true).IsDefault=!active;
  }
  void StopwatchPage(){
   var watch=app.elapsedWatch;
   LargeTime();
   if(watch.IsRunning){pulse.Interval=TimeSpan.FromMilliseconds(50);pulse.Start();}
   var commands=Child(root,new UniformGrid{Columns=3});
   Small(commands,"Сбросить",()=>{watch.Reset();app.watchLaps.Clear();Draw();}).IsEnabled=watch.ElapsedTicks>0;
   Small(commands,"Круг",()=>{app.watchLaps.Insert(0,watch.Elapsed);if(app.watchLaps.Count>30)app.watchLaps.RemoveAt(30);Draw();}).IsEnabled=watch.IsRunning;
   Small(commands,watch.IsRunning?"Пауза":"Старт",()=>{if(watch.IsRunning)watch.Stop();else watch.Start();Draw();},true);
   if(app.watchLaps.Count==0)return;
   var list=List(210);int n=app.watchLaps.Count;
   foreach(var time in app.watchLaps){
    var line=Child(list,new DockPanel{Margin=new Thickness(5,2,5,0)});
    Label(line,"Круг "+n--,13).Opacity=.7;
    Label(line,AgendaDuration(time)+time.ToString(@"\.ff"),14,true).TextAlignment=TextAlignment.Right;
   }
  }
  void History(){
   var head=Child(root,new DockPanel());
   bool confirm=false;
   Button clear=null;
   clear=Small(head,"Очистить",()=>{
    if(!confirm){confirm=true;clear.Content="Подтвердить";clear.Foreground=Paint("#FFA394");return;}
    data.ClearHistory();Save();
   });
   clear.IsEnabled=data.History.Count!=0;DockPanel.SetDock(clear,Dock.Right);
   Label(head,"Уведомления VeloraBar",15,true);
   var quiet=Child(root,new CheckBox{Content="Тихий режим",IsChecked=data.Silent,Style=(Style)host.FindResource("SettingsSwitch")});
   quiet.Click+=delegate{
    data.Silent=quiet.IsChecked==true;
    if(data.Silent){
     app.StopTimerSound();
     if(app.toast!=null)app.toast.Close();
     while(app.agendaQueue.Count>0){
      var pending=app.agendaQueue.Dequeue();
      if(!pending.Countdown)pending.Missed=true;
     }
    }
    Save();
   };
   quiet.ToolTip="Сохранять уведомления и сигналы VeloraBar в истории без звука и всплывающих окон";
   if(data.Silent)Hint("Все уведомления, включая будильник, сохраняются здесь без звука и всплывающих окон.");
   if(data.History.Count==0){Hint("Уведомлений пока нет.");return;}
   var list=List(300);
   foreach(var notice in data.History.OrderByDescending(x=>x.UtcTicks)){
    var tile=Child(list,new Border{Padding=new Thickness(12,9,12,9),Margin=new Thickness(3,2,3,3),CornerRadius=new CornerRadius(12),
     Background=Paint(notice.Missed?app.Accent:"#FFFFFF",notice.Missed?.12:.06)});
    var box=new StackPanel();tile.Child=box;
    var title=Child(box,new DockPanel());
    var time=new DateTime(notice.UtcTicks,DateTimeKind.Utc).ToLocalTime();
    var stamp=Single(title,time.ToString(time.Date==DateTime.Today?"HH:mm":"dd.MM  HH:mm"),12);
    stamp.Opacity=.7;stamp.ToolTip=time.ToString("g",agendaCulture);DockPanel.SetDock(stamp,Dock.Right);
    Single(title,notice.Title,14,true);
    Label(box,notice.Detail,13).Margin=new Thickness(0,3,0,0);
    if(notice.Missed)Single(box,"Пропущено",11.5,true).Foreground=Paint(app.Accent);
   }
   Hint("Последние "+AgendaState.Limit+" уведомлений хранятся на этом компьютере.");
  }
 }
}
