using System;
using System.IO;
using Microsoft.Win32;

internal sealed partial class Aura {
 static void CheckLogin(){
  var testLink=Environment.GetEnvironmentVariable("VELORA_TEST_LINK");
  if(Environment.GetEnvironmentVariable("VELORA_PACKAGE_RUNNER")=="github-hosted"&&testLink!=null){
   string arguments;
   var target=ReadLinkTarget(testLink,out arguments);
   if(!Installed||!MatchesShortcut(target,Exe)||!String.IsNullOrEmpty(arguments))
    throw new InvalidDataException("Installed "+Installed+" / shortcut "+target+" / expected "+Exe);
  }
  var probe=new DesktopProbe();
  var display=new AuraDesk.Display{Flags=1,Right=1920,Bottom=1080,WorkRight=1920,WorkBottom=1020};
  var first=new IntPtr(21);var second=new IntPtr(22);
  if(probe.Accept(IntPtr.Zero,display,true)||probe.Accept(first,new AuraDesk.Display(),true)||
     probe.Accept(first,display,true)||probe.Accept(first,display,true)||probe.Accept(first,display,true)||
     probe.Accept(second,display,true))throw new InvalidDataException("Premature shell registration");
  display.WorkBottom=1030;
  if(probe.Accept(second,display,true)||probe.Accept(second,display,true)||probe.Accept(second,display,true)||
     !probe.Accept(second,display,true)||!probe.Accept(first,display,false))
   throw new InvalidDataException("Display stability after restart");
  if(!PlacementRetry(true,14999)||PlacementRetry(true,15000)||PlacementRetry(false,1))
   throw new InvalidDataException("Unbounded shell retry");
  // Use an isolated test key, never the real Startup list.
  string testKey=@"Software\VeloraBarCheck-"+Guid.NewGuid().ToString("N");
  string old=@"C:\Мои файлы\VeloraBar.exe",current=@"D:\Моя панель\VeloraBar.exe";
  try{
   using(var run=Registry.CurrentUser.CreateSubKey(testKey)){
    foreach(string id in new[]{PortableRun,"VeloraBar129"}){
     run.SetValue(id,LoginCommand(old));TransferLogin(run,old,current);
     if(!Matches(run,id,current)||PortableName(run,current)!=id)throw new InvalidDataException("Login path");
     run.DeleteValue(id);
    }
    TransferLogin(run,old,current);
    if(run.ValueCount!=0)throw new InvalidDataException("Disabled login was enabled");
   }
  }finally{Registry.CurrentUser.DeleteSubKey(testKey,false);}
  Console.WriteLine("PASS: logon shell readiness, changed display, Explorer restart, retry limits and startup command migration");
 }
}
