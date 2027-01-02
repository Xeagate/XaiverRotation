using XaiverRotation.Engine;
var jobs=XaiverRoleLab.Jobs.Select(x=>x.Row).ToArray();
int total=0, failed=0, groupCount=0, groupFailures=0;
string group="";
void Check(bool good,string scenario){
 total++;groupCount++;
 if(!good){failed++;groupFailures++;Console.WriteLine($"FAIL {group}: {scenario}");}
}
void Run(string name,Action test){
 group=name;groupCount=groupFailures=0;
 try{test();}catch(Exception ex){failed++;groupFailures++;Console.WriteLine($"ERROR {name}: {ex.Message}");}
 Console.WriteLine($"GROUP {name}: {groupCount-groupFailures}/{groupCount}, failures={groupFailures}");
}
Run("mode and independent selected pull",()=>{
 foreach(var job in jobs){
  var state=new XaiverFloatingControlState();var pull=new XaiverSelectedPull();
  void Click(XaiverFloatingMode mode,uint selected)=>XaiverJobAttackSelection.Apply(mode,selected,job,
    auto=>state.Select(auto?XaiverFloatingMode.Auto:XaiverFloatingMode.Manual),()=>state.Select(XaiverFloatingMode.Off));
  Click(XaiverFloatingMode.Auto,job+100);Check(!state.IsEnabled,"other job preview cannot start");
  Click(XaiverFloatingMode.Auto,job);Check(state.IsEnabled&&!pull.CanAttempt(false,true,false,true,false),"no opt-in implicit");
  Check(pull.CanAttempt(true,true,false,true,false)&&!pull.CanAttempt(true,true,false,true,true),"explicit pull training gate");
  pull.MarkSubmitted(1,2);Click(XaiverFloatingMode.Manual,job);Check(!pull.CanAttempt(true,true,false,true,false),"accepted pull survives mode change");
  Click(XaiverFloatingMode.Off,job+100);Check(!state.IsEnabled,"global off from preview intentionally stops");
  Click(XaiverFloatingMode.Auto,job);pull.ObserveContext(1,2,true);Check(!pull.AwaitingCombat,"actual combat ends pull latch");
 }
});
Run("session actor/job/map/target identity",()=>{
 foreach(var job in jobs){
  var run=new XaiverAutoRun(job,100,200,300);
  Check(run.IsValid&&run.CanContinue(run,true,false,true),"valid current session");
  foreach(var changed in new[]{run with{Job=job+100},run with{Actor=101},run with{Target=201},run with{Territory=301}})
   Check(!run.CanContinue(changed,true,false,true),"changed session cannot silently continue");
  Check(!run.CanContinue(run,false,false,true)&&!run.CanContinue(run,true,true,true)&&!run.CanContinue(run,true,false,false),"combat/PvP/window ownership");
  Check(!(run with{Actor=XaiverTargetRanking.NoNativeTarget}).IsValid&&!(run with{Target=XaiverTargetRanking.NoNativeTarget}).IsValid,"sentinel not live identity");
 }
});
Run("death/raise and positive encounter witness",()=>{
 foreach(var job in jobs){
  var r=new XaiverEncounterRecovery();Check(r.Observe(true,true,false,false,0)==XaiverRecoveryDecision.Continue,"alive combat");
  Check(r.Observe(false,false,true,false,100)==XaiverRecoveryDecision.Suspend,"dead with living ally");
  Check(r.Observe(false,false,true,false,200)==XaiverRecoveryDecision.Wait,"no actions while dead");
  Check(r.Observe(true,true,true,false,250)==XaiverRecoveryDecision.ResumeCurrentFight,"legitimate same-fight raise");
  r.Reset();r.Observe(true,true,false,false,1000);r.Observe(false,false,false,false,1100);
  Check(r.Observe(true,true,false,false,1101)==XaiverRecoveryDecision.Wait,"fresh local combat flag alone not proof");
  Check(r.Observe(true,true,true,false,11100)==XaiverRecoveryDecision.RequireRearm,"late evidence does not revive expired encounter");
  Check(r.Observe(true,true,true,false,11101)==XaiverRecoveryDecision.RequireRearm,"explicit reset required");
 }
});
Run("post-combat stop clock and setting changes",()=>{
 foreach(var delay in new[]{1,8,60}){
  var s=new XaiverPostCombatStop();
  Check(!s.Observe(true,false,0,delay)&&s.RemainingSeconds is null,"pre-pull idle does not stop");
  Check(!s.Observe(true,true,10,delay),"combat begins");
  Check(!s.Observe(true,false,100,delay)&&s.RemainingSeconds==delay,"observed edge starts timer");
  Check(!s.Observe(true,false,100+delay*1000-1,delay)&&s.RemainingSeconds==1,"boundary not early");
  Check(s.Observe(true,false,100+delay*1000,delay)&&s.RemainingSeconds==0,"exact elapsed boundary");
  Check(!s.Observe(true,true,200+delay*1000,delay)&&s.RemainingSeconds is null,"reentry clears");
  Check(!s.Observe(false,false,201+delay*1000,delay)&&s.RemainingSeconds is null,"disable cancels");
  Check(!s.Observe(true,false,0,delay),"stale clock cannot stop");
 }
});
Run("auto target option masks and last-option consent",()=>{
 foreach(var raw in Enumerable.Range(0,32)){
  var mask=(XaiverAutoTargetOptions)raw;
  var normalized=XaiverAutoTargetPolicy.Normalize(mask);
  Check(normalized!=0&&(normalized&~XaiverAutoTargetOptions.All)==0,"normalize exact flags");
  foreach(var priority in Enum.GetValues<XaiverTargetPriority>()){
   var effective=XaiverAutoTargetPolicy.Effective(mask,priority);
   Check(XaiverAutoTargetPolicy.Allows(mask,effective),"effective always allowed");
   var next=XaiverAutoTargetPolicy.Next(mask,priority);
   Check(XaiverAutoTargetPolicy.Allows(mask,next),"cycle always allowed");
  }
  foreach(var p in new[]{XaiverTargetPriority.HighestHp,XaiverTargetPriority.LowestHp,XaiverTargetPriority.HighestHpPercent,XaiverTargetPriority.LowestHpPercent}){
   var ok=XaiverAutoTargetPolicy.TryChange(mask,p,false,out var nextMask);
   Check(nextMask!=0,"last option cannot be disabled");
   if(ok)Check(!XaiverAutoTargetPolicy.Allows(nextMask,p),"removed option does not survive");
  }
 }
});
Run("visible auto selection loss receipt and user clear",()=>{
 foreach(var job in jobs){
  var s=new XaiverAutoTargetSync();s.ModeChanged(true,10);s.ObserveSelected(10,true);
  Check(!s.Pending&&s.PreviouslyEligibleSelection==10,"preserve valid visible choice");
  s.ObserveSelected(10,false,XaiverAutoTargetLoss.Range);Check(s.Pending,"range loss one replacement");
  s.ObserveSelected(0,false,XaiverAutoTargetLoss.None);Check(!s.Pending,"manual clear cancels range receipt");
  s.ModeChanged(true,10);s.ObserveSelected(10,true);s.ObserveSelected(0,false,XaiverAutoTargetLoss.NativeUnavailable);
  Check(s.Pending&&!s.TryTakeVisibleSelection(true,false,true,11,0),"timeline owns selection");
  Check(!s.TryTakeVisibleSelection(true,false,false,XaiverTargetRanking.NoNativeTarget,0)&&s.Pending,"invalid sentinel not receipt");
  Check(s.TryTakeVisibleSelection(true,false,false,11,0)&&!s.TryTakeVisibleSelection(true,false,false,12,0),"one exact replacement");
 }
});
Run("GCD queue clock and receipt lifecycle",()=>{
 foreach(var job in jobs){
  var r=new XaiverOrdinaryGcdQueueReceipt();
  r.Observe(100,job,57,true,2.20f);Check(r.TryMark()&&!r.TryMark(),"one attempt per cycle");
  r.Observe(100,job,57,true,2.25f);Check(r.Attempted,"same clock keeps receipt");
  r.Observe(100,job,57,true,.4f);Check(!r.Attempted&&r.TryMark(),"native recast restart re-arms");
  r.Observe(100,job,57,false,0);Check(!r.Attempted,"native ready lane releases old receipt");
  r.TryMark();r.Observe(101,job,57,true,.2f);Check(!r.Attempted,"actor change resets");
  r.TryMark();r.Observe(101,job+100,57,true,.2f);Check(!r.Attempted,"job change resets");
  r.TryMark();r.Observe(101,job+100,58,true,.2f);Check(!r.Attempted,"native recast group change resets");
  Check(XaiverGcdQueueTiming.InWindow(2.5f,2.25f,.35f)&&!XaiverGcdQueueTiming.InWindow(2.5f,2.25f,0),"late native window and zero option");
  Check(!XaiverGcdQueueTiming.InWindow(2.5f,float.NaN,.35f)&&!XaiverGcdQueueTiming.InWindow(2.5f,2.5f,.35f),"invalid/ready clock not speculative");
 }
});
Run("native rejection backoff target/row/expiry/reset",()=>{
 foreach(var job in jobs){
  var backoff=new XaiverActionRejectionBackoff();backoff.Record(10,20,1000);
  Check(backoff.IsBlocked(10,20,1499)&&!backoff.IsBlocked(10,20,1500),"exact 500ms expiry");
  backoff.Record(10,20,2000);
  Check(!backoff.IsBlocked(10,21,2001)&&!backoff.IsBlocked(11,20,2001),"different aim or action independently allowed");
  Check(!backoff.IsBlocked(10,20,1999),"backwards clock clears stale evidence");
  backoff.Record(10,20,3000);backoff.Reset();Check(!backoff.IsBlocked(10,20,3000),"session reset");
  for(uint i=1;i<=65;i++)backoff.Record(i,20,4000+i);
  Check(!backoff.IsBlocked(1,20,4100)&&backoff.IsBlocked(65,20,4100),"bounded oldest evidence evicted");
 }
});
Run("training pending native scope/queue/cast and stale expiration",()=>{
 foreach(var job in jobs){
  var p=new XaiverTeachingPendingHighlight();
  var s=new XaiverTeachingPendingHighlight.Scope(job,1,2,3,true);
  p.Accept(s,10,5,100);
  Check(p.Resolve(s,11,10,0,5,4,120,out var held)==10&&held,"exact queue holds highlight");
  Check(p.Resolve(s,11,0,10,5,4,140,out held)==10&&held,"same cast holds");
  var changed=s with{Target=4};
  Check(p.Resolve(changed,11,0,0,5,5,150,out held)==11&&!held,"target change cancels old highlight");
  p.Accept(s,10,6,200);
  Check(p.Resolve(s,11,12,0,6,5,220,out held)==0&&!held,"unrelated native action not old advice");
  p.Accept(s,10,7,300);
  Check(p.Resolve(s,11,0,0,7,6,1301,out held)==11&&!held,"sequence-only lease expires");
 }
});
Run("job workspace display selection and live switch",()=>{
 foreach(var job in jobs){
  var workspace=new XaiverJobWorkspaceSelection();workspace.Observe(job);
  Check(workspace.Selected==job,"initial follows real job");
  var other=jobs.First(x=>x!=job);workspace.Browse(other);workspace.Observe(job);
  Check(workspace.Selected==other,"browsing does not change on same live job");
  workspace.Observe(999);Check(workspace.Selected==other,"unsupported transient retains preview");
  workspace.FollowOnNextView();workspace.Observe(job);Check(workspace.Selected==job,"explicit follow");
  workspace.Observe(other);Check(workspace.Selected==other,"actual job switch");
 }
});
Run("skill parent/morph and per-job switch isolation",()=>{
 foreach(var job in jobs){
  var prefs=new Dictionary<uint,HashSet<uint>>();
  Check(XaiverSkillSwitches.Set(prefs,job,10,false),"parent disabled");
  Check(!XaiverSkillSwitches.Allows(prefs,job,10,11)&&XaiverSkillSwitches.Allows(prefs,job+100,10,11),"parent/morph and job isolation");
  Check(XaiverSkillSwitches.Set(prefs,job,10,true)&&XaiverSkillSwitches.Allows(prefs,job,10,11),"parent restore");
  XaiverSkillSwitches.Set(prefs,job,11,false);Check(!XaiverSkillSwitches.Allows(prefs,job,10,11)&&XaiverSkillSwitches.Allows(prefs,job,10),"individual morph only");
 }
});
Run("cooldown medicine exact native request/recast/resume",()=>{
 foreach(var job in jobs){
  var w=new XaiverCooldownMedicineWindow();var s=new XaiverTimedMedicineWindow.Scope(1,job,2,1000);
  w.Activate(true,false,s,true,200);
  bool At(long t,bool timer=false,bool ready=true,bool legal=true,uint native=200)=>w.MayAttempt(1000+t,t,1,job,2,true,200,native,timer,ready,legal);
  Check(!At(100,legal:false)&&At(120)&&!w.Claim(1121,200)&&w.Claim(1120,200),"only exact offered request");
  Check(!At(140)&&!At(160,timer:true)&&At(180),"observe timer active before retry");
  w.Claim(1180,200);w.Suspend();w.Activate(false,true,s,true,200);
  Check(!At(200),"same scope resume preserves request");
  w.Activate(true,false,s with{StartedAt=999},true,200);
  Check(!At(300),"stale scope never re-arms");
 }
});
Run("elapsed medicine schedule, item, consent and resume",()=>{
 foreach(var job in jobs){
  var w=new XaiverTimedMedicineWindow();var s=new XaiverTimedMedicineWindow.Scope(1,job,2,1000);var plan=new XaiverTimedMedicinePlan(10,20,-1);
  w.Activate(true,false,s,true,plan,200);
  bool At(long t,bool legal=true,uint item=200,long? elapsed=null)=>w.MayAttempt(1000+t,elapsed??t,1,job,2,true,plan,item,legal);
  Check(!At(9999)&&!At(10000,legal:false)&&At(10000),"only due/legal observed slot");
  w.Accepted();Check(!At(10001),"accepted slot cannot repeat");
  w.Suspend();w.Activate(false,true,s,true,plan,200);
  Check(!At(10002)&&At(20000),"resume same scope preserves consumed slot");
  w.Accepted();Check(!At(20001),"second accepted");
  w.Activate(true,false,s with{StartedAt=50000},true,plan,200);
  Check(!w.MayAttempt(60000,12000,1,job,2,true,plan,200,true),"observed elapsed mismatch invalidates");
 }
});
Run("shared party effect exact identity, duration and ownership scope",()=>{
 foreach(var id in new uint[]{141,786,1185,1297,1822,1878,2599,2703,2964,3685}){
  Check(XaiverBurstWindow.SelectObservedPartyBuffSeconds(0,id,12)==12,"actual received effect");
  Check(XaiverBurstWindow.SelectObservedPartyBuffSeconds(3,id,0)==3&&XaiverBurstWindow.SelectObservedPartyBuffSeconds(3,id,float.NaN)==3,"invalid duration not authority");
 }
 foreach(var id in new uint[]{1239,2722,1221,3183,3849,49})
  Check(XaiverBurstWindow.SelectObservedPartyBuffSeconds(0,id,12)==0,"own marker, target debuff or unrelated status not party effect");
});
Run("native weave and lock bounds",()=>{
 foreach(var job in jobs){
  Check(XaiverWeaveBudget.CanWeave(0,2.4f,false)&&XaiverWeaveBudget.CanFitTwo(2.4f),"ordinary two slots");
  Check(!XaiverWeaveBudget.CanWeave(2,2.4f,false)&&!XaiverWeaveBudget.CanWeave(1,2.4f,true),"ordinary/short weave limits");
  Check(!XaiverWeaveBudget.CanWeave(0,2.4f,false,.1f)&&!XaiverWeaveBudget.CanWeave(0,.2f,false),"animation and clip");
  Check(!XaiverWeaveBudget.CanWeave(0,float.NaN,false)&&!XaiverWeaveBudget.CanWeave(-1,2.4f,false),"invalid native bounds");
 }
});
Run("overlay login/transition/preview gate",()=>{
 foreach(var mode in Enum.GetValues<XaiverOverlayVisibilityMode>())
 foreach(var combat in new[]{false,true})foreach(var duty in new[]{false,true}){
  Check(!XaiverOverlayVisibility.Allows(mode,false,false,false,combat,duty,false,false),"logged-out hidden in every live mode");
  Check(!XaiverOverlayVisibility.Allows(mode,true,true,true,combat,duty,false,false),"transition hidden");
  Check(!XaiverOverlayVisibility.Allows(mode,true,false,false,combat,duty,false,false),"incomplete local actor hidden");
  Check(XaiverOverlayVisibility.Allows(mode,true,true,false,combat,duty,false,false,preview:true),"explicit in-game preview");
  Check(XaiverOverlayVisibility.Allows(mode,false,false,false,combat,duty,false,false,preview:true,offlinePreview:true),"separate offline locator allowed only by explicit scope");
 }
});
Run("diagnostics de-duplication and job transition",()=>{
 foreach(var job in jobs){
  var j=new XaiverRuntimeGateJournal();var state=new XaiverRuntimeGateState(job,XaiverFloatingMode.Auto,false,true,true,false,false,"repro");
  Check(j.ShouldRecord(state,100)&&!j.ShouldRecord(state,5099)&&j.ShouldRecord(state,5100),"unchanged state interval");
  Check(j.ShouldRecord(state with{Job=job+100},5101),"different job immediately recorded");
  Check(!j.ShouldRecord(state with{Job=0},5101),"invalid job not logged");
 }
});
Console.WriteLine($"SCENARIO TOTAL {total-failed}/{total}; failures={failed}");
return failed==0?0:1;
