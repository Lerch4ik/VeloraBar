using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal sealed partial class Aura {
 static readonly string Dir=AppDomain.CurrentDomain.BaseDirectory;
 static readonly string State=Path.Combine(Profile.Home,"shell-state.json");
 static readonly string Sid=WindowsIdentity.GetCurrent().User.Value;
 static readonly string Signal=@"Local\AuraDesktop-Return-"+Sid;
 static readonly string Exe=Path.Combine(Dir,"VeloraBar.exe");
 static readonly string DepthFile=Path.Combine(Profile.Home,"depth-clock.xml");
 static readonly uint Pid=(uint)Process.GetCurrentProcess().Id;
 static readonly uint AppBar=AuraShell.RegisterWindowMessage("AuraDesktop.AppBar"),ShellMsg=AuraShell.RegisterWindowMessage("SHELLHOOK"),Explorer=AuraShell.RegisterWindowMessage("TaskbarCreated");
 static readonly string RunValue="VeloraBar128";
 static readonly string LoginCommand="\""+Exe+"\" -Login";
 static bool Startup {
  get{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))return key!=null&&(string)key.GetValue(RunValue)==LoginCommand;}
  set{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
   if(value)key.SetValue(RunValue,LoginCommand);else if((string)key.GetValue(RunValue)==LoginCommand)key.DeleteValue(RunValue,false);
  }}
 }
 static void Error(string s){MessageBox.Show(s,"VeloraBar · 128",MessageBoxButton.OK,MessageBoxImage.Warning);}
 static void Log(Exception e){try{var f=Path.Combine(Profile.Home,"native.log");if(File.Exists(f)&&new FileInfo(f).Length>98304)File.Delete(f);File.AppendAllText(f,DateTime.Now+" "+e+"\r\n");}catch{}}
 static void Open(string file,string args=""){try{Process.Start(new ProcessStartInfo(file,args){UseShellExecute=true});}catch(Exception e){Error(e.Message);}}
 static bool ReturnRunning(){EventWaitHandle ev;if(!EventWaitHandle.TryOpenExisting(Signal,out ev))return false;using(ev)return ev.Set();}
 static void RestorePrevious(){
  if(!File.Exists(State))return;
  var snapshot=File.ReadAllText(State);
  var m=(Map)Profile.Json.DeserializeObject(snapshot);
  var state=Convert.ToInt32(m["taskbarState"]);
  if(state<0||state>3)throw new InvalidDataException();
  try{using(var parent=Process.GetProcessById(Convert.ToInt32(m["processId"]))){
   if(parent.StartTime.ToUniversalTime().Ticks==Convert.ToInt64(m["startedTicks"])&&!parent.HasExited)throw new IOException("Закрой работающую VeloraBar перед восстановлением.");
  }}catch(ArgumentException){}
  AuraShell.Restore(state,Convert.ToBoolean(m["wasVisible"]));
  Guid token;
  if(Guid.TryParseExact(Profile.Get(m,"token"),"N",out token)){
   var marker=State+"."+token.ToString("N")+".icons";
   if(File.Exists(marker)){if(AuraDesk.DesktopIconState()==0)AuraDesk.ToggleDesktopIcons();File.Delete(marker);}
  }
  if(File.Exists(State)&&File.ReadAllText(State)==snapshot)File.Delete(State);
 }
 [STAThread] static int Main(string[] args){
  try{
   // Even without an app.config let Windows negotiate TLS for HTTPS.
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.SystemDefault;
   if(args.Contains("-Test"))return SelfCheck();
   if(args.Contains("-Install")){Install();return 0;}
   WaitForPrevious(args);
   AuraNative.EnableDpi();
   if(args.Contains("-Login")&&!Startup)return 0;
   if(args.Contains("-Restore")){
    Startup=false;
    if(ReturnRunning())return 0;
    if(File.Exists(State))RestorePrevious();else AuraShell.Restore(AuraShell.State(),true);
    return 0;
   }
   if(args.Contains("-SwitchPanel")&&ReturnRunning()){Startup=false;return 0;}
   bool created;
   using(var gate=new Mutex(true,@"Local\AuraDesktop-"+Sid,out created)){
    if(!created){if(!args.Contains("-Login"))Error("VeloraBar уже работает. Сначала закрой предыдущую версию.");return 0;}
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    var host=new Aura{demo=args.Contains("-Demo"),enableLogin=args.Contains("-SwitchPanel")};
    if(args.Contains("-WindowsPanel")&&!host.demo)host.p.data["WindowsPanel"]=true;
    app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;Log(e.Exception);host.Quit();Error(e.Exception.Message);};
    app.Startup+=async (s,e)=>{try{await host.Start();}catch(Exception ex){Log(ex);host.Quit();Error(ex.Message);}};
    app.SessionEnding+=(s,e)=>host.Quit();
    try{return app.Run();}finally{host.Quit();}
   }
  }catch(Exception e){Log(e);Error(e.Message);return 1;}
 }
 static string[] RuntimeFiles(){
  var files=new[]{"VeloraBar.exe","VeloraGuard.exe","Panel.xaml","Depth.xaml","Theme.xaml","Start.cmd","WindowsPanel.cmd","Restore.cmd","Switch.cmd","Demo.cmd","Check.cmd","README.txt"};
  return files;
 }
 static void Install(){
  var target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VeloraBar","beta128");
  if(Directory.Exists(target))throw new IOException("Папка уже существует. Запусти установленную версию из "+target);
  if(MessageBox.Show("Установить VeloraBar в "+target+" и создать ярлык в меню «Пуск»?","VeloraBar",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  var files=RuntimeFiles();
  foreach(var name in files)if(!File.Exists(Path.Combine(Dir,name)))throw new FileNotFoundException(name);
  string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"VeloraBar 128.lnk");
  if(File.Exists(link))throw new IOException("Ярлык уже существует.");
  Directory.CreateDirectory(target);
  foreach(var name in files)File.Copy(Path.Combine(Dir,name),Path.Combine(target,name));
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=Path.Combine(target,"VeloraBar.exe");shortcut.WorkingDirectory=target;shortcut.Save();
  MessageBox.Show("Готово. Для проверки запусти Demo.cmd из "+target,"VeloraBar");
 }
 Profile p=Profile.Load(),draft;
 Profile C{get{return draft??p;}}
 bool demo,enableLogin,ending,armed,ready,game,positioning,autoIcons;
 int saved;
 bool wasVisible;
 string snapshot,iconMark;
 void MarkIcons(bool hidden){
  autoIcons=hidden;
  if(iconMark==null)return;
  try{
   if(hidden)File.WriteAllText(iconMark,"1");else if(File.Exists(iconMark))File.Delete(iconMark);
  }catch(Exception e){Log(e);}
 }
 Process guard;
 EventWaitHandle exit;
 RegisteredWaitHandle exitWait;
 readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
 readonly List<Bar> bars=new List<Bar>();
 readonly Dictionary<string,Timing> times=new Dictionary<string,Timing>();
 readonly Dictionary<string,DispatcherTimer> jobs=new Dictionary<string,DispatcherTimer>();
 readonly AuraUsage memory=new AuraUsage();
 readonly Stopwatch life=Stopwatch.StartNew();
 IntPtr active;
 Window settings;
 void Defer(string id,double ms,Action action,bool replace=false){
  if(ending)return;
  DispatcherTimer old;
  if(jobs.TryGetValue(id,out old)){if(!replace)return;old.Stop();}
  var t=new DispatcherTimer(DispatcherPriority.Background,ui){Interval=TimeSpan.FromMilliseconds(Math.Max(1,ms))};
  t.Tick+=delegate{t.Stop();jobs.Remove(id);if(ending)return;
   var start=life.Elapsed.TotalMilliseconds;
   action();
   Timing timing;if(!times.TryGetValue(id,out timing))times[id]=timing=new Timing();
   timing.Add(life.Elapsed.TotalMilliseconds-start);
  };jobs[id]=t;t.Start();
 }
 void Post(Action a){if(!ending&&!ui.HasShutdownStarted)ui.BeginInvoke(new Action(()=>{if(!ending)a();}));}
 void Save(){if(!demo&&draft==null)Defer("Сохранение",350,Write,true);}
 void Write(){if(!demo)try{p.Save();}catch(Exception ex){Log(ex);Error("Не удалось записать профиль. "+ex.Message);}}
 async Task Start(){
  if(!demo){
   Directory.CreateDirectory(Profile.Home);
   for(int i=0;i<60&&AuraShell.Taskbar()==IntPtr.Zero&&!ending;i++)await Task.Delay(150);
   if(ending)return;
   if(AuraShell.Taskbar()==IntPtr.Zero)throw new IOException("Проводник Windows не запущен.");
   RestorePrevious();
  }
  windowsPanel=p.WindowsPanel;
  if(!demo&&!windowsPanel)PrepareTray();
  var main=new Bar(this,AuraDesk.Displays().First(m=>(m.Flags&1)!=0));bars.Add(main);
  if(!demo){
   var taskbar=AuraShell.Taskbar();saved=AuraShell.State();wasVisible=AuraShell.IsWindowVisible(taskbar);
   var stamp=Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
   string token=Guid.NewGuid().ToString("N"),flag=Path.Combine(Path.GetTempPath(),"aura-watchdog-"+token+".ready");
   iconMark=State+"."+token+".icons";
   snapshot=Profile.Json.Serialize(new{processId=Pid,startedTicks=stamp,auraHandle=main.h.ToInt64(),taskbarState=saved,wasVisible=wasVisible,token});
   using(var stream=new StreamWriter(new FileStream(State,FileMode.CreateNew,FileAccess.Write,FileShare.None)))stream.Write(snapshot);
   guard=Process.Start(new ProcessStartInfo(Path.Combine(Dir,"VeloraGuard.exe"),String.Join(" ",new object[]{Pid,stamp,main.h.ToInt64(),saved,wasVisible?1:0,token})){UseShellExecute=false});
   guard.EnableRaisingEvents=true;
   guard.Exited+=delegate{Post(()=>{if(armed){Quit();Error("Защита панели завершилась. Возвращена панель Windows.");}});};
   for(int i=0;i<100&&!File.Exists(flag)&&!guard.HasExited&&!ending;i++)await Task.Delay(50);
   if(ending)return;
   if(guard.HasExited||!File.Exists(flag))throw new IOException("Защита панели не готова. Запуск отменён.");
   memory.Include(guard.Id,guard.StartTime.ToUniversalTime().Ticks);
   exit=new EventWaitHandle(false,EventResetMode.AutoReset,Signal);
   exitWait=ThreadPool.RegisterWaitForSingleObject(exit,(o,t)=>Post(Quit),null,-1,true);
   armed=true;
   if(windowsPanel)AuraShell.ShowPrimary();
   else{AuraShell.SetState(saved|1);AuraShell.HidePrimary();}
  }
  ready=true;
  AuraNative.IconsReady=()=>Post(CollectIcons);
  InitHooks();WatchPanels();Motion();UpdateWall();Idle();
  Defer("Подготовка Пуска",2400,()=>{if(!game&&!windowsPanel&&C.On("AuraStart"))IndexLaunch();});
  if(!p.data.ContainsKey("pins"))try{ImportPins(p);}catch(Exception e){Log(e);}
  Displays();UpdateActive();Tasks(true);Clock();Safety();
  if(enableLogin&&armed)Startup=true;
  if(!demo&&File.Exists(DepthFile))try{AuraDepth.Restore(DepthFile);}catch(Exception ex){Log(ex);}
  try{System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged+=NetworkForWeather;}catch(Exception e){Log(e);}
  StartMedia();ScanDevices();Weather();Report();
  if(!demo&&!checking){
   try{CompleteUpdate();}catch(Exception e){Log(e);Error("VeloraBar обновлена. Проверь ярлык и автозапуск в настройках.");}
   Defer("Что нового",450,()=>{try{Directory.CreateDirectory(Profile.Home);ReleaseNotes(true);}catch(Exception e){Log(e);}});
  }
 }
 void Quit(){
  if(ending)return;
  ending=true;ready=false;if(toast!=null)toast.Close();CloseLauncher();if(trayCancel!=null)trayCancel.Cancel();
  try{System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged-=NetworkForWeather;}catch(Exception e){Log(e);}
  foreach(var timer in jobs.Values)timer.Stop();
  try{Unhook();}catch(Exception ex){Log(ex);}
  if(exitWait!=null)exitWait.Unregister(null);
  if(exit!=null)exit.Close();
  foreach(var b in bars.ToArray())try{b.Dispose();}catch(Exception ex){Log(ex);}
  bool restored=!armed;
  try{if(armed){if(!windowsPanel)AuraShell.Restore(saved,wasVisible);restored=true;}}catch(Exception ex){Log(ex);}
  if(autoIcons)try{if(AuraDesk.DesktopIconState()==0)AuraDesk.ToggleDesktopIcons();MarkIcons(false);}catch(Exception ex){Log(ex);}
  if(restored&&snapshot!=null&&File.Exists(State))try{if(File.ReadAllText(State)==snapshot)File.Delete(State);}catch{}
  if(armed)Write();
  try{CloseCard();StopMedia();AuraAudio.Close();AuraDepth.Stop();AuraNative.StopIcons();}catch(Exception ex){Log(ex);}
  if(guard!=null)guard.Dispose();
  Application.Current.Shutdown();
 }
 readonly Queue<long> idleSamples=new Queue<long>();
 bool idlePrivate;
 string Budget(){
  if(idleSamples.Count<3)return "Идёт замер в простое. Оставь панель без открытых меню на три минуты.";
  double avg=idleSamples.Average()/1048576d,peak=idleSamples.Max()/1048576d;
  return String.Format("Без открытых меню · {0} замеров\r\nВ среднем {1:F1} МБ    ·    пик {2:F1} МБ\r\n{3}",idleSamples.Count,avg,peak,idlePrivate?"Частная физическая память":"Рабочий набор с общими страницами");
 }
 static double MemoryMB(long bytes){return bytes<0?-1:bytes/1048576d;}
 void Report(){
  bool valid=memory.Sample();
  if(valid&&!demo&&life.Elapsed.TotalSeconds>=45&&settings==null&&card==null&&!game&&!playing){
   if(idlePrivate!=memory.IsPrivate)idleSamples.Clear();
   idlePrivate=memory.IsPrivate;
   idleSamples.Enqueue(memory.DisplayTotal);while(idleSamples.Count>10)idleSamples.Dequeue();
  }
  if(!demo)try{
   var path=Path.Combine(Profile.Home,"memory128.csv");
   if(!File.Exists(path)||new FileInfo(path).Length>131072)File.WriteAllText(path,"utc,uptime_sec,main_ws_mb,main_private_mb,total_ws_mb,total_private_mb,cpu_percent,settings_open,card_open,playing,game\r\n");
   File.AppendAllText(path,string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:O},{1:F0},{2:F1},{3:F1},{4:F1},{5:F1},{6:F2},{7},{8},{9},{10}\r\n",DateTime.UtcNow,life.Elapsed.TotalSeconds,MemoryMB(memory.MainBytes),MemoryMB(memory.MainPrivateBytes),MemoryMB(memory.TotalBytes),MemoryMB(memory.PrivateBytes),memory.Cpu,settings!=null?1:0,card!=null?1:0,playing?1:0,game?1:0));
  }catch(Exception ex){Log(ex);}
  Defer("Память",60000,Report);
 }
}
