using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

internal sealed partial class Aura {
 static int previousBuild;
 static string previousExe;
 static void WaitForPrevious(string[] args){
  if(args.Length!=4||args[0]!="-Updated")return;
  int pid,build;
  if(!int.TryParse(args[1],out pid)||pid<=0||!int.TryParse(args[2],out build)||build<128||build>=UpdatePackage.Build)return;
  try{
   using(var parent=Process.GetProcessById(pid)){
    if(parent.ProcessName!="VeloraBar"||!parent.WaitForExit(20000))throw new IOException("Закрой предыдущую VeloraBar и запусти новую версию ещё раз.");
   }
  }catch(ArgumentException){}
  previousBuild=build;previousExe=args[3];
 }
 static void CompleteUpdate(){
  if(previousBuild==0)return;
  using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
   var name="VeloraBar"+previousBuild;
   if(key!=null&&(string)key.GetValue(name)=="\""+previousExe+"\" -Login"){
    Startup=true;key.DeleteValue(name,false);
   }
  }
  var link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"VeloraBar.lnk");
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=shell.CreateShortcut(link);
  if(File.Exists(link)&&Path.GetFileName((string)shortcut.TargetPath)!="VeloraBar.exe")return;
  shortcut.TargetPath=Exe;shortcut.WorkingDirectory=Dir;shortcut.Save();
 }
 bool updating;
 async void UpdateAura(Window owner,Button button,TextBlock status,Action commit){
  if(updating||ending||checking||demo)return;
  updating=true;button.IsEnabled=false;button.Content="Проверяю…";
  status.Text="Поиск версии на GitHub";
  try{
   var release=await Task.Run(()=>UpdatePackage.Latest(Installed));
   if(ending||settings!=owner)return;
   if(release==null){status.Text="Установлена последняя версия";return;}
   button.Content="Загрузка…";status.Text="Устанавливаю beta "+release.Version;
   var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VeloraBar");
   if(Installed){
    var setup=await Task.Run(()=>release.DownloadInstaller(Path.Combine(root,"Updates")));
    if(ending||settings!=owner){File.Delete(setup);return;}
    commit();
    using(var installer=Process.Start(new ProcessStartInfo(setup,"/UPDATE="+Pid){UseShellExecute=false,WorkingDirectory=root})){
     if(installer==null)throw new IOException("Не удалось запустить установщик.");
    }
    Quit();return;
   }
   var target=await Task.Run(()=>release.Download(root,RuntimeFiles()));
   if(ending||settings!=owner){Directory.Delete(target,true);return;}
   commit();
   string args="-Updated "+Pid+" "+UpdatePackage.Build+" \""+Exe+"\"";
   using(var next=Process.Start(new ProcessStartInfo(Path.Combine(target,"VeloraBar.exe"),args){UseShellExecute=false,WorkingDirectory=target})){
    if(next==null)throw new IOException("Не удалось запустить обновление.");
   }
   Quit();
  }catch(Exception e){
   Log(e);
   if(!ending&&settings==owner){
    status.Text=e is IOException||e is InvalidDataException?e.Message:"Ошибка обновления. Проверь подключение к GitHub.";
    status.ToolTip=e.Message;
   }
  }finally{updating=false;if(!ending&&settings==owner){button.Content="Обновить";button.IsEnabled=true;}}
 }
 Window news;
 void ReleaseNotes(bool automatic){
  if(news!=null){news.Activate();return;}
  string marker=Path.Combine(Profile.Home,"seen-beta"+UpdatePackage.Build+".txt");
  if(automatic&&File.Exists(marker))return;
  if(automatic&&previousBuild==0&&!Directory.GetFiles(Profile.Home,"settings*.json").Any(x=>x!=Profile.FileName)){
   File.WriteAllText(marker,"first install");return;
  }
  var w=news=Frame("Что нового в VeloraBar",436);
  w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
  if(!automatic&&settings!=null){w.Owner=settings;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
  var list=new StackPanel{Margin=new Thickness(22)};w.Content=list;
  Label(list,"VELORABAR     /     BETA "+UpdatePackage.Build,12,true).Foreground=Paint(Accent);
  Label(list,"Что нового",25,true);
  var notes=File.ReadAllLines(Path.Combine(Dir,"README.txt")).SkipWhile(x=>!x.StartsWith("Что изменилось в beta ")).Skip(1).TakeWhile(x=>!x.StartsWith("Из beta ")).Where(x=>x.Trim().Length>0);
  var body=new StackPanel();
  Child(list,new ScrollViewer{Content=body,MaxHeight=Math.Min(330,SystemParameters.WorkArea.Height*.48),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var note in notes)Label(body,note.TrimStart('•',' '),15).Margin=new Thickness(5,9,5,9);
  var ok=ActionButton(list,"Понятно",w.Close);ok.Background=Paint(Accent,.3);ok.Margin=new Thickness(0,14,0,0);
  w.Closed+=delegate{news=null;};
  w.ContentRendered+=delegate{try{File.WriteAllText(marker,"seen");}catch(Exception e){Log(e);}};
  w.Show();
 }
}
