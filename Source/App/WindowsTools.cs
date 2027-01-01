using System;
using System.Collections.Generic;
using System.IO;

internal sealed partial class Aura {
 // Some Windows tools have no Start shortcut or AppsFolder entry. Only these
 // exact system files are eligible. Search terms never become command lines.
 sealed class WindowsTool {
  internal readonly string FilePath,Title,Host;
  internal readonly string[] Aliases;
  internal string Arguments{get{return Host==null?"":"\""+FilePath+"\"";}}
  static readonly Dictionary<string,WindowsTool> tools=new Dictionary<string,WindowsTool>(StringComparer.OrdinalIgnoreCase);
  static WindowsTool(){
   Add("devmgmt.msc","Диспетчер устройств","Device Manager","Драйверы","Устройства");
   Add("diskmgmt.msc","Управление дисками","Disk Management","Разделы диска","Создание и форматирование разделов жёсткого диска");
   Add("compmgmt.msc","Управление компьютером","Computer Management");
   Add("services.msc","Службы","Services","Сервисы Windows");
   Add("eventvwr.msc","Просмотр событий","Event Viewer","Журнал событий");
   Add("taskschd.msc","Планировщик заданий","Task Scheduler");
   Add("perfmon.msc","Системный монитор","Performance Monitor");
   Add("lusrmgr.msc","Локальные пользователи и группы","Local Users and Groups");
   Add("gpedit.msc","Редактор локальной групповой политики","Local Group Policy Editor","Групповые политики");
   Add("secpol.msc","Локальная политика безопасности","Local Security Policy");
   Add("wf.msc","Брандмауэр в режиме повышенной безопасности","Windows Defender Firewall with Advanced Security");
   Add("certmgr.msc","Сертификаты пользователя","Manage user certificates");
   Add("certlm.msc","Сертификаты компьютера","Manage computer certificates");
   Add("fsmgmt.msc","Общие папки","Shared Folders");
   Add("printmanagement.msc","Управление печатью","Print Management");
   Add("tpm.msc","Управление доверенным платформенным модулем","TPM Management");

   Add("ncpa.cpl","Сетевые подключения","Network Connections","Сетевые адаптеры");
   Add("mmsys.cpl","Звук","Sound","Устройства воспроизведения","Устройства записи");
   Add("powercfg.cpl","Электропитание","Power Options","Схемы питания");
   Add("sysdm.cpl","Свойства системы","System Properties");
   Add("appwiz.cpl","Программы и компоненты","Programs and Features","Удаление программ");
   Add("firewall.cpl","Брандмауэр Защитника Windows","Windows Defender Firewall");
   Add("main.cpl","Свойства мыши","Mouse Properties","Настройка мыши");
   Add("inetcpl.cpl","Свойства браузера","Internet Options");
   Add("timedate.cpl","Дата и время","Date and Time");
   Add("intl.cpl","Региональные стандарты","Region");

   Add("control.exe","Панель управления","Control Panel");
   Add("taskmgr.exe","Диспетчер задач","Task Manager");
   Add("resmon.exe","Монитор ресурсов","Resource Monitor");
   Add("msconfig.exe","Конфигурация системы","System Configuration");
   Add("msinfo32.exe","Сведения о системе","System Information");
   Add("regedit.exe","Редактор реестра","Registry Editor");
   Add("cmd.exe","Командная строка","Command Prompt");
   Add(@"WindowsPowerShell\v1.0\powershell.exe","Windows PowerShell","PowerShell");
   Add("mmc.exe","Консоль управления Microsoft","Microsoft Management Console");
   Add("dxdiag.exe","Средство диагностики DirectX","DirectX Diagnostic Tool");
   Add("cleanmgr.exe","Очистка диска","Disk Cleanup");
   Add("dfrgui.exe","Оптимизация дисков","Optimize Drives","Дефрагментация");
   Add("optionalfeatures.exe","Включение или отключение компонентов Windows","Windows Features","Компоненты Windows");
   Add("mdsched.exe","Средство проверки памяти Windows","Windows Memory Diagnostic");
   Add("mstsc.exe","Подключение к удалённому рабочему столу","Remote Desktop Connection","RDP");
   Add("rstrui.exe","Восстановление системы","System Restore");
   Add("winver.exe","О Windows","About Windows","Версия Windows");
  }
  static void Add(string file,string title,params string[] aliases){
   var tool=new WindowsTool(file,title,aliases);
   tools.Add(tool.FilePath,tool);
  }
  WindowsTool(string file,string title,string[] aliases){
   string dir=file=="regedit.exe"?Environment.GetFolderPath(Environment.SpecialFolder.Windows):Environment.SystemDirectory;
   FilePath=Path.Combine(dir,file);
   Title=title;
   var names=new List<string>(aliases){Path.GetFileName(file),Path.GetFileNameWithoutExtension(file)};
   Aliases=names.ToArray();
   if(file.EndsWith(".msc"))Host=Path.Combine(dir,"mmc.exe");
   if(file.EndsWith(".cpl"))Host=Path.Combine(dir,"control.exe");
  }
  internal static WindowsTool Find(string path){
   WindowsTool tool;
   return path!=null&&tools.TryGetValue(path,out tool)?tool:null;
  }
  internal static void Index(StartIndex index){
   foreach(var tool in tools.Values){
    index.checkedPaths.Add(tool.FilePath);
    if(tool.Host!=null&&!File.Exists(tool.Host))continue;
    try{
     var entry=ReadStartFile(tool.FilePath);
     if(entry==null)continue;
     entry.title=tool.Title;
     index.Add(entry,true);
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
  // An existing shortcut may address the same console through mmc.exe.
  // Never collapse launches with additional arguments or a different host.
  internal static string WrappedPath(string host,string args){
   if(args.Length==0)return null;
   var launcher=Find(host);
   if(launcher==null||launcher.Host!=null)return null;
   if(args.Length>=2&&args[0]=='"'&&args[args.Length-1]=='"')args=args.Substring(1,args.Length-2);
   var tool=Find(Environment.ExpandEnvironmentVariables(args));
   return tool!=null&&String.Equals(tool.Host,host,StringComparison.OrdinalIgnoreCase)?tool.FilePath:null;
  }
 }
}
