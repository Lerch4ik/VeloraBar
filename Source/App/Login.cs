using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Win32;

internal sealed partial class Aura {
 const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string PortableRun="VeloraBarPortable";
 static string LoginCommand(string path){return "\""+path+"\" -Login";}
 static bool Matches(RegistryKey key,string name,string path){
  return key!=null&&String.Equals(key.GetValue(name) as string,LoginCommand(path),StringComparison.OrdinalIgnoreCase);
 }
 // Preserve the name, including Startup Apps' enabled/disabled decision, across ZIP updates.
 static string PortableName(RegistryKey key,string path){
  if(key==null||Matches(key,PortableRun,path))return PortableRun;
  foreach(string name in key.GetValueNames()){
   int build;
   if(name.StartsWith("VeloraBar",StringComparison.Ordinal)&&int.TryParse(name.Substring("VeloraBar".Length),out build)
      &&build>=128&&Matches(key,name,path))return name;
  }
  return PortableRun;
 }
 static string RunName(RegistryKey key){return Installed?"VeloraBarInstalled":PortableName(key,Exe);}
 static bool Startup {
  get{using(var key=Registry.CurrentUser.OpenSubKey(RunPath))return Matches(key,RunName(key),Exe);}
  set{using(var key=Registry.CurrentUser.CreateSubKey(RunPath)){
   var name=RunName(key);
   if(value){
    string command=LoginCommand(Exe);
    if(command.Length>260)throw new IOException("Для автозапуска перенеси папку VeloraBar по более короткому пути.");
    key.SetValue(name,command);
    if(!Matches(key,name,Exe))throw new IOException("Не удалось сохранить автозапуск.");
   }else if(Matches(key,name,Exe))key.DeleteValue(name,false);
  }}
 }
 static bool LoginDisabled(){
  try{
   using(var run=Registry.CurrentUser.OpenSubKey(RunPath))
   using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run")){
    var data=key==null?null:key.GetValue(RunName(run)) as byte[];
    return data!=null&&data.Length>=4&&(data[0]==3||data[0]==7);
   }
  }catch{return false;}
 }
 static void TransferLogin(RegistryKey key,string previous,string current){
  if(key==null||String.IsNullOrEmpty(previous))return;
  string name=PortableName(key,previous);
  if(!Matches(key,name,previous)||Matches(key,PortableName(key,current),current))return;
  var command=LoginCommand(current);
  if(command.Length>260)throw new IOException("Слишком длинный путь для автозапуска.");
  key.SetValue(name,command);
 }
 async Task WaitForDesktop(){
  IntPtr previous=IntPtr.Zero;
  for(int n=0;n<360&&!ending;n++){
   var bar=AuraShell.Taskbar();
   if(bar!=IntPtr.Zero&&(!loginLaunch||bar==previous)){
    foreach(var display in AuraDesk.Displays())
     if((display.Flags&1)!=0&&display.Right>display.Left&&display.Bottom>display.Top)return;
   }
   previous=bar;
   await Task.Delay(250);
  }
  if(!ending)throw new IOException("Проводник Windows не подготовил панель задач или основной экран за 90 секунд.");
 }
}
