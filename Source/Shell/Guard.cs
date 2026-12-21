using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;

// No polling and no PowerShell host. Signal readiness only after acquiring
// a handle to this exact instance of Aura.
internal static class AuraGuard {
 static int Main(string[] args) {
  try {
   if(args.Length!=6)return 2;
   int pid=int.Parse(args[0],CultureInfo.InvariantCulture);
   long ticks=long.Parse(args[1],CultureInfo.InvariantCulture);
   IntPtr handle=new IntPtr(long.Parse(args[2],CultureInfo.InvariantCulture));
   int state=int.Parse(args[3],CultureInfo.InvariantCulture);
   bool visible=args[4]=="1";
   Guid token=Guid.ParseExact(args[5],"N");
   string ready=Path.Combine(Path.GetTempPath(),"aura-watchdog-"+token.ToString("N")+".ready");
   string saved=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AuraDesktop","shell-state.json");
   using(Process parent=Process.GetProcessById(pid)){
    if(parent.StartTime.ToUniversalTime().Ticks!=ticks || parent.HasExited)return 3;
    string snapshot=File.ReadAllText(saved);
    File.WriteAllText(ready,"ready");
    try {
     parent.WaitForExit();
     if(!File.Exists(saved) || File.ReadAllText(saved)!=snapshot)return 0;
     try { AuraShell.Remove(handle); } catch {}
     bool restored=AuraShell.Restore(state,visible);
     var mark=saved+"."+token.ToString("N")+".icons";
     if(File.Exists(mark)){
      if(AuraDesk.DesktopIconState()==0)AuraDesk.ToggleDesktopIcons();
      File.Delete(mark);
     }
     if(restored&&File.Exists(saved)&&File.ReadAllText(saved)==snapshot)File.Delete(saved);
    } finally {File.Delete(ready);}
   }
   return 0;
  }catch{return 1;}
 }
}
