using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;

internal sealed partial class Aura {
 // Trial mode is temporary. Persist only after the user confirms the new rate.
 sealed class RateTrial {
  readonly Func<int,int,bool,bool> set;
  readonly Func<int?> read;
  internal int Original,Selected;
  internal bool Active{get{return Original!=Selected;}}
  internal RateTrial(int rate,Func<int,int,bool,bool> apply,Func<int?> current=null){Original=Selected=rate;set=apply;read=current;}
  internal bool Try(int rate){
   if(Active||rate==Original||read!=null&&read()!=Original)return false;
   Selected=rate;
   if(set(Original,rate,false))return Active;
   // A driver may reject a change or apply it but fail verification.
   if(read==null||read()==Original)Selected=Original;
   else Cancel();
   return false;
  }
  internal bool Confirm(){
   if(!Active)return false;
   if(!set(Selected,Selected,true)){Cancel();return false;}
   Original=Selected;return true;
  }
  internal bool Cancel(){
   if(!Active)return true;
   // Do not lose the attempted rate when a driver is temporarily busy.
   // SetRate refuses an unexpected device, resolution or refresh rate.
   for(int i=0;i<2;i++){
    if(set(Selected,Original,false)||read!=null&&read()==Original){Selected=Original;return true;}
   }
   return false;
  }
 }
 sealed class BrightnessChanges {
  internal int Desired;
  bool active;
  internal bool Begin(int level){
   Desired=level;
   if(active)return false;
   active=true;return true;
  }
  internal bool More(int sent){
   active=Desired!=sent;
   return active;
  }
 }
 Action QuickDisplayPage(StackPanel page,Window host,FrameworkElement target,bool frequencyFirst,Action<string> system){
  bool closed=false;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
  RateTrial trial=null;
  var loading=Label(page,"Проверяю возможности монитора…",13);
  Action<QuickDisplay> render=monitor=>{
   if(closed||card!=host)return;
   page.Children.Clear();
   var title=Single(page,monitor.Title,13,true);title.Foreground=Paint(Accent);title.Margin=new Thickness(5,3,5,9);
   Func<string,StackPanel> section=name=>{
    var box=Child(page,new Border{CornerRadius=new CornerRadius(14),Background=Paint("#FFFFFF",.055),Margin=new Thickness(3,2,3,8),Padding=new Thickness(12,10,12,10)});
    var content=new StackPanel();box.Child=content;
    Single(content,name,14,true).Margin=new Thickness(1,1,0,7);return content;
   };
   var first=section(frequencyFirst?"Частота обновления":"Яркость");
   var second=section(frequencyFirst?"Яркость":"Частота обновления");
   var light=frequencyFirst?second:first;
   var rates=frequencyFirst?first:second;
   if(!monitor.Brightness.HasValue){
    Label(light,"Управление недоступно. Для внешнего монитора проверь DDC/CI в его меню.",12).Opacity=.78;
    ActionButton(light,"Параметры экрана Windows",()=>system("display"));
   }else{
    var row=Child(light,new DockPanel());
    Child(row,Glyph("\uE706",16)).Margin=new Thickness(2,0,8,0);
    var level=Single(row,monitor.Brightness+"%",13,true);level.Width=44;level.TextAlignment=TextAlignment.Right;DockPanel.SetDock(level,Dock.Right);
    var slider=MediaSlider(row,host,"Яркость монитора",100);
    slider.TickFrequency=1;slider.IsSnapToTickEnabled=true;slider.Value=monitor.Brightness.Value;
    var status=Single(light,monitor.BuiltIn?"Встроенный экран":"Внешний монитор · DDC/CI",12);
    status.Margin=new Thickness(1,5,0,0);status.Opacity=.75;
    bool sync=false;
    var changes=new BrightnessChanges();
    slider.ValueChanged+=async delegate{
     if(sync||closed||card!=host)return;
     int desired=(int)slider.Value;level.Text=desired+"%";
     if(demo||!changes.Begin(desired))return;
     // Start promptly, then send at most one value per interval. A close
     // detaches the UI but does not drop the last user-requested level.
     int request;
     do{
      request=changes.Desired;
      var throttle=Task.Delay(130);
      int? actual=null;
      try{actual=await Task.Run(()=>monitor.ChangeBrightness(request));}catch(Exception ex){Log(ex);}
      await throttle;
      if(closed||card!=host||changes.Desired!=request)continue;
      if(!actual.HasValue){
       status.Text="Не удалось изменить яркость";level.Text="—";slider.IsEnabled=false;return;
      }
      sync=true;slider.Value=actual.Value;level.Text=actual.Value+"%";sync=false;
     }while(changes.More(request));
    };
   }
   if(monitor.Rates.Length<2){
    Single(rates,monitor.Rate>1?monitor.Rate+" Гц · доступен один режим":"Режимы не определены",12).Opacity=.8;
    ActionButton(rates,"Режимы экрана Windows",()=>system("display-advanced"));
   }else{
    trial=new RateTrial(monitor.Rate,(current,rate,save)=>demo||monitor.SetRate(current,rate,save),
     demo?null:new Func<int?>(monitor.CurrentRate));
    var buttons=Child(rates,new UniformGrid{Columns=3});
    var help=Label(rates,"Если не подтвердить выбор за 15 секунд, вернётся прежняя частота.",12);help.Opacity=.78;
    var actions=Child(rates,new UniformGrid{Columns=2,Visibility=Visibility.Collapsed});
    var elapsed=new Stopwatch();
    Action update=()=>{
     actions.Visibility=V(trial.Active);buttons.IsEnabled=!trial.Active;
     foreach(Button b in buttons.Children)b.Background=Paint(trial.Selected==(int)b.Tag?Accent:"#FFFFFF",trial.Selected==(int)b.Tag?.32:.07);
    };
    var fallback=ActionButton(rates,"Открыть параметры",()=>system("display-advanced"));
    fallback.Visibility=Visibility.Collapsed;
    Action failed=()=>{
     update();buttons.IsEnabled=false;
     help.Text=trial.Active?"Не удалось вернуть прежнюю частоту. Проверь режим в Windows.":"Проверь частоту в параметрах Windows";
     fallback.Visibility=Visibility.Visible;
    };
    Action<bool> finish=confirm=>{
     timer.Stop();
     bool ok=confirm?trial.Confirm():trial.Cancel();
     if(!closed){
      update();
      if(ok){
       help.Text=confirm?"Частота сохранена":"Изменение отменено";
       fallback.Visibility=Visibility.Collapsed;
      }else failed();
     }
    };
    timer.Tick+=delegate{
     int remaining=15-(int)elapsed.Elapsed.TotalSeconds;
     if(remaining<=0){finish(false);return;}
     help.Text="Вернуть прежнюю частоту через "+remaining+" с";
    };
    foreach(int hz in monitor.Rates){
     var choose=ActionButton(buttons,hz+" Гц",()=>{
      if(closed||trial.Active||hz==trial.Original)return;
      if(!trial.Try(hz)){
       if(!closed){if(trial.Active)failed();else help.Text="Windows не приняла этот режим.";}
       return;
      }
      if(closed){trial.Cancel();return;}
      update();elapsed.Restart();timer.Start();help.Text="Сохранить частоту "+hz+" Гц?";
     });
     choose.Tag=hz;choose.Padding=new Thickness(2,5,2,5);
    }
    ActionButton(actions,"Вернуть",()=>finish(false));
    ActionButton(actions,"Сохранить",()=>finish(true)).Background=Paint(Accent,.24);
    update();
   }
   ActionButton(page,"Ночной свет в Windows  ›",()=>system("nightlight"));
  };
  if(demo)render(new QuickDisplay{Title="Экран 1",Brightness=61,Rate=60,Rates=new[]{60,120,144}});
  else{
   var window=new WindowInteropHelper(Window.GetWindow(target)).Handle;
   var device=System.Windows.Forms.Screen.FromHandle(window).DeviceName;
   Action probe=async ()=>{
    try{render(await Task.Run(()=>QuickDisplay.Probe(device,window)));}
    catch(Exception ex){
     Log(ex);
     if(!closed&&card==host){
      loading.Text="Возможности монитора недоступны.";
      ActionButton(page,"Параметры экрана Windows",()=>system("display"));
     }
    }
   };
   probe();
  }
  return ()=>{
   closed=true;timer.Stop();
   if(trial!=null&&!trial.Cancel())Log(new InvalidOperationException("Не удалось вернуть частоту экрана "+trial.Original+" Гц."));
  };
 }
}
