using System;
using System.IO;
internal sealed partial class Aura {
 void CheckProfiles(){
  var f=new Profile("{}");
  f.options["City"]="private";f.options["BarHeight"]=72;f.options["Skin"]=2;
  f.studio["aux:independent"]=true;f.InitializeScreen("aux");
  f.studio["aux:look:BarHeight"]=52;f.studio["aux:look:Material"]=2;
  if(!StoreStyle(f,"Home")||StoreStyle(f," home ")||StoreStyle(f,"  "))throw new InvalidDataException("Profile name");
  f.ResetAppearance();f.options["City"]="another";
  if(!StoreStyle(f,"Work"))throw new InvalidDataException("Profile creation");
  var loaded=f.Copy();
  var rows=SavedStyles(loaded);
  string style=Profile.Get(rows[0],"style");
  if(style.Contains("private")||style.Contains("appearanceProfiles"))throw new InvalidDataException("Profile isolation");
  UseStyle(loaded,rows[0]);
  if(loaded.Look("aux").Height!=52||loaded.Look("aux").Material!=2||loaded.Look("main").Height!=72||loaded.Look("main").Material!=0||
   Profile.Get(loaded.options,"City")!="another")throw new InvalidDataException("Monitor profiles");
  loaded.studio["aux:independent"]=false;
  if(loaded.Look("aux").Height!=72)throw new InvalidDataException("Link display");
  UseStyle(loaded,rows[1]);
  if(loaded.Look("aux").Height!=64||SavedStyles(loaded).Length!=2||AutoDensity(.5,1)>=.5||AutoDensity(.5,2)<=.5)
   throw new InvalidDataException("Reset defaults and dynamic density");
  Console.WriteLine("PASS: named styles, linked and independent monitor appearance, dynamic background");
 }
}
