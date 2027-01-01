using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

internal sealed partial class Aura {
 // Preserve the desktop shortcut's command line without interpreting it as
 // shell text. Documents, URL handlers and virtual shell items cannot elevate.
 static ProcessStartInfo AdminCommand(Entry entry){
  string file=entry.path,arguments="",directory="";
  if(entry.missing)return null;
  var tool=WindowsTool.Find(file);
  if(tool!=null&&tool.Host!=null){
   if(!File.Exists(tool.FilePath)||!File.Exists(tool.Host))return null;
   return new ProcessStartInfo(tool.Host,tool.Arguments){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
  }
  if(!Profile.SafePin(file)||file.StartsWith("shell:",StringComparison.OrdinalIgnoreCase))return null;
  try{
   if(file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
    var working=new StringBuilder(32768);
    file=ReadLinkTarget(file,out arguments,false,working);
    directory=Environment.ExpandEnvironmentVariables(working.ToString());
   }
   if(!Profile.SafePin(file)||file.StartsWith("shell:",StringComparison.OrdinalIgnoreCase)||
      !file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||ExplorerProgram(file)||!File.Exists(file))return null;
   return new ProcessStartInfo(file,arguments){UseShellExecute=true,Verb="runas",
    WorkingDirectory=String.IsNullOrWhiteSpace(directory)?Path.GetDirectoryName(file):directory};
  }catch(COMException){}catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
  return null;
 }
 void AddAdminAction(ContextMenu menu,Entry entry){
  var command=AdminCommand(entry);
  if(command==null)return;
  LaunchAction(menu,"\uEA18","Запуск от имени администратора",()=>{
   if(checking||demo)return;
   CloseLauncher();
   try{
    using(Process.Start(command)){}
    RememberApp(entry.path);
   }catch(Win32Exception error){
    if(error.NativeErrorCode!=1223)throw; // The user cancelled the Windows prompt.
   }
  });
 }
 static void FolderActions(ContextMenu menu,List<string> names,string current,Action create,Action<string> assign){
  if(names.Count==0){
   LaunchAction(menu,"\uE8F4","В новую папку…",create);return;
  }
  var list=new MenuItem{Header="В папку",Style=(Style)SharedStyles["LaunchFolders"],ItemContainerStyle=menu.ItemContainerStyle};
  menu.Items.Add(list);
  LaunchAction(list,"\uE8F4","Создать папку…",create);
  if(!String.IsNullOrEmpty(current))LaunchAction(list,"\uE74A","Вернуть в «Закреплено»",()=>assign(""));
  list.ItemContainerStyle=(Style)SharedStyles["LaunchDestination"];
  foreach(string name in names)if(name!=current)LaunchAction(list,null,name,()=>assign(name));
 }
}
