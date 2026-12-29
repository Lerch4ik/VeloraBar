using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using IPersistFile=System.Runtime.InteropServices.ComTypes.IPersistFile;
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
  using(var key=Registry.CurrentUser.OpenSubKey(RunPath,true))TransferLogin(key,previousExe,Exe);
  var downloads=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
   "{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
  UpdatePortableLinks(previousExe,Exe,Environment.GetFolderPath(Environment.SpecialFolder.Programs),
   Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
   downloads??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"),
   Path.GetDirectoryName(previousExe));
 }
 // Load the existing Unicode shell link without resolving it. Editing the
 // same object retains arguments, descriptions, hotkeys and custom icons.
 static bool UpdatePortableLink(string file,string previous,string current){
  if((File.GetAttributes(file)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;
  var link=(IStartLink)(object)new ShellLinkObject();
  try{
   var storage=(IPersistFile)link;
   storage.Load(file,0);
   var text=new StringBuilder(2048);
   link.GetPath(text,text.Capacity,IntPtr.Zero,4);
   string target=Environment.ExpandEnvironmentVariables(text.ToString());
   if(MatchesShortcut(target,current))return true;
   if(!MatchesShortcut(target,previous))return false;
   text.Clear();link.GetWorkingDirectory(text,text.Capacity);
   string folder=Environment.ExpandEnvironmentVariables(text.ToString()).TrimEnd('\\','/');
   int index;
   text.Clear();link.GetIconLocation(text,text.Capacity,out index);
   string icon=Environment.ExpandEnvironmentVariables(text.ToString());
   link.SetPath(current);
   if(folder.Length==0||String.Equals(folder,Path.GetDirectoryName(previous),StringComparison.OrdinalIgnoreCase))
    link.SetWorkingDirectory(Path.GetDirectoryName(current));
   if(MatchesShortcut(icon,previous))link.SetIconLocation(current,index);
   storage.Save(file,true);
   return true;
  }finally{ReleaseStartObject(link);}
 }
 static void UpdatePortableLinks(string previous,string current,string programs,params string[] roots){
  bool found=false;
  foreach(string root in new[]{programs}.Concat(roots).Distinct(StringComparer.OrdinalIgnoreCase)){
   if(!Directory.Exists(root))continue;
   try{
    foreach(var file in Directory.EnumerateFiles(root,"*.lnk")){
     if(!file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))continue;
     try{
      if(UpdatePortableLink(file,previous,current)&&root==programs)found=true;
     }catch(Exception ex){Log(ex);}
    }
   }catch(Exception ex){Log(ex);}
  }
  if(found||!Directory.Exists(programs))return;
  // Leave the installer's name and any other portable copies alone. Move
  // without overwrite, even if a link was created while we were scanning.
  string path=Path.Combine(programs,"VeloraBar (Portable).lnk");
  for(int n=2;File.Exists(path)||Directory.Exists(path);n++)
   path=Path.Combine(programs,"VeloraBar (Portable "+n+").lnk");
  string temp=Path.Combine(programs,Guid.NewGuid().ToString("N")+".lnk");
  var link=(IStartLink)(object)new ShellLinkObject();
  try{
   link.SetPath(current);link.SetWorkingDirectory(Path.GetDirectoryName(current));
   ((IPersistFile)link).Save(temp,true);
   File.Move(temp,path);
  }finally{ReleaseStartObject(link);File.Delete(temp);}
 }
 internal static bool MatchesShortcut(string target,string previous){
  return !String.IsNullOrEmpty(previous)&&String.Equals(Path.GetFileName(previous),"VeloraBar.exe",StringComparison.OrdinalIgnoreCase)
   &&String.Equals(target,previous,StringComparison.OrdinalIgnoreCase);
 }
 internal static string UpdateError(Exception e,string stage){
  if(e is InvalidDataException||e is IOException)return e.Message;
  if(e is UnauthorizedAccessException)return "Нет доступа к папке обновления.";
  if(e is TaskCanceledException)return "GitHub не ответил вовремя. Повтори попытку.";
  System.Net.WebException web=null;
  for(Exception cause=e;cause!=null;cause=cause.InnerException){
   if(cause is System.Net.WebException)web=(System.Net.WebException)cause;
   if(cause is ArgumentException&&cause.Message.IndexOf("Protocol",StringComparison.OrdinalIgnoreCase)>=0)
    return "Windows отклонила протокол TLS. Проверь обновления .NET Framework.";
  }
  if(e is System.Net.Http.HttpRequestException||web!=null){
   if(web!=null)switch(web.Status){
    case System.Net.WebExceptionStatus.NameResolutionFailure:return "Не удалось найти адрес GitHub. Проверь DNS.";
    case System.Net.WebExceptionStatus.ReceiveFailure:return "Соединение с GitHub оборвалось при получении данных.";
    case System.Net.WebExceptionStatus.TrustFailure:
    case System.Net.WebExceptionStatus.SecureChannelFailure:return "Не удалось проверить защищённое соединение с GitHub.";
   }
   return "Нет соединения с GitHub. Проверь сеть или прокси.";
  }
  if(stage=="проверка")return "Не удалось прочитать ответ GitHub.";
  return "Сбой на этапе «"+stage+"». Подробности в журнале.";
 }
 bool updating;
 Action requestRollback;
 Action resetChannel;
 static string PortableRoot{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VeloraBar");}}
 void BindUpdate(Window owner,Button button,TextBlock status,Action commit){
  Action readyForClick=delegate{
   var release=available;
   button.Content=release==null?"Проверить":"Обновиться";
   button.ToolTip=release==null?"Проверить наличие обновлений":"Установить "+release.Label+", сохранить настройки и перезапустить VeloraBar";
   button.IsEnabled=!demo&&!checking&&!updating;
  };
  refreshUpdate=delegate{
   readyForClick();
   status.ToolTip=null;
   status.Text=available==null?"Установлена последняя версия "+UpdatePackage.CurrentVersion:"Доступна версия "+available.Label;
  };
  resetChannel=delegate{
   lookup=null;announced=null;SetAvailable(null,false);readyForClick();
   status.Text="Канал изменён. Проверь обновления.";
  };
  owner.Closed+=delegate{refreshUpdate=null;requestRollback=null;resetChannel=null;};
  if(available==null)readyForClick();else refreshUpdate();
  Action<bool> run=async rollback=>{
   if(updating||ending||checking||demo||settings!=owner)return;
   bool testing=p.On("TestReleases",false);
   if(!rollback&&C.On("TestReleases",false)!=testing){status.Text="Сначала сохрани выбранный канал кнопкой «Готово».";return;}
   updating=true;button.IsEnabled=false;button.ToolTip=null;status.ToolTip=null;
   string stage="проверка";
   try{
    var release=available;
    if(rollback){
     button.Content="Поиск…";status.Text="Ищу предыдущий выпуск…";
     release=await Task.Run(()=>UpdatePackage.Latest(Installed,false,true));
     if(ending||settings!=owner)return;
     if(release==null){status.Text="Нет предыдущего совместимого выпуска.";return;}
     status.Text="Доступен возврат к "+release.Label;
     if(MessageBox.Show(owner,"Вернуться к VeloraBar "+release.Label+"? Программа перезапустится с настройками прежней версии. Настройки "+UpdatePackage.CurrentVersion+" останутся на этом ПК.","Возврат к предыдущему выпуску",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    }else if(release==null){
     button.Content="Проверяю…";status.Text="Ищу обновления на GitHub…";
     var request=LatestRelease();
     var result=await request;
     if(!ending&&lookup==request)SetAvailable(result,settings==owner);
     return;
    }
    if(!rollback)announced=release.Version;
    if(toast!=null&&toastKey==null)toast.Close();
    stage="загрузка";button.Content="Загрузка…";status.Text="Скачиваю версию "+release.Version;
    var root=PortableRoot;
    if(Installed){
     var setup=await Task.Run(()=>release.DownloadInstaller(Path.Combine(Profile.Home,"Updates")));
     if(ending||settings!=owner||!rollback&&C.On("TestReleases",false)!=testing){File.Delete(setup);return;}
     RecordPackage(setup,true);
     stage="сохранение настроек";commit();stage="запуск обновления";
     using(var installer=Process.Start(new ProcessStartInfo(setup,"/UPDATE="+Pid){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(setup)})){
      if(installer==null)throw new IOException("Не удалось запустить установщик.");
     }
     Quit();return;
    }
    var target=await Task.Run(()=>release.Download(root,RuntimeFiles()));
    if(ending||settings!=owner||!rollback&&C.On("TestReleases",false)!=testing){Directory.Delete(target,true);return;}
    stage="сохранение настроек";commit();stage="запуск обновления";
    RecordPackage(target,false);
    // 1.1.x accepts the portable handoff only with an older source ID.
    // 128 is the first protocol version. Only PID and path identify the old instance.
    int protocol=rollback?128:UpdatePackage.Build;
    string args="-Updated "+Pid+" "+protocol+" \""+Exe+"\"";
    using(var next=Process.Start(new ProcessStartInfo(Path.Combine(target,"VeloraBar.exe"),args){UseShellExecute=false,WorkingDirectory=target})){
     if(next==null)throw new IOException("Не удалось запустить обновление.");
    }
    Quit();
   }catch(Exception e){
    // A withdrawn or replaced asset must be checked again before retry.
    if(!rollback&&stage=="загрузка")available=null;
    Log(new Exception("Обновление VeloraBar · "+stage,e));
    if(!ending&&settings==owner){
     status.Text=UpdateError(e,stage);
     status.ToolTip=e.Message;
    }
   }finally{
    updating=false;
    if(!ending&&settings==owner)readyForClick();
    else if(!ending&&refreshUpdate!=null)refreshUpdate();
   }
  };
  requestRollback=()=>run(true);
  button.Click+=delegate{run(false);};
 }
 Window news;
 void ShowUpdateNotes(){
  try{Directory.CreateDirectory(Profile.Home);ReleaseNotes(true);}catch(Exception e){Log(e);}
 }
 bool FullscreenInUse(){
  var foreground=AuraNative.GetForegroundWindow();
  bool external=foreground!=IntPtr.Zero&&AuraNative.ProcessId(foreground)!=Pid;
  return bars.Any(b=>!b.closed&&(b.GameCoversMonitor()||external&&b.CoveredBy(foreground)));
 }
 void ReleaseNotes(bool automatic){
  if(news!=null){if(!automatic)news.Activate();return;}
  string marker=Path.Combine(Profile.Home,"seen-beta"+UpdatePackage.Build+".txt");
  if(automatic&&File.Exists(marker))return;
  if(automatic&&previousBuild==0&&!Directory.GetFiles(Profile.Home,"settings*.json").Any(x=>x!=Profile.FileName)){
   File.WriteAllText(marker,"first install");return;
  }
  if(automatic&&FullscreenInUse()){
   Defer("Что нового",2500,ShowUpdateNotes);
   return;
  }
  var w=news=Frame("Что нового в VeloraBar",436);
  w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
  if(!automatic&&settings!=null){w.Owner=settings;w.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
  var list=new StackPanel{Margin=new Thickness(22)};w.Content=list;
  Label(list,"VELORABAR     /     "+UpdatePackage.CurrentVersion,12,true).Foreground=Paint(Accent);
  Label(list,"Что нового",25,true);
  var notes=File.ReadAllLines(Path.Combine(Dir,"README.txt")).SkipWhile(x=>!x.StartsWith("Что изменилось в ")).Skip(1).TakeWhile(x=>!x.StartsWith("Из версии ")&&!x.StartsWith("Что изменилось в ")).Where(x=>x.Trim().Length>0);
  var body=new StackPanel();
  Child(list,new ScrollViewer{Content=body,MaxHeight=Math.Min(330,SystemParameters.WorkArea.Height*.48),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var note in notes)Label(body,note.TrimStart('•',' '),15).Margin=new Thickness(5,9,5,9);
  if(automatic&&!Installed&&!demo&&!checking&&!Startup&&!LoginDisabled()){
   var login=ActionButton(list,"Включить запуск при входе в Windows",()=>{Startup=true;w.Close();});
   login.ToolTip=Exe;login.Margin=new Thickness(0,12,0,0);
  }
  var ok=ActionButton(list,"Понятно",w.Close);ok.Background=Paint(Accent,.3);ok.Margin=new Thickness(0,14,0,0);
  w.Closed+=delegate{news=null;};
  w.ContentRendered+=delegate{try{File.WriteAllText(marker,"seen");}catch(Exception e){Log(e);}};
  w.Show();
 }
}
