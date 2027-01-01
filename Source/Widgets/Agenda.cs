using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Threading;

internal sealed partial class Aura {
 const string TimerVolumeJob="Громкость таймера";
 const string AgendaToastKey="velora:agenda",AgendaJob="Напоминания календаря";
 static readonly CultureInfo agendaCulture=CultureInfo.GetCultureInfo("ru-RU");
 // Use wall time for events and daily alarms, UTC for a running countdown.
 // Keep personal data outside theme exports and the settings draft.
 sealed class AgendaItem {
  public string Title;
  public long LocalTicks;
  public int Lead;
  public bool Alarm,Daily,Fired;
  internal DateTime Local{get{return new DateTime(LocalTicks,DateTimeKind.Local);}}
  internal DateTime DueUtc{get{return Local.ToUniversalTime().AddMinutes(-Lead);}}
 }
 sealed class AgendaNotice {
  public string Title,Detail;
  public long UtcTicks;
  public bool Missed;
  // Only live notices can ring. History is never replayed.
  internal bool Countdown;
 }
 sealed class AgendaState {
  public List<AgendaItem> Items=new List<AgendaItem>();
  public List<AgendaNotice> History=new List<AgendaNotice>();
  public long TimerEnd,TimerPaused;
  public int Duration=300;
  public int TimerTone=0,TimerVolume=35;
  public bool Silent,TimerFinished;
  internal string TimerDraft;
  internal const int Limit=80;
  internal static AgendaState Read(string file){
   var state=Profile.Json.Deserialize<AgendaState>(File.ReadAllText(file));
   if(state==null||state.Items==null||state.History==null)throw new InvalidDataException("Календарь повреждён");
   state.Items.RemoveAll(x=>x==null||String.IsNullOrWhiteSpace(x.Title)||x.LocalTicks<TimeSpan.TicksPerDay*2||
    x.LocalTicks>DateTime.MaxValue.Ticks-TimeSpan.TicksPerDay*2||x.Lead< -1||x.Lead>1440);
   state.History.RemoveAll(x=>x==null||x.UtcTicks<0||x.UtcTicks>DateTime.MaxValue.Ticks||String.IsNullOrEmpty(x.Title));
   if(state.History.Count>Limit)state.History.RemoveRange(Limit,state.History.Count-Limit);
   if(state.Duration<1||state.Duration>=86400)state.Duration=300;
   if(state.TimerTone<0||state.TimerTone>=TimerSound.Names.Length)state.TimerTone=0;
   state.TimerVolume=Math.Max(0,Math.Min(100,state.TimerVolume));
   if(state.TimerEnd<0||state.TimerEnd>DateTime.MaxValue.Ticks)state.TimerEnd=0;
   if(state.TimerEnd!=0||state.TimerPaused<0||state.TimerPaused>=TimeSpan.TicksPerDay)state.TimerPaused=0;
   if(state.TimerEnd!=0||state.TimerPaused!=0)state.TimerFinished=false;
   return state;
  }
  bool purgeBackup;
  internal void ClearHistory(){
   History.Clear();purgeBackup=true;
  }
  internal void Write(string file){
   var temp=file+".new";
   File.WriteAllText(temp,Profile.Json.Serialize(this));
   if(File.Exists(file))File.Replace(temp,file,file+".bak");else File.Move(temp,file);
   // Clearing the history must also remove it from the recovery copy.
   if(purgeBackup&&File.Exists(file+".bak"))File.Copy(file,file+".bak",true);
   purgeBackup=false;
  }
  internal AgendaNotice Record(string title,string detail,DateTime utc,bool missed){
   var notice=new AgendaNotice{Title=title,Detail=detail,UtcTicks=utc.Ticks,Missed=missed};
   History.Insert(0,notice);
   if(History.Count>Limit)History.RemoveAt(History.Count-1);
   return notice;
  }
  internal long Left(DateTime now){
   if(TimerFinished)return 0;
   return TimerEnd>0?Math.Max(0,TimerEnd-now.Ticks):TimerPaused>0?TimerPaused:Duration*TimeSpan.TicksPerSecond;
  }
  internal void Resume(DateTime now){
   TimerFinished=false;TimerDraft=null;
   TimerEnd=now.Ticks+Left(now);TimerPaused=0;
  }
  internal void ResetTimer(){
   TimerEnd=TimerPaused=0;TimerFinished=false;TimerDraft=null;
  }
  internal bool Pause(DateTime now){
   if(TimerEnd<=now.Ticks)return false;
   TimerPaused=Left(now);TimerEnd=0;return true;
  }
  internal DateTime NextUtc(){
   var next=TimerEnd>0?new DateTime(TimerEnd,DateTimeKind.Utc):DateTime.MaxValue;
   foreach(var item in Items)
    if(!item.Fired&&item.Lead>=0&&item.DueUtc<next)next=item.DueUtc;
   return next;
  }
  internal List<AgendaNotice> Collect(DateTime utc,bool fullscreen,bool presenting=false){
   var due=new List<AgendaNotice>();
   if(TimerEnd!=0&&TimerEnd<=utc.Ticks){
    var end=new DateTime(TimerEnd,DateTimeKind.Utc);
    var timer=Record("Время вышло","Таймер  ·  "+AgendaDuration(TimeSpan.FromSeconds(Duration)),end,Silent||presenting||utc-end>TimeSpan.FromMinutes(5));
    timer.Countdown=true;
    due.Add(timer);
    TimerEnd=0;TimerFinished=true;
   }
   foreach(var item in Items.Where(x=>!x.Fired&&x.Lead>=0&&x.DueUtc<=utc).OrderBy(x=>x.LocalTicks)){
    var at=item.Local;
    if(item.Alarm&&item.Daily){
     // A machine can sleep for days. Keep only the most recent missed alarm.
     var local=utc.ToLocalTime();
     at=local.Date+at.TimeOfDay;
     if(at.ToUniversalTime()>utc)at=at.AddDays(-1);
     item.LocalTicks=at.AddDays(1).Ticks;
    }else item.Fired=true;
    var when=at.ToUniversalTime().AddMinutes(-item.Lead);
    string title=item.Alarm?"Будильник":"Напоминание";
    var detail=at.ToString("HH:mm")+"  ·  "+item.Title;
    due.Add(Record(title,detail,when,Silent||fullscreen||utc-when>TimeSpan.FromMinutes(5)));
   }
   Items.RemoveAll(x=>x.Alarm&&x.Fired);
   due.Sort((a,b)=>a.UtcTicks.CompareTo(b.UtcTicks));
   return due;
  }
 }
 static bool ParseAgendaTime(string text,bool timer,out TimeSpan value){
  return TimeSpan.TryParseExact((text??"").Trim(),timer?new[]{@"hh\:mm\:ss",@"h\:mm\:ss",@"mm\:ss",@"m\:ss"}:
   new[]{@"hh\:mm",@"h\:mm"},CultureInfo.InvariantCulture,out value)&&value<TimeSpan.FromDays(1)&&(!timer||value>TimeSpan.Zero);
 }
 static string AgendaDuration(TimeSpan value){
  return ((int)value.TotalHours).ToString("00")+value.ToString(@"\:mm\:ss");
 }
 static string AgendaFile{get{return Path.Combine(Profile.Home,"agenda.json");}}
 AgendaState agenda=new AgendaState();
 readonly Stopwatch elapsedWatch=new Stopwatch();
 readonly List<TimeSpan> watchLaps=new List<TimeSpan>();
 readonly Queue<AgendaNotice> agendaQueue=new Queue<AgendaNotice>();
 Action agendaRefresh;
 bool agendaSaveFailed;
 void StartAgenda(){
  if(ending||demo||checking)return;
  foreach(var file in new[]{AgendaFile,AgendaFile+".bak"}){
   if(!File.Exists(file))continue;
   try{agenda=AgendaState.Read(file);break;}catch(Exception ex){Log(ex);}
  }
  AgendaTick();
 }
 void PersistAgenda(){
  if(ending||demo||checking)return;
  try{Directory.CreateDirectory(Profile.Home);agenda.Write(AgendaFile);agendaSaveFailed=false;}
  catch(Exception e){Log(e);agendaSaveFailed=true;}
 }
 // The countdown rings at its deadline, independently of popup availability.
 // Never take focus from a game or replay the sound when returning to the desktop.
 bool DeliverAgenda(DateTime utc,bool fullscreen,Action ring,bool presenting=false){
  var due=agenda.Collect(utc,fullscreen,presenting);
  foreach(var entry in due){
   if(entry.Missed)continue;
   if(entry.Countdown&&agenda.TimerVolume>0)ring();
   if(!fullscreen)agendaQueue.Enqueue(entry);
  }
  return due.Count!=0;
 }
 static void RingAgenda(){
  try{System.Media.SystemSounds.Exclamation.Play();}catch(Exception ex){Log(ex);}
 }
 void AgendaTick(){
  if(ending||demo||checking)return;
  var utc=DateTime.UtcNow;
  bool presenting;
  if(agenda.NextUtc()<=utc&&DeliverAgenda(utc,AuraDesk.QuietMode(out presenting)||game,RingTimer,presenting)){
   PersistAgenda();
   if(agendaRefresh!=null)agendaRefresh();
   DispatchNotices();
  }
  // No background tick when there is nothing to ring. Re-check long waits
  // once a minute to follow changes of time zone and the system clock.
  var next=agenda.NextUtc();
  if(next!=DateTime.MaxValue)Defer(AgendaJob,Math.Min(60000,(next-utc).TotalMilliseconds+5),AgendaTick,true);
  else{
   DispatcherTimer pending;
   if(jobs.TryGetValue(AgendaJob,out pending)){pending.Stop();jobs.Remove(AgendaJob);}
  }
 }
}
