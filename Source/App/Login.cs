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
 static readonly string LoginRecord=Path.Combine(Profile.Home,"last-login.txt");
 static void RecordLogin(string status){
  try{
   Directory.CreateDirectory(Profile.Home);
   File.WriteAllText(LoginRecord,DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")+" · "+UpdatePackage.CurrentVersion+
    (Installed?" · установка":" · ZIP")+" · "+status);
  }catch(Exception e){Log(e);}
 }
 static string LastLogin(){
  try{if(File.Exists(LoginRecord))return File.ReadAllText(LoginRecord);}
  catch(IOException){}catch(UnauthorizedAccessException){}
  return "Запуск при входе пока не зарегистрирован в журнале.";
 }
 sealed class DesktopProbe {
  IntPtr bar;
  AuraDesk.Display prior;
  int consecutive;
  internal bool Accept(IntPtr current,AuraDesk.Display display,bool login){
   if(current==IntPtr.Zero||(display.Flags&1)==0||display.Right<=display.Left||display.Bottom<=display.Top||
      display.WorkRight<=display.WorkLeft||display.WorkBottom<=display.WorkTop){
    consecutive=0;return false;
   }
   if(current!=bar||!display.Equals(prior))consecutive=0;
   bar=current;prior=display;
   return ++consecutive>=(login?4:1);
  }
 }
 void ConfirmLogin(){
  if(ending)return;
  if(bars.Exists(b=>b.primary&&!b.closed&&b.Positioned)){
   RecordLogin("Запуск выполнен");return;
  }
  if(life.ElapsedMilliseconds<180000)Defer("Состояние автозапуска",700,ConfirmLogin);
  else RecordLogin("Панель не получила место на экране");
 }
 static bool PlacementRetry(bool login,long elapsed){
  return login&&elapsed>=0&&elapsed<15000;
 }
 async Task<AuraDesk.Display> WaitForDesktop(){
  var probe=new DesktopProbe();
  var timer=System.Diagnostics.Stopwatch.StartNew();
  bool restored=false;
  while(!ending&&timer.ElapsedMilliseconds<90000){
   var bar=AuraShell.Taskbar();
   var display=System.Linq.Enumerable.FirstOrDefault(AuraDesk.Displays(),x=>(x.Flags&1)!=0);
   if(probe.Accept(bar,display,loginLaunch)){
    // Restoration can restart Explorer or change the work area. Sample again
    // afterwards, and use the exact validated screen when creating the bar.
    if(restored)return display;
    try{
     if(RestorePrevious()){
      restored=true;
      if(!loginLaunch&&bar==AuraShell.Taskbar())return display;
     }
    }catch(IOException ex){
     if(!loginLaunch||(ex.HResult&65535)!=32&&(ex.HResult&65535)!=33)throw;
    }
   }
   await Task.Delay(250);
  }
  if(ending)return new AuraDesk.Display();
  throw new IOException("Проводник Windows не подготовил панель задач или основной экран за 90 секунд.");
 }
}
