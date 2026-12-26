using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Sky=WeatherData.Sky;

internal sealed partial class Aura {
 static string SkyName(Sky sky){
  switch(sky){
   case Sky.Clear:return "Ясно";
   case Sky.Partly:return "Переменная облачность";
   case Sky.Cloud:return "Облачно";
   case Sky.Rain:return "Дождь";
   case Sky.Sleet:return "Мокрый снег";
   case Sky.Drizzle:return "Морось";
   case Sky.Snow:return "Снег";
   case Sky.Storm:return "Гроза";
   case Sky.Fog:return "Туман";
   default:return "";
  }
 }
 static string Degrees(double t){return Math.Round(t,MidpointRounding.AwayFromZero).ToString("0")+"°";}
 static Image WeatherSymbol(Panel row,WeatherData.Period period,double size){
  var icon=Child(row,new Image{Width=size,Height=size,Source=WeatherArt.Draw(period.Condition,period.Night)});
  if(period.Condition!=Sky.Unknown){
   icon.ToolTip=SkyName(period.Condition);
   System.Windows.Automation.AutomationProperties.SetName(icon,SkyName(period.Condition));
  }
  return icon;
 }
 static void WeatherMetric(Panel parent,string path,string label,string value){
  if(value==null)return;
  var line=Child(parent,new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center});
  Child(line,new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=Paint("#97D6FF"),StrokeThickness=1.6,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)});
  var column=Child(line,new StackPanel());
  var caption=Label(column,label,12);caption.Opacity=.7;caption.Margin=new Thickness(0);
  Label(column,value,15,true).Margin=new Thickness(0);
 }
 // The final five-hour window may overlap the previous page. Arrow keys
 // return to the same aligned page, while the wheel still moves one hour.
 static int WeatherHourStart(int start,int count,int step){
  int next=step==5?(start/5+1)*5:step==-5?(start-1)/5*5:start+step;
  return Math.Max(0,Math.Min(count-5,next));
 }
 static void WeatherPeriods(Panel list,WeatherData data){
  bool daily=data.Days.Count>0;
  if(!daily&&data.Hours.Count==0)return;
  var box=Child(list,new Border{CornerRadius=new CornerRadius(14),Padding=new Thickness(13,10,13,9),Background=Paint("#0DFFFFFF")});
  var entries=new StackPanel();box.Child=entries;
  var culture=CultureInfo.GetCultureInfo("ru-RU");
  if(data.Hours.Count>0){
   var header=Child(entries,new DockPanel());
   var hours=Child(entries,new UniformGrid{Rows=1,Background=Brushes.Transparent});
   int start=0,last=Math.Max(0,data.Hours.Count-5);
   Action<int> move=null;
   var right=Mini(header,"\uE76C","Следующие часы",()=>move(5));
   var left=Mini(header,"\uE76B","Предыдущие часы",()=>move(-5));
   foreach(var button in new[]{right,left}){
    button.Width=30;DockPanel.SetDock(button,Dock.Right);
   }
   var dateLabel=Label(header,"",14,true);
   dateLabel.Margin=new Thickness(1,0,1,0);
   dateLabel.ToolTip=data.Source=="MET Norway"?"Время компьютера":"Время выбранного города";
   move=step=>{
    start=WeatherHourStart(start,data.Hours.Count,step);
    left.IsEnabled=start>0;right.IsEnabled=start<last;
    hours.Children.Clear();
    var first=data.Hours[start].Time;
    var end=data.Hours[Math.Min(start+4,data.Hours.Count-1)].Time;
    dateLabel.Text="По часам   ·   "+first.ToString("d MMM",culture)+
     (first.Date==end.Date?"":" – "+end.ToString("d MMM",culture));
    foreach(var period in data.Hours.Skip(start).Take(5)){
     var column=Child(hours,new StackPanel{ToolTip=period.Time.ToString("ddd, d MMMM HH:mm",culture)});
     var time=Label(column,period.Time.ToString("HH:mm"),13);time.Opacity=.8;time.TextAlignment=TextAlignment.Center;
     WeatherSymbol(column,period,26);
     Label(column,Degrees(period.Low),14,true).TextAlignment=TextAlignment.Center;
    }
   };
   hours.PreviewMouseWheel+=(s,e)=>{
    int old=start;move(e.Delta<0?1:-1);e.Handled=start!=old;
   };
   move(0);
   if(daily)Child(entries,new Border{Background=Paint("#1CFFFFFF"),Height=1,Margin=new Thickness(0,5,0,7)});
  }
  if(!daily)return;
  var heading=Label(entries,"Прогноз по дням",14,true);
  heading.Margin=new Thickness(1,1,1,4);
  if(data.Source=="MET Norway")heading.ToolTip="Диапазон по оставшимся часам каждого дня. Время компьютера.";
  double min=data.Days.Min(p=>p.Low),max=data.Days.Max(p=>p.High),range=max-min;
  foreach(var day in data.Days){
   var row=Child(entries,new DockPanel{Height=32});
   string date=day.Time.ToString("ddd, d MMM",culture);
   var name=Label(row,Char.ToUpper(date[0],culture)+date.Substring(1),13);
   name.Width=88;name.Margin=new Thickness(1,0,1,0);
   WeatherSymbol(row,day,28);
   var low=Label(row,Degrees(day.Low),14);low.Width=43;low.TextAlignment=TextAlignment.Right;low.Opacity=.72;
   var high=Label(row,Degrees(day.High),14,true);high.Width=44;DockPanel.SetDock(high,Dock.Right);
   var scale=Child(row,new Grid{Height=6,Margin=new Thickness(4,0,4,0)});
   Child(scale,new Border{CornerRadius=new CornerRadius(3),Background=Paint("#20FFFFFF")});
   double start=range==0?.5:(day.Low-min)/range,end=range==0?.5:(day.High-min)/range;
   var fill=Child(scale,new Border{CornerRadius=new CornerRadius(3),Background=new LinearGradientBrush(
    Color.FromRgb(116,204,255),Color.FromRgb(255,201,125),0)});
   scale.SizeChanged+=delegate{
    double span=Math.Max(0,scale.ActualWidth-6);
    fill.Margin=new Thickness(span*start,0,span*(1-end),0);
   };
   row.ToolTip=day.Time.ToString("dddd, d MMMM",culture)+"   "+Degrees(day.Low)+" … "+Degrees(day.High);
  }
 }
 static void WeatherBody(Panel list,WeatherData data){
  var hero=Child(list,new Border{CornerRadius=new CornerRadius(16),Height=134,
   Background=new ImageBrush(WeatherArt.Draw(data.Condition,data.Night,true)){Stretch=Stretch.Fill}});
  var body=new StackPanel{Margin=new Thickness(18,0,0,0),VerticalAlignment=VerticalAlignment.Center};hero.Child=body;
  var temp=Label(body,data.Temperature,42,true);temp.Margin=new Thickness(0,-6,0,0);
  var caption=SkyName(data.Condition);
  if(caption!="")Label(body,caption,15,true).Margin=new Thickness(1,0,0,0);
  if(data.Feels!=null)Label(body,"Ощущается как "+data.Feels,13).Margin=new Thickness(1,3,0,0);
  if(data.Wind!=null||data.Humidity!=null){
   var metrics=Child(list,new UniformGrid{Rows=1,Margin=new Thickness(0,12,0,13)});
   WeatherMetric(metrics,"M1,6 H13 C18,6 18,0 13,0 C11,0 10,1 10,2 M0,10 H19 C24,10 24,4 21,4 M3,14 H14 C18,14 18,20 14,20 C12,20 11,19 11,18","Ветер",data.Wind);
   WeatherMetric(metrics,"M9,0 C7,4 1,10 1,14 A8,8 0 0 0 17,14 C17,10 11,4 9,0 Z M5,14 Q5,17 8,18","Влажность",data.Humidity);
  }else if(data.Days.Count+data.Hours.Count>0)hero.Margin=new Thickness(0,0,0,10);
  WeatherPeriods(list,data);
 }
 void Forecast(FrameworkElement target){
  TextBlock city=null;
  Button refresh=null;
  var list=Card(target,"Погода",372,null,head=>{
   var close=Mini(head,"\uE8BB","Закрыть",CloseCard);
   var gear=Mini(head,"\uE713","Город и источник погоды",()=>Settings(4));
   refresh=Mini(head,"\uE72C","Обновить прогноз",()=>RefreshWeather(true));
   foreach(var button in new[]{close,gear,refresh}){
    button.Width=29;button.Height=30;button.Background=Brushes.Transparent;DockPanel.SetDock(button,Dock.Right);
   }
   Child(head,new System.Windows.Shapes.Path{
    Data=Geometry.Parse("M8,18 C6,15 1,11 1,7 A7,7 0 0 1 15,7 C15,11 10,15 8,18 Z M10.5,7 A2.5,2.5 0 1 1 5.5,7 A2.5,2.5 0 1 1 10.5,7"),
    Stroke=Paint(Accent),StrokeThickness=1.5,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,3,0)});

   city=Label(head,"",16,true);city.TextWrapping=TextWrapping.NoWrap;city.TextTrimming=TextTrimming.CharacterEllipsis;
  });
  if(list==null)return;
  weatherCard=()=>{
   list.Children.Clear();
   bool located=locationKey!="";
   city.Text=located?WeatherLabel():"Погода";city.ToolTip=city.Text;
   refresh.IsEnabled=located&&!fetching;refresh.Visibility=V(located);
   if(forecast!=null){
    WeatherBody(list,forecast);
    var stamp=Label(list,weatherSource+"   ·   "+(fetching?"Обновление…":"Данные на "+weatherTime.ToLocalTime().ToString("HH:mm")),12);
    stamp.Margin=new Thickness(4,9,4,0);stamp.Opacity=.72;stamp.TextAlignment=TextAlignment.Center;
   }else{
    var box=Child(list,new Border{CornerRadius=new CornerRadius(15),Background=Paint(Accent,.08),Padding=new Thickness(14,15,14,15)});
    var body=new StackPanel();box.Child=body;
    Child(body,new Image{Source=WeatherArt.Draw(Sky.Partly,false),Width=70,Height=70});
    var title=Label(body,!located?"Погода в твоём городе":fetching?"Загружаю прогноз…":"Прогноз недоступен",17,true);
    title.TextAlignment=TextAlignment.Center;
    if(!located){
     var hint=Label(body,weatherStatus.StartsWith("Не удалось")?weatherStatus:"Выбери город или введи координаты в настройках погоды.",14);
     hint.TextAlignment=TextAlignment.Center;hint.Opacity=.8;
     var choose=ActionButton(body,"Выбрать город",()=>Settings(4));
     choose.Margin=new Thickness(10,12,10,1);choose.Background=Paint(Accent,.24);
    }
   }
   if(located&&!fetching&&weatherStatus!=""){
    var notice=Label(list,weatherStatus,13);notice.Foreground=Paint("#FFD59D");
    notice.Margin=new Thickness(5,9,5,3);notice.TextAlignment=TextAlignment.Center;
    if(forecast==null)ActionButton(list,"Попробовать снова",()=>RefreshWeather(true));
   }
  };
  card.Closed+=delegate{weatherCard=null;};weatherCard();
  if(!fetching&&(weatherTime==DateTime.MinValue||(DateTime.UtcNow-weatherTime).TotalMinutes>=20))RefreshWeather(true);
 }
}
