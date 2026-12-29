using System;

// Display-only interpolation between VXE's five-point reports. Voltage is
// load-dependent, so never use this for alerts, history, or time remaining.
internal sealed class VxeGauge {
 DateTime last;
 bool fine,charging,fromBoundary;
 int level,samples,older,previous,anchor,progress;
 // Initial local slope for a single Li-ion cell. Learn the next slope
 // from complete five-point intervals on this connection and power mode.
 const int InitialSpan=45;
 int span=InitialSpan;

 internal int? Update(int raw,int mv,bool powered,DateTime utc,bool interrupted){
  if(raw%5!=0)fine=true;
  if(fine||mv<3000||mv>4450||raw<0||raw>100){
   samples=0;return null;
  }
  int direction=powered?1:-1;
  bool reset=interrupted||samples==0||utc<last||(utc-last).TotalMinutes>5||charging!=powered;
  last=utc;
  if(reset||level!=raw){
   bool boundary=!reset&&raw-level==direction*5;
   if(!boundary)span=InitialSpan;
   else if(fromBoundary&&samples>=3){
    int measured=(mv-anchor)*direction;
    if(measured>=15&&measured<=120)span=(span+measured)/2;
   }
   level=raw;charging=powered;fromBoundary=boundary;
   samples=1;progress=0;older=previous=anchor=mv;
   return null;
  }
  // Reject isolated voltage spikes. After a reconnect, establish a fresh
  // baseline before estimating. Don't let a voltage rebound reverse progress.
  int median=older+previous+mv-Math.Min(older,Math.Min(previous,mv))-Math.Max(older,Math.Max(previous,mv));
  older=previous;previous=mv;
  if(samples<3){
   samples++;
   if(samples==3&&!fromBoundary)anchor=median;
   return null;
  }
  int delta=direction*(median-anchor);
  if(delta>=0&&delta<=Math.Max(2*span,90))
   progress=Math.Max(progress,Math.Min(4,delta*5/span));
  int value=level+direction*progress;
  return progress>0&&value>0&&value<100?(int?)value:null;
 }
}
