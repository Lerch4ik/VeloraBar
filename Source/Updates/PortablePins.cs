using System;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 // Portable updates unpack to a new folder. Move only direct references to
 // the old executable. A separately installed copy may have the same name.
 static bool MigratePortablePins(Profile profile,string previous,string current){
  if(!Profile.SafePin(previous)||!MatchesShortcut(previous,previous)||!Profile.SafePin(current)||
     String.Equals(previous,current,StringComparison.OrdinalIgnoreCase))return false;
  bool changed=false;
  foreach(string key in new[]{"pins","launcherPins"}){
   foreach(var pin in Profile.List(profile.data,key).OfType<Map>()){
    if(!MatchesShortcut(Profile.Get(pin,"path"),previous))continue;
    pin["path"]=current;
    if(key=="launcherPins"){
     pin.Remove("fileId");
     pin["target"]=DirectStartTarget(current);
     if(MatchesShortcut(Profile.Get(pin,"windowsPin"),previous))pin["windowsPin"]=current;
    }
    changed=true;
   }
  }
  if(!changed)return false;
  foreach(string key in new[]{"layoutOrder","launcherOrder","windowsStartSeen"}){
   var records=Profile.List(profile.data,key);
   for(int i=0;i<records.Length;i++){
    string value=records[i] as string;
    if(key=="layoutOrder"&&String.Equals(value,Profile.Id(previous),StringComparison.OrdinalIgnoreCase))records[i]=Profile.Id(current);
    if(key=="launcherOrder"&&String.Equals(value,"A:"+previous,StringComparison.OrdinalIgnoreCase))records[i]="A:"+current.ToUpperInvariant();
    if(key=="windowsStartSeen"){
     if(MatchesShortcut(value,previous))records[i]=current;
     if(value=="target:"+DirectStartTarget(previous))records[i]="target:"+DirectStartTarget(current);
    }
   }
  }
  return true;
 }
}
