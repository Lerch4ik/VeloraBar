using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Collections.Generic;
public class AuraNative {
 [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(IntPtr window);
 [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(IntPtr window);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 public static string WindowClass(IntPtr window){
  var cls=new StringBuilder(128);
  return GetClassName(window,cls,cls.Capacity)>0?cls.ToString():"";
 }
 [StructLayout(LayoutKind.Sequential)] struct InputTime { public uint Size,Time; }
 [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref InputTime time);
 public static string Scene(bool detectBrowser){
  IntPtr window=GetForegroundWindow();
  var name=new StringBuilder(128);GetClassName(window,name,128);
  if(name.ToString()=="WorkerW" || name.ToString()=="Progman")return "Desktop";
  if(!detectBrowser)return "";
  switch(System.IO.Path.GetFileNameWithoutExtension(ProcessFile(ProcessId(window))).ToLowerInvariant()){
   case "chrome":case "msedge":case "browser":case "brave":case "opera":case "firefox":case "vivaldi":return "Browser";
  }
  return "";
 }
 public static uint IdleSeconds(){
  InputTime t=new InputTime{Size=8};
  return GetLastInputInfo(ref t)?unchecked((uint)Environment.TickCount-t.Time)/1000:0;
 }
 public static void ShellShortcut(int direction){
  if(GetAsyncKeyState(0x5B)<0 || GetAsyncKeyState(0x5C)<0 || GetAsyncKeyState(17)<0 || GetAsyncKeyState(18)<0)return;
  byte key=(byte)(direction==0?86:direction<0?37:39);
  keybd_event(91,0,0,UIntPtr.Zero);
  if(direction!=0)keybd_event(17,0,0,UIntPtr.Zero);
  keybd_event(key,0,1,UIntPtr.Zero);keybd_event(key,0,3,UIntPtr.Zero);
  if(direction!=0)keybd_event(17,0,2,UIntPtr.Zero);
  keybd_event(91,0,2,UIntPtr.Zero);
 }
 public static void TaskView(){
  if(GetAsyncKeyState(0x5B)<0 || GetAsyncKeyState(0x5C)<0)return;
  keybd_event(0x5B,0,0,UIntPtr.Zero);
  keybd_event(9,0,0,UIntPtr.Zero);
  keybd_event(9,0,2,UIntPtr.Zero);
  keybd_event(0x5B,0,2,UIntPtr.Zero);
 }

 [StructLayout(LayoutKind.Sequential)] public struct ImageSize { public int Width,Height; public ImageSize(int n){Width=n;Height=n;} }
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItemImageFactory { [PreserveSig] int GetImage(ImageSize size,uint flags,out IntPtr bitmap); }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)] static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);
 [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr bitmap);
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint rights,bool inherit,uint pid);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int length);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window,int command);
 [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window,uint flags);
 [DllImport("user32.dll")] static extern uint GetWindowLongW(IntPtr window,int index);
 [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
 [StructLayout(LayoutKind.Sequential)]
 struct GuiInfo {
  public uint size, flags;
  public IntPtr active, focus, capture, menu, move, caret;
  public int left, top, right, bottom;
 }
 [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
 [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[] layouts);
 [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessageW(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 static IntPtr InputTarget(IntPtr window) {
  uint pid;
  uint thread=GetWindowThreadProcessId(window,out pid);
  if(thread==0) return IntPtr.Zero;
  GuiInfo info=new GuiInfo();
  info.size=(uint)Marshal.SizeOf(typeof(GuiInfo));
  if(GetGUIThreadInfo(thread,ref info) && info.focus!=IntPtr.Zero &&
     GetAncestor(info.focus,2)==GetAncestor(window,2)) return info.focus;
  return window;
 }
 public static IntPtr CurrentLayout(IntPtr window) {
  uint pid;
  uint thread=GetWindowThreadProcessId(InputTarget(window),out pid);
  return thread==0 ? IntPtr.Zero : GetKeyboardLayout(thread);
 }
 public static string InputLanguage(IntPtr window) {
  IntPtr layout=CurrentLayout(window);
  if(layout==IntPtr.Zero) layout=GetKeyboardLayout(0);
  try {return System.Globalization.CultureInfo.GetCultureInfo((int)(layout.ToInt64() & 65535)).TwoLetterISOLanguageName.ToUpperInvariant();}
  catch(System.Globalization.CultureNotFoundException){return "??";}
 }
 public static bool LayoutChanged(IntPtr before,IntPtr now){
  return before!=IntPtr.Zero&&now!=IntPtr.Zero&&before!=now;
 }
 public static bool CanRetryLayout(bool sameOwner,bool sameWindow,bool focusChanged,IntPtr before,IntPtr now,IntPtr desired){
  return sameOwner&&sameWindow&&!focusChanged&&before!=IntPtr.Zero&&now==before&&desired!=IntPtr.Zero&&desired!=before;
 }
 public static IntPtr NextLayout(IntPtr[] layouts,IntPtr current) {
  int index=Array.IndexOf(layouts,current);
  for(int step=1;step<=layouts.Length;step++){
   IntPtr next=layouts[(index+step)%layouts.Length];
   if(next!=IntPtr.Zero && next!=current) return next;
  }
  return IntPtr.Zero;
 }
 // Win+Space uses the Windows input switcher, including modern text service profiles.
 // The INPUT union must be large enough for MOUSEINPUT even for keyboard events.
 [StructLayout(LayoutKind.Sequential)] struct KeyInput {
  public ushort vk,scan;
  public uint flags,time;
  public UIntPtr extra;
 }
 [StructLayout(LayoutKind.Sequential)] struct MouseInput {
  public int x,y;
  public uint data,flags,time;
  public UIntPtr extra;
 }
 [StructLayout(LayoutKind.Explicit)] struct InputUnion {
  [FieldOffset(0)] public KeyInput key;
  [FieldOffset(0)] public MouseInput mouse;
 }
 [StructLayout(LayoutKind.Sequential)] struct LayoutInput {
  public uint type;
  public InputUnion data;
 }
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,LayoutInput[] input,int size);
 static LayoutInput LayoutKey(ushort vk,bool up){
  var entry=new LayoutInput();
  entry.type=1;entry.data.key.vk=vk;
  entry.data.key.flags=(vk==0x5B||vk==0x5C?1u:0u)|(up?2u:0u);
  return entry;
 }
 // The fallback only focuses the stock notification area. Never send
 // Enter or a mouse click to an unverified tray icon.
 public static bool FocusNotificationArea(IntPtr foreground){
  if(foreground==IntPtr.Zero||GetForegroundWindow()!=foreground)return false;
  return WinChord(0x42);
 }
 public static bool QuickSettings(){return WinChord(0x41);}
 static bool WinChord(ushort code){
  foreach(int key in new[]{0x5B,0x5C,0x10,0x11,0x12,(int)code})if(GetAsyncKeyState(key)<0)return false;
  LayoutInput[] keys={LayoutKey(0x5B,false),LayoutKey(code,false),LayoutKey(code,true),LayoutKey(0x5B,true)};
  int size=Marshal.SizeOf(typeof(LayoutInput));
  uint sent=SendInput(4,keys,size);
  if(sent==2)SendInput(1,new[]{keys[2]},size);
  if(sent>0&&sent<4)SendInput(1,new[]{keys[3]},size);
  return sent==4;
 }
 public static bool LayoutKeysDown(){
  return GetAsyncKeyState(0x5B)<0 || GetAsyncKeyState(0x5C)<0 || GetAsyncKeyState(0x11)<0 ||
     GetAsyncKeyState(0x12)<0 || GetAsyncKeyState(0x10)<0 || GetAsyncKeyState(0x20)<0;
 }
 public static string SwitchLayout(IntPtr window){
  if(window==IntPtr.Zero || GetForegroundWindow()!=window)return "Changed";
  if(LayoutKeysDown())return "Busy";
  LayoutInput[] keys={LayoutKey(0x5B,false),LayoutKey(0x20,false),LayoutKey(0x20,true),LayoutKey(0x5B,true)};
  int size=Marshal.SizeOf(typeof(LayoutInput));
  if(GetForegroundWindow()!=window)return "Changed";
  uint sent=SendInput(4,keys,size);
  if(sent==4)return "Sent";
  if(sent==0)return "Blocked";
  if(sent==2)SendInput(1,new[]{keys[2]},size);
  SendInput(1,new[]{keys[3]},size);
  return "Failed";
 }
 public static IntPtr LayoutAfter(IntPtr current) {
  int count=GetKeyboardLayoutList(0,null);
  if(count<=0)return IntPtr.Zero;
  IntPtr[] list=new IntPtr[count];
  int copied=GetKeyboardLayoutList(count,list);
  if(copied<=0)return IntPtr.Zero;
  Array.Resize(ref list,copied);
  return NextLayout(list,current);
 }
 // Absolute HKL only. Repeating an explicit request cannot cycle back to the original.
 public static string ApplyLayout(IntPtr window,uint owner,IntPtr original,IntPtr desired,bool root,IntPtr panel){
  IntPtr expected=panel==IntPtr.Zero?window:panel;
  if(window==IntPtr.Zero || owner==0 || ProcessId(window)!=owner || GetForegroundWindow()!=expected)return "Changed";
  if(desired==IntPtr.Zero || desired==original)return "Single";
  IntPtr focus=InputTarget(window);
  if(focus==IntPtr.Zero)return "Changed";
  if(root && focus==window)return "SameTarget";
  IntPtr recipient=root?window:focus;
  if(CurrentLayout(window)!=original || GetForegroundWindow()!=expected || ProcessId(window)!=owner ||
     !IsWindowVisible(window)||IsIconic(window)||(!root&&InputTarget(window)!=recipient))return "Changed";
  if(PostMessageW(recipient,0x0050,IntPtr.Zero,desired))return "Posted";
  return Marshal.GetLastWin32Error()==5 ? "Denied" : "Rejected";
 }
 public static void EnableDpi() { try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch(EntryPointNotFoundException){} }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int GetApplicationUserModelId(IntPtr process,ref uint length,StringBuilder id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,EntryPoint="FindWindowExW")]
 static extern IntPtr FindChild(IntPtr parent,IntPtr after,string cls,string title);
 static readonly Dictionary<IntPtr,string> hostedApps=new Dictionary<IntPtr,string>();
 [StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid fmtid; public uint pid; }
 [StructLayout(LayoutKind.Sequential)] struct PropValue { public ushort vt,r1,r2,r3; public IntPtr value,extra; }
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IWindowProperties {
  [PreserveSig] int GetCount(out uint count);
  [PreserveSig] int GetAt(uint index,out PropKey key);
  [PreserveSig] int GetValue(ref PropKey key,out PropValue value);
 }
 [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IWindowProperties store);
 [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropValue value);
 // Both ShellLink and window property stores support PKEY_AppUserModel_ID.
 // Borrow the caller's COM object and free only the returned PROPVARIANT.
 internal static string PropertyAppId(object source){
  try{
   var store=source as IWindowProperties;
   if(store==null)return "";
   var key=new PropKey{fmtid=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),pid=5};
   PropValue value;
   if(store.GetValue(ref key,out value)!=0)return "";
   try{return value.vt==31?Marshal.PtrToStringUni(value.value)??"":"";}
   finally{PropVariantClear(ref value);}
  }catch(COMException){return "";}
 }
 // The id stored on the window itself; present even while a packaged app is suspended.
 static string WindowAppId(IntPtr window){
  IWindowProperties store=null;
  try{
   Guid iid=typeof(IWindowProperties).GUID;
   if(SHGetPropertyStoreForWindow(window,ref iid,out store)!=0||store==null)return "";
   return PropertyAppId(store);
  }catch(COMException){return "";}
  finally{if(store!=null)Marshal.ReleaseComObject(store);}
 }
 public static string AppId(IntPtr window){
  string id=ProcessAppId(ProcessId(window));
  if(id!=""||WindowClass(window)!="ApplicationFrameWindow")return id;
  // A packaged app's frame belongs to a host process.
  id=WindowAppId(window);
  if(id!="")return id;
  IntPtr child=FindChild(window,IntPtr.Zero,"Windows.UI.Core.CoreWindow",null);
  if(child!=IntPtr.Zero)id=ProcessAppId(ProcessId(child));
  lock(hostedApps){
   if(id!="")hostedApps[window]=id;
   // The child is detached while the window is minimized.
   else if(!hostedApps.TryGetValue(window,out id))id="";
  }
  return id;
 }
 internal static string ProcessAppId(uint pid){
  IntPtr process=OpenProcess(0x1000,false,pid);
  if(process==IntPtr.Zero)return "";
  try{
   uint length=512;var id=new StringBuilder(512);
   return GetApplicationUserModelId(process,ref length,id)==0?id.ToString():"";
  }finally{CloseHandle(process);}
 }
 // One background worker, bounded on the UI side. Copy borrowed icons before returning.
 [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr icon);
 public sealed class IconResult : IDisposable {
  public string Key;
  public IntPtr Bitmap,Icon;
  internal System.Windows.Media.Imaging.BitmapSource TaskbarImage;
  public void Dispose(){
   if(Bitmap!=IntPtr.Zero){DeleteObject(Bitmap);Bitmap=IntPtr.Zero;}
   if(Icon!=IntPtr.Zero){DestroyIcon(Icon);Icon=IntPtr.Zero;}
  }
 }
 sealed class IconJob {public string Key,Path,Resource; public IntPtr Window; public uint Owner,AudioPid;}
 static readonly Queue<IconJob> pendingIcons=new Queue<IconJob>();
 static readonly Queue<IconResult> readyIcons=new Queue<IconResult>();
 static bool loadingIcons,stopIcons;
 static int launchWorkers;
 static readonly Queue<IconJob> launcherJobs=new Queue<IconJob>();
 public static void QueueLauncher(string key,string path){
  lock(pendingIcons){
   if(stopIcons)return;
   launcherJobs.Enqueue(new IconJob{Key=key,Path=path});
   if(launchWorkers<2){StartIconWorker(true);launchWorkers++;}
  }
 }
 public static Action IconsReady;
 public static void QueueIcon(string key,string path,IntPtr window,uint audioPid=0,string resource=null){
  lock(pendingIcons){
   if(stopIcons)return;
   pendingIcons.Enqueue(new IconJob{Key=key,Path=path,Window=window,AudioPid=audioPid,Resource=resource,Owner=window==IntPtr.Zero ? 0 : ProcessId(window)});
   if(!loadingIcons){StartIconWorker(false);loadingIcons=true;}
  }
 }
 // Shell icon handlers can require a single-threaded COM apartment.
 // Workers drain a batch and exit, leaving no permanent polling threads.
 static void StartIconWorker(bool launch){
  var thread=new System.Threading.Thread(new System.Threading.ParameterizedThreadStart(LoadIcons));
  thread.IsBackground=true;
  thread.SetApartmentState(System.Threading.ApartmentState.STA);
  thread.Start(launch);
 }
 static void LoadIcons(object state){
  bool launch=state is bool&&(bool)state;
  while(true){
   IconJob job;
   lock(pendingIcons){
    var queue=launch?launcherJobs:pendingIcons;
    if(queue.Count==0){if(launch)launchWorkers--;else loadingIcons=false;return;}
    job=queue.Dequeue();
   }
   var result=new IconResult{Key=job.Key};
   bool audio=job.AudioPid!=0||job.Resource!=null;
   if(audio){
    // Session metadata is untrusted. Only extract local icon resources.
    try{
     string file;int index;
     if(LocalIcon(job.Resource,out file,out index)&&new System.IO.DriveInfo(file.Substring(0,3)).DriveType==System.IO.DriveType.Fixed&&System.IO.File.Exists(file))
      ExtractIconEx(file,index,out result.Icon,IntPtr.Zero,1);
    }catch{}
    if(result.Icon==IntPtr.Zero&&job.AudioPid!=0)try{
     string app=ProcessAppId(job.AudioPid);
     if(app.Contains("!"))result.Bitmap=FileBitmap(@"shell:AppsFolder\"+app,48);
    }catch{}
   }
   if(!audio)try{Aura.LoadArtwork(result,job.Path,48);}catch{}
   if(result.Icon==IntPtr.Zero && result.Bitmap==IntPtr.Zero && job.Owner!=0){
    try{
     if(ProcessId(job.Window)==job.Owner){
      IntPtr icon=Icon(job.Window);
      if(icon!=IntPtr.Zero)result.Icon=CopyIcon(icon);
     }
    }catch{}
   }
   if(audio&&result.Bitmap==IntPtr.Zero&&result.Icon==IntPtr.Zero&&!String.IsNullOrEmpty(job.Path)){
    try{result.Icon=TrayIcon(job.Path);}catch{}
    if(result.Icon==IntPtr.Zero)try{result.Bitmap=FileBitmap(job.Path,48);}catch{}
   }
   if(!launch&&!audio)try{
    result.TaskbarImage=Aura.TaskbarArtwork(result);
   }catch{ /* Keep the native handle for the usual WPF conversion on failure. */ }
   lock(pendingIcons){if(stopIcons)result.Dispose();else readyIcons.Enqueue(result);}
   var notify=IconsReady;if(notify!=null)try{notify();}catch{}
  }
 }
 public static bool LocalIcon(string spec,out string path,out int index){
  index=0;path="";
  if(String.IsNullOrWhiteSpace(spec)||spec.Length>2048)return false;
  string file=spec.Trim().TrimStart('@');
  int separator=file.LastIndexOf(',');
  if(separator>0&&Int32.TryParse(file.Substring(separator+1),out index))file=file.Substring(0,separator);
  file=Environment.ExpandEnvironmentVariables(file.Trim().Trim('"'));
  if(file.Length<5||file[1]!=':'||file[2]!='\\'||!Char.IsLetter(file[0])||file.IndexOf(':',2)>=0||file.IndexOf('\0')>=0)return false;
  string ext=System.IO.Path.GetExtension(file).ToLowerInvariant();
  if(ext!=".exe"&&ext!=".dll"&&ext!=".ico"&&ext!=".icl")return false;
  path=file;return true;
 }
 public static IconResult NextIcon(){
  lock(pendingIcons){return readyIcons.Count==0 ? null : readyIcons.Dequeue();}
 }
 public static void StopIcons(){
  lock(pendingIcons){
   stopIcons=true;pendingIcons.Clear();launcherJobs.Clear();
   while(readyIcons.Count>0)readyIcons.Dequeue().Dispose();
  }
 }
 public static IntPtr FileBitmap(string path,int pixels) {
  if(String.IsNullOrEmpty(path) || (!path.StartsWith(@"shell:AppsFolder\",StringComparison.OrdinalIgnoreCase) && !System.IO.File.Exists(path))) return IntPtr.Zero;
  IShellItemImageFactory factory=null;
  try {
   Guid iid=typeof(IShellItemImageFactory).GUID;
   if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out factory)!=0 || factory==null) return IntPtr.Zero;
   IntPtr bitmap; int hr=factory.GetImage(new ImageSize(pixels),0x5,out bitmap);
   return hr==0 ? bitmap : IntPtr.Zero;
  } finally { if(factory!=null) Marshal.ReleaseComObject(factory); }
 }
 [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid folder,uint flags,IntPtr token,out IntPtr path);
 public static string TrayFolder(Guid folder){
  IntPtr path=IntPtr.Zero;
  try{
   if(SHGetKnownFolderPath(ref folder,0x4000,IntPtr.Zero,out path)!=0)return "";
   return Marshal.PtrToStringUni(path);
  }finally{if(path!=IntPtr.Zero)Marshal.FreeCoTaskMem(path);}
 }
 public static System.Collections.Hashtable LaunchOwners(string path,out bool running){
  var owners=new System.Collections.Hashtable();
  running=false;
  string name=System.IO.Path.GetFileNameWithoutExtension(path);
  foreach(var proc in System.Diagnostics.Process.GetProcesses()){
   try{
    int id=proc.Id;
    owners[id]=true;
    if(!running && String.Equals(proc.ProcessName,name,StringComparison.OrdinalIgnoreCase) &&
       String.Equals(ProcessFile((uint)id),path,StringComparison.OrdinalIgnoreCase))running=true;
   }catch{}finally{proc.Dispose();}
  }
  return owners;
 }
 public static string ProcessPath(IntPtr window) {
  return ProcessFile(ProcessId(window));
 }
 public static string ProcessFile(uint id) {
  IntPtr process=OpenProcess(0x1000,false,id);
  if(process==IntPtr.Zero) return "";
  try { var text=new StringBuilder(32768); int size=text.Capacity; return QueryFullProcessImageName(process,0,text,ref size) ? text.ToString() : ""; }
  finally {CloseHandle(process);}
 }

 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,EnumProc cb,IntPtr arg);
 public static bool HostsSettings(IntPtr h){
  if(h==IntPtr.Zero)return false;
  bool found=false;
  uint owner=ProcessId(h);
  EnumChildWindows(h,delegate(IntPtr child,IntPtr unused){
   if(ProcessId(child)!=owner && ProcessPath(child).EndsWith("\\SystemSettings.exe",StringComparison.OrdinalIgnoreCase))found=true;
   return !found;
  },IntPtr.Zero);
  return found;
 }
 public delegate bool EnumProc(IntPtr h, IntPtr p);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr p);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, UIntPtr w, IntPtr l, uint flags, uint timeout, out UIntPtr result);
 [DllImport("user32.dll", EntryPoint="GetClassLongPtrW")] static extern IntPtr GetClassLongPtr64(IntPtr h, int index);
 [DllImport("user32.dll", EntryPoint="GetClassLongW")] static extern uint GetClassLong32(IntPtr h, int index);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);
 public static uint ProcessId(IntPtr h) { uint pid; GetWindowThreadProcessId(h,out pid); return pid; }
 // Electron TaskbarHost registers its thumbnail buttons starting at 40001.
 // The high word identifies a real thumbnail command, not a keyboard shortcut.
 public static int DiscordThumbCommand(int count,string action) {
  if(count!=3 && count!=4)return 0;
  int index;
  switch(action){
   case "Camera": if(count!=4)return 0; index=0; break;
   case "Mic": index=count-3; break;
   case "Audio": index=count-2; break;
   case "Leave": index=count-1; break;
   default: return 0;
  }
  return (0x1800<<16) | (40001+index);
 }
 public static string DiscordThumbClick(IntPtr h,uint owner,int count,string action) {
  int command=DiscordThumbCommand(count,action);
  if(command==0)return "Layout";
  if(h==IntPtr.Zero || owner==0 || ProcessId(h)!=owner || GetAncestor(h,2)!=h)return "Expired";
  string exe=System.IO.Path.GetFileName(ProcessFile(owner));
  if(!System.Text.RegularExpressions.Regex.IsMatch(exe??"", @"^Discord(PTB|Canary|Development)?[.]exe$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "Expired";
  var cls=new StringBuilder(100);
  if(GetClassName(h,cls,cls.Capacity)==0 || !cls.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal) || ProcessId(h)!=owner)return "Expired";
  if(PostMessageW(h,0x0111,new IntPtr(command),IntPtr.Zero))return "Queued";
  return Marshal.GetLastWin32Error()==5?"Denied":"Failed";
 }
 public static IntPtr Icon(IntPtr h) {
  UIntPtr result;
  SendMessageTimeout(h,0x7F,(UIntPtr)1,IntPtr.Zero,2,80,out result);
  if(result!=UIntPtr.Zero) return new IntPtr(unchecked((long)result.ToUInt64()));
  IntPtr large=IntPtr.Size==8 ? GetClassLongPtr64(h,-14) : new IntPtr(unchecked((int)GetClassLong32(h,-14)));
  if(large!=IntPtr.Zero) return large;
  SendMessageTimeout(h,0x7F,(UIntPtr)2,IntPtr.Zero,2,80,out result);
  return result==UIntPtr.Zero ? IntPtr.Zero : new IntPtr(unchecked((long)result.ToUInt64()));
 }

 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
 public static string ConsoleCaption(string cls){
  if(cls=="CASCADIA_HOSTING_WINDOW_CLASS")return "Windows Terminal";
  if(cls=="ConsoleWindowClass")return "Console";
  return "";
 }
 public static string ConsoleKind(IntPtr h){
  if(h==IntPtr.Zero)return "";
  var cls=new StringBuilder(128);
  GetClassName(h,cls,cls.Capacity);
  return ConsoleCaption(cls.ToString());
 }
 static Dictionary<long,string> lastWindows;
 static Dictionary<long,uint> lastOwners;
 public static Dictionary<long,string> Windows(){return ChangedWindows(true);}
 public static Dictionary<long,string> ChangedWindows(bool force){
  var result=new Dictionary<long,string>();
  var owners=new Dictionary<long,uint>();
  var s=new StringBuilder(512);
  bool changed=force || lastWindows==null;
  bool complete=EnumWindows((h,p)=>{
   if(!IsWindowVisible(h))return true;
   uint ex=GetWindowLongW(h,-20);
   bool filtered=(ex & 0x80)!=0 || (GetWindow(h,4)!=IntPtr.Zero && (ex & 0x40000)==0);
   s.Length=0;
   int chars=GetWindowText(h,s,s.Capacity);
   if(filtered || chars==0){
    string kind=ConsoleKind(h);
    if(kind.Length==0)return true;
    if(chars==0)s.Append(kind);
   }
   int cloaked;DwmGetWindowAttribute(h,14,out cloaked,4);
   if(cloaked!=0)return true;
   long key=h.ToInt64();string title=s.ToString();uint owner=ProcessId(h);
   result[key]=title;owners[key]=owner;
   string oldTitle;uint oldOwner;
   if(!changed && (!lastWindows.TryGetValue(key,out oldTitle) || title!=oldTitle ||
       !lastOwners.TryGetValue(key,out oldOwner) || owner!=oldOwner))changed=true;
   return true;
  },IntPtr.Zero);
  if(!complete)return null;
  if(!changed && result.Count==lastWindows.Count)return null;
  lastWindows=result;lastOwners=owners;
  return result;
 }
 // Independent snapshot: inspecting the tray must not consume taskbar changes.
 public static Dictionary<long,string> TrayWindows(System.Collections.Generic.HashSet<string> files){
  var hits=new Dictionary<long,string>();
  if(files.Count==0)return hits;
  var title=new StringBuilder(512);
  EnumWindows(delegate(IntPtr h,IntPtr p){
   uint ex=GetWindowLongW(h,-20);
   if((ex & 0x08000080)!=0 || GetWindow(h,4)!=IntPtr.Zero)return true;
   bool visible=IsWindowVisible(h);
   // For minimized-to-tray apps accept only titled, framed top-level windows with a system menu.
   if(!visible && (GetWindowLongW(h,-16)&0x00C80000)!=0x00C80000)return true;
   title.Length=0;
   if(GetWindowText(h,title,title.Capacity)==0)return true;
   int cloaked;
   if(visible && DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0)return true;
   var file=ProcessPath(h);
   if(files.Contains(file)&&files.Remove(file))hits[h.ToInt64()]=file;
   return true;
  },IntPtr.Zero);
  return hits;
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern uint ExtractIconEx(string file,int index,out IntPtr large,IntPtr small,uint count);
 [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
 public static IntPtr TrayIcon(string file){return ResourceIcon(file,0);}
 internal static IntPtr ResourceIcon(string file,int index){
  IntPtr icon;
  return ExtractIconEx(file,index,out icon,IntPtr.Zero,1)==1 ? icon : IntPtr.Zero;
 }
 public static int[] InkBounds(byte[] pixels,int w,int h){
  if(w<=0 || h<=0 || w>512 || h>512 || pixels==null || pixels.Length!=w*h*4)return null;
  int l=w,t=h,r=-1,b=-1;
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){
   if(pixels[(y*w+x)*4+3]<24)continue;
   l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
  }
  if(r<l || b<t)return null;
  return new int[]{l,t,r-l+1,b-t+1};
 }
 [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
 public static IntPtr ActivationTarget(IntPtr root,uint pid){
  if(root==IntPtr.Zero||pid==0||ProcessId(root)!=pid||!IsWindowVisible(root))return IntPtr.Zero;
  if(IsWindowEnabled(root)||IsIconic(root))return root;
  IntPtr dialog=GetLastActivePopup(root);
  return dialog!=IntPtr.Zero&&ProcessId(dialog)==pid&&IsWindowVisible(dialog)&&IsWindowEnabled(dialog)?dialog:root;
 }
 public static bool IsChosenWindow(IntPtr fg,IntPtr root,uint owner){
  return fg!=IntPtr.Zero&&ProcessId(fg)==owner&&(fg==root||GetAncestor(fg,3)==root)&&!IsIconic(root);
 }
 public static bool NewClick(){
  return GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0||GetAsyncKeyState(4)<0||GetAsyncKeyState(0x12)<0||GetAsyncKeyState(0x5B)<0||GetAsyncKeyState(0x5C)<0;
 }
 static bool StartProcess(IntPtr h){
  string path=ProcessPath(h);
  if(!String.IsNullOrEmpty(path))return path.EndsWith(@"\StartMenuExperienceHost.exe",StringComparison.OrdinalIgnoreCase);
  uint pid=ProcessId(h);
  if(pid==0)return false;
  try{
   using(var process=System.Diagnostics.Process.GetProcessById((int)pid))
    return String.Equals(process.ProcessName,"StartMenuExperienceHost",StringComparison.OrdinalIgnoreCase)&&pid==ProcessId(h);
  }catch{return false;}
 }
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
 public static bool CanOwnPreview(IntPtr menu){
  return menu!=IntPtr.Zero&&StartHost(menu)==menu&&!IsIconic(menu)&&!IsHungAppWindow(menu);
 }
 public static bool OwnedBy(IntPtr popup,IntPtr owner){
  return owner!=IntPtr.Zero&&popup!=IntPtr.Zero&&GetWindow(popup,4)==owner;
 }
 public static IntPtr StartHost(IntPtr hit){
  if(hit==IntPtr.Zero)return IntPtr.Zero;
  IntPtr h=GetAncestor(hit,2);
  int hidden;
  if(h==IntPtr.Zero || !IsWindowVisible(h) ||
     !StartProcess(h) ||
     (DwmGetWindowAttribute(h,14,out hidden,4)==0 && hidden!=0))return IntPtr.Zero;
  return h;
 }
 public static bool WinModified(){
  return GetAsyncKeyState(16)<0||GetAsyncKeyState(17)<0||GetAsyncKeyState(18)<0||GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0;
 }
 // Only replace the final release of a standalone Win press. A reserved,
 // unassigned key prevents Explorer treating that release as its Start command.
 public static bool FinishWinTap(ushort win){
  if(win!=0x5B&&win!=0x5C)return false;
  LayoutInput[] keys={LayoutKey(0xE8,false),LayoutKey(0xE8,true),LayoutKey(win,true)};
  int size=Marshal.SizeOf(typeof(LayoutInput));
  uint sent=SendInput(3,keys,size);
  if(sent==1)SendInput(1,new[]{keys[1]},size);
  return sent==3;
 }
 public static void StartMenu() {keybd_event(0x5B,0,0,UIntPtr.Zero);keybd_event(0x5B,0,2,UIntPtr.Zero);}
}
