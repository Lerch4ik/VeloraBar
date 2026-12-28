#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
# Change preferences only on a disposable GitHub-hosted machine. Never run
# this probe as part of the installed app, local -Test or a self-hosted job.
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or
    $env:VELORA_PACKAGE_RUNNER -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'Power mode integration tests require a GitHub-hosted Windows runner.'
}
$source = Get-Content "$PSScriptRoot\..\Source\Widgets\LaptopPower.cs" -Raw -Encoding utf8
$probe = @'
public static class PowerProbe {
 public static void Run(bool ac){
  string label=ac?"AC":"DC";
  var initial=LaptopPower.Read(ac);
  Console.WriteLine("Power {0} legacy={1} configured={2} effective={3} error={4}",
   label,initial.Legacy,initial.Selected,initial.Effective,initial.Error);
  if(initial.Selected<0||initial.Error!=0||(!ac&&initial.Legacy)){
   Console.WriteLine("SKIP power "+label+" cannot restore an independent setting on this host");
   return;
  }
  var power=new LaptopPower(()=>ac);
  var other=LaptopPower.Read(!ac);
  try{
   for(int step=1;step<=3;step++){
    int mode=(initial.Selected+step)%3;
    string message=power.Select(mode).GetAwaiter().GetResult();
    var now=LaptopPower.Read(ac);
    Console.WriteLine("Power {0} request={1} configured={2} effective={3} message={4}",
     label,mode,now.Selected,now.Effective,message);
    if(message!=""||now.Selected!=mode)throw new Exception("Windows did not confirm "+label+" mode "+mode);
    if(!initial.Legacy&&other.Selected>=0&&LaptopPower.Read(!ac).Selected!=other.Selected)
     throw new Exception("Unexpected change to the opposite power source");
   }
  }finally{
   if(LaptopPower.Read(ac).Selected!=initial.Selected)
    power.Select(initial.Selected).GetAwaiter().GetResult();
   if(!initial.Legacy&&other.Selected>=0&&LaptopPower.Read(!ac).Selected!=other.Selected)
    new LaptopPower(()=>!ac).Select(other.Selected).GetAwaiter().GetResult();
   if(LaptopPower.Read(ac).Selected!=initial.Selected)throw new Exception("Power preference not restored");
  }
  Console.WriteLine("PASS: native power modes "+label+" and restored initial value");
 }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $probe)
[PowerProbe]::Run($true)
[PowerProbe]::Run($false)
