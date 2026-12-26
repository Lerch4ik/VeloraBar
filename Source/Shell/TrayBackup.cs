using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal sealed partial class Aura {
 Window trayBackup;
 readonly Dictionary<string,string> movedDiscord=new Dictionary<string,string>();
 long discordChecked=-30000;
 static bool DiscordIcon(string path){
  string file=Path.GetFileName(path).ToLowerInvariant();
  return file=="discord.exe"||file=="discordptb.exe"||file=="discordcanary.exe";
 }
 void DiscordOverflow(bool restore){
  if(!restore&&(demo||windowsPanel||ending||life.ElapsedMilliseconds-discordChecked<15000))return;
  discordChecked=life.ElapsedMilliseconds;
  try{
   using(var root=Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")){
    if(root==null)return;
    foreach(string id in root.GetSubKeyNames()){
     if(restore&&!movedDiscord.ContainsKey(id))continue;
     try{
      using(var read=root.OpenSubKey(id)){
       if(read==null)continue;
       string path=read.GetValue("ExecutablePath") as string;
       if(String.IsNullOrEmpty(path)||!DiscordIcon(path)||(restore&&path!=movedDiscord[id]))continue;
       if(!Object.Equals(read.GetValue("IsPromoted"),restore?0:1))continue;
       using(var write=root.OpenSubKey(id,true)){
        if(write==null)continue;
        write.SetValue("IsPromoted",restore?1:0,RegistryValueKind.DWord);
        if(!restore)movedDiscord[id]=path;
       }
      }
     }catch(Exception ex){Log(ex);}
    }
   }
  }catch(Exception ex){Log(ex);}
 }
 sealed class BackupEntry {
  public string file;
  public IntPtr handle;
  public BitmapSource image;
 }
 // Registry entries are historical. Only offer existing windows, never execute a stored path.
 static List<BackupEntry> TrayEntries(){
  var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  using(var root=Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")){
   if(root!=null)foreach(string name in root.GetSubKeyNames()){
    try{
     using(var item=root.OpenSubKey(name)){
      if(item==null)continue;
      var path=Environment.ExpandEnvironmentVariables(item.GetValue("ExecutablePath") as string??"");
      if(!DiscordIcon(path)&&Convert.ToInt32(item.GetValue("IsPromoted",0))!=0)continue;
      Guid folder;
      if(path.Length>38&&path[38]=='\\'&&Guid.TryParse(path.Substring(0,38),out folder))
       path=AuraNative.TrayFolder(folder)+path.Substring(38);
      if(Profile.SafePin(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))paths.Add(path);
     }
    }catch(Exception){continue;}
   }
  }
  var entries=new List<BackupEntry>();
  foreach(var pair in AuraNative.TrayWindows(paths)){
   var entry=new BackupEntry{file=pair.Value,handle=new IntPtr(pair.Key)};
   IntPtr icon=IntPtr.Zero;
   try{
    icon=AuraNative.TrayIcon(entry.file);
    if(icon!=IntPtr.Zero){
     entry.image=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(32,32));
     entry.image.Freeze();
    }
   }catch{entry.image=null;}finally{if(icon!=IntPtr.Zero)AuraNative.DestroyIcon(icon);}
   entries.Add(entry);
  }
  return entries;
 }
 async void OpenTrayBackup(Bar b){
  var list=Card(b.Btn("TrayArrow"),"Приложения трея",310);if(list==null)return;
  var w=trayBackup=card;
  w.Closed+=delegate{if(trayBackup==w)trayBackup=null;};
  string reason=trayStatus;
  Label(list,"Windows не открыла трей. "+reason,12).Opacity=.78;
  var status=Label(list,"Ищем доступные окна…",13,true);
  var grid=Child(list,new UniformGrid{Columns=5});
  ActionButton(list,"Повторить",()=>{CloseCard();Overflow(b);});
  ActionButton(list,"Параметры панели Windows",()=>Open("ms-settings:taskbar"));
  ActionButton(list,"Скопировать диагностику",()=>{Clipboard.SetText("VeloraBar "+UpdatePackage.CurrentVersion+" · Трей · "+reason);status.Text="Диагностика скопирована";});
  try{
   var entries=await Task.Run(()=>TrayEntries());
   if(card!=w)return;
   status.Text=entries.Count==0?"Нет доступных окон":"Открыть окно приложения";
   foreach(var entry in entries){
    var title=Path.GetFileNameWithoutExtension(entry.file);
    var tile=ActionButton(grid,title.Substring(0,1).ToUpper(),()=>{
     var h=entry.handle;
     Func<bool> same=()=>!b.closed&&!ending&&String.Equals(AuraNative.ProcessPath(h),entry.file,StringComparison.OrdinalIgnoreCase);
     if(!same()){status.Text="Окно уже закрыто";return;}
     CloseCard();
     if(AuraShell.IsWindowVisible(h))Focus(h,false,b,IntPtr.Zero);
     else{
      AuraNative.ShowWindowAsync(h,9);
      Defer("Окно из трея",100,()=>{if(same())Focus(h,false,b,IntPtr.Zero);},true);
     }
    });
    tile.ToolTip=title;tile.Height=46;tile.Padding=new Thickness(3);
    System.Windows.Automation.AutomationProperties.SetName(tile,title);
    if(entry.image!=null)tile.Content=new Image{Source=entry.image,Width=24,Height=24};
   }
  }catch(Exception ex){Log(ex);if(card==w)status.Text="Не удалось получить список окон";}
 }
}
