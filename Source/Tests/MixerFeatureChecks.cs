using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class Aura {
 void CheckMixerFeatures(){
  Action<bool,string> check=(ok,name)=>{if(!ok)throw new InvalidDataException("Микшер · "+name);};
  check(AuraAudio.PeakScale(-.1f)==0&&AuraAudio.PeakScale(float.NaN)==0&&AuraAudio.PeakScale(float.PositiveInfinity)==0&&
        AuraAudio.PeakScale(2)==1&&AuraAudio.PeakScale(.25f)==.5,"амплитуда");
  string endpoint="{0.0.0.00000000}.{9C812F1A-C8C6-41A1-BDE8-8A86EC41D40F}";
  check(AuraAudio.UnpackOutput(AuraAudio.PackOutput(endpoint))==endpoint&&AuraAudio.PackOutput("")==""&&
        AuraAudio.UnpackOutput(null)=="","выход приложения и сброс");
  string key=AuraAudio.MixerIdentity(@"C:\Music\Player.exe","");
  check(key==AuraAudio.MixerIdentity(@"c:\MUSIC\PLAYER.EXE","")&&key!=AuraAudio.MixerIdentity(@"D:\Music\Player.exe","")&&
        AuraAudio.MixerIdentity(@"C:\v1\a.exe","Studio_123!App")==AuraAudio.MixerIdentity(@"C:\v2\a.exe","Studio_123!App")&&
        AuraAudio.MixerIdentity("","")=="","идентификация");
  var old=new HashSet<string>{"s1"};var seen=new HashSet<string>();
  check(!AuraAudio.LevelMemory.FirstVisit(old,seen,"s1")&&AuraAudio.LevelMemory.FirstVisit(old,seen,"s2")&&
        !AuraAudio.LevelMemory.FirstVisit(old,seen,"s2")&&!AuraAudio.LevelMemory.FirstVisit(old,seen,""),
        "восстановление только в новом сеансе");
  var test=new Aura{demo=true,checking=true,p=new Profile("{}")};test.draft=test.p.Copy();
  test.RememberMixerLevel(key,35);test.RememberMixerLevel("",45,true);
  check(!test.p.data.ContainsKey("mixerLevels"),"восстановление выключено по умолчанию");
  var panel=new StackPanel();
  var row=new AuraAudio.Row{Identity=key,Name="Player",Percent=35};
  bool returned=false;
  test.OutputChoices(panel,row,true,()=>returned=true,note=>{});
  var memoryButton=Inspect<Button>(panel).Single(b=>Equals(b.Content,"Запоминать громкость"));
  memoryButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(SavedLevels(test.p)[key]==35&&SavedLevels(test.draft)[key]==35,"сохранение и черновик");
  test.RememberMixerLevel(key,0);check(SavedLevels(test.p)[key]==0,"ноль");
  test.RememberMixerLevel(key,100);test.RememberMixerLevel(key,120);
  check(SavedLevels(test.p.Copy())[key]==100&&SavedLevels(test.p.Appearance()).Count==0,"границы и экспорт оформления");
  memoryButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(SavedLevels(test.p).Count==0&&SavedLevels(test.draft).Count==0,"отключение запоминания");
  Inspect<Button>(panel).Single(b=>Equals(b.ToolTip,"Вывод · Наушники")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  check(returned,"возврат к микшеру");
  Console.WriteLine("PASS: mixer peaks, output identity, memory opt-in and one-time session restore");
 }
}
