using System;
using System.Threading.Tasks;

internal sealed partial class Aura {
 const int UpdateInterval=10*60*1000;
 const string UpdateJob="Проверка обновлений";
 UpdatePackage available;
 Task<UpdatePackage> lookup;
 Version announced;
 Action refreshUpdate;
 bool AutoCheck{get{return !ending&&!demo&&!checking&&p.On("AutoUpdates");}}

 // Both entry points run on the dispatcher. Share a pending request, but
 // never let the background timer initiate a download or a restart.
 Task<UpdatePackage> LatestRelease(){
  if(lookup==null||lookup.IsCompleted){
   bool testing=p.On("TestReleases",false);
   lookup=Task.Run(()=>UpdatePackage.Latest(Installed,testing));
  }
  return lookup;
 }
 void ScheduleUpdates(){
  if(AutoCheck)Defer(UpdateJob,15000,PollUpdates);
  else{
   System.Windows.Threading.DispatcherTimer timer;
   if(jobs.TryGetValue(UpdateJob,out timer)){timer.Stop();jobs.Remove(UpdateJob);}
   if(toast!=null&&toastKey==null)toast.Close();
  }
 }
 async void PollUpdates(){
  if(!AutoCheck)return;
  Defer(UpdateJob,UpdateInterval,PollUpdates);
  if(updating||lookup!=null&&!lookup.IsCompleted)return;
  try{
   var request=LatestRelease();
   var result=await request;
   if(!AutoCheck||updating||lookup!=request)return;
   SetAvailable(result,false);
   DispatchNotices();
  }catch(Exception ex){
   // A temporary outage should never interrupt a game or hide a prior result.
   System.Diagnostics.Debug.WriteLine(ex.Message);
  }
 }
 void SetAvailable(UpdatePackage result,bool manual){
  bool changed=available!=null||result!=null;
  available=result;
  if(manual&&result!=null)announced=result.Version;
  if(toast!=null&&toastKey==null&&(manual||result==null||result.Version!=announced))toast.Close();
  if((manual||changed)&&refreshUpdate!=null)refreshUpdate();
 }
 bool PendingUpdate(){
  return p.On("AutoUpdates")&&!updating&&available!=null&&available.Version!=announced;
 }
}
