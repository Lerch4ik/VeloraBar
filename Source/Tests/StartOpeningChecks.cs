using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

internal sealed partial class Aura {
 bool measuringStart;
 // Measure synchronous work through Show + layout. The compositor, animation,
 // physical keyboard and Windows shell workers are outside this measurement.
 void CheckStartOpening(Bar bar,BitmapSource artwork){
  var previous=p;var previousDraft=draft;var previousApps=catalog;
  try{
   measuringStart=true;p=new Profile("{}");draft=null;
   p.options["RecentApps"]=false;p.options["SmartFolders"]=false;
   catalog=Enumerable.Range(0,400).Select(i=>new Entry{title="Пример "+i.ToString("000"),path=@"C:\StartTiming"+i+".lnk"}).ToList();
   p.data["launcherPins"]=catalog.Take(24).Select(StoreEntry).ToArray();
   foreach(var app in catalog.Take(48))launchIcons[LaunchIconKey(app.path)]=artwork;
   foreach(int section in new[]{0,1}){
    p.options["StartSection"]=section;
    var elapsed=new List<double>();
    for(int i=0;i<8;i++){
     var watch=Stopwatch.StartNew();
     ToggleLauncher(bar,life.ElapsedMilliseconds);
     watch.Stop();
     if(i>0)elapsed.Add(watch.Elapsed.TotalMilliseconds);
     if(launcher==null||!launcher.IsVisible||Inspect<Button>(launcher).Count(b=>((b.ToolTip as string)??"").StartsWith("Пример "))<24)
      throw new InvalidDataException("Пуск · не видны закреплённые приложения");
     if(i==7){
      ui.Invoke(System.Windows.Threading.DispatcherPriority.ContextIdle,new Action(()=>{}));
      launcher.UpdateLayout();
      if(!lastStartTiming.Contains("Win")||Inspect<Button>(launcher).Count(b=>((b.ToolTip as string)??"").StartsWith("Пример "))!=(section==1?72:24))
       throw new InvalidDataException("Пуск · список приложений после первого кадра");
     }
     CloseLauncher();
    }
    elapsed.Sort();
    Console.WriteLine("START section={0} pins=24 catalog=400 median={1:F2}ms n={2}",section,elapsed[elapsed.Count/2],elapsed.Count);
   }
  }finally{
   CloseLauncher();measuringStart=false;
   foreach(var app in catalog.Take(48))launchIcons.Remove(LaunchIconKey(app.path));
   catalog=previousApps;p=previous;draft=previousDraft;
  }
 }
}
