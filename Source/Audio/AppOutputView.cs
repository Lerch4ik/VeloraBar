using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed partial class Aura {
 void OutputChoices(Panel host,AuraAudio.Row row,bool sample,Action back,Action<string> message){
  host.Children.Clear();message("");
  var header=Child(host,new DockPanel{Margin=new Thickness(0,0,4,3)});
  var arrow=Mini(header,"\uE72B","К микшеру",back);arrow.Width=29;
  var title=Single(header,"Вывод · "+row.Name,13,true);
  title.Margin=new Thickness(9,0,0,0);title.ToolTip=title.Text;
  if(String.IsNullOrEmpty(row.Identity)){
   Label(host,"Не удалось определить приложение. Проверьте его выход в микшере Windows.",13);
   if(!sample)ActionButton(host,"Открыть микшер Windows",()=>{CloseCard();Open("ms-settings:apps-volume");});
   return;
  }
  Action update=null;
  var memory=ActionButton(host,"",()=>{
   int level=row.Percent;
   if(!sample){
    try{
     var current=AuraAudio.ReadLevel(row.Key);
     if(current==null)throw new InvalidOperationException();
     level=current.Percent;
    }catch{message("Аудиосеанс уже завершён");return;}
   }
   RememberMixerLevel(row.Identity,level,true);update();
  });
  memory.HorizontalContentAlignment=HorizontalAlignment.Left;
  memory.FontSize=13;memory.MinHeight=33;memory.Margin=new Thickness(0,2,4,3);
  HintButton(memory,"Восстанавливать громкость при запуске. Изменения в микшере и плеере VeloraBar запоминаются.");
  update=()=>{
   int percent;bool saved=SavedLevels(p).TryGetValue(row.Identity,out percent);
   memory.Content=saved?"✓  Запоминать громкость  ·  "+percent+"%":"Запоминать громкость";
   memory.Background=Paint(Accent,saved?.23:.07);
  };
  update();
  try{
   string selected=sample?"":AuraAudio.AppOutput(row);
   var options=sample?new[]{new AuraAudio.AudioDevice{Name="Наушники",Id="test"}}:AuraAudio.Devices(false);
   foreach(var dev in new[]{new AuraAudio.AudioDevice{Id="",Name="По умолчанию"}}.Concat(options)){
    bool current=String.Equals(dev.Id,selected,StringComparison.OrdinalIgnoreCase);
    var choice=ActionButton(host,"",()=>{
     try{
      if(!sample){AuraAudio.AppOutput(row,dev.Id);AuraAudio.StopMeter();}
      back();message("Выход сохранён. Некоторым приложениям нужен перезапуск.");
     }catch{message("Не удалось сменить выход. Проверьте устройство.");}
    });
    choice.Content=new TextBlock{Text=(current?"✓  ":"")+dev.Name,TextTrimming=TextTrimming.CharacterEllipsis};
    HintButton(choice,"Вывод · "+dev.Name);
    choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;choice.FontSize=13;
    choice.Padding=new Thickness(10,4,10,4);choice.MinHeight=33;choice.Margin=new Thickness(0,2,4,2);
    if(current)choice.Background=Paint(Accent,.24);
   }
  }catch{
   Label(host,"Выбор выхода недоступен для этого приложения.",13);
   ActionButton(host,"Открыть микшер Windows",()=>{CloseCard();Open("ms-settings:apps-volume");});
  }
 }
}
