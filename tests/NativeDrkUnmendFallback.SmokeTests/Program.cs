using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using ActionRow=Lumina.Excel.Sheets.Action;
unsafe
{
 var actor=new Player();var enemy=new Enemy();Plugin.ObjectTable.LocalPlayer=actor;Plugin.ObjectTable.Observed=enemy;Plugin.TargetManager.Target=enemy;
 var valid=new ActionRow(3624,"Unmend",new(32),new(98),new(0),new(2),15,false,false,false,true,false,true,false,false,false,false,0,1,20,0);Plugin.DataManager.Row=valid;
 ActionManager manager=default;var ptr=&manager;var receipt=new XaiverActionRejectionBackoff();ulong visible=2;long now=1000;
 bool Ready(uint prior=0,ulong previousTarget=0,bool committed=false)=>XaiverDrkUnmendFallback.Ready(ptr,actor,enemy,visible,3617,prior,previousTarget,committed,receipt,now);
 void Check(bool b,string message){if(!b)throw new Exception(message);}
 foreach(float distance in new[]{3.001f,4f,5f,5.001f,8f,10f,20f}){enemy.Position=new(distance+1,0,0);Check(Ready(),$"native-ready Unmend at {distance}");Check(ActionManager.LastTarget==2&&ActionManager.LastRangeActor==100&&ActionManager.LastRangeTarget==200,"actual selected native IDs");}
 foreach(float distance in new[]{3f,20.01f,float.NaN}){enemy.Position=new(distance+1,0,0);Check(!Ready(),"no range expansion");}
 enemy.Position=new(5,0,0);Check(!Ready(3617,2),"legal prior GCD not replaced");
 ActionManager.PreviousRange=566;Check(Ready(3617,2),"fresh range rejection permits legal backup inside 3–5y");
 ActionManager.PreviousRange=562;Check(Ready(3617,2),"fresh LOS rejection permits legal backup only when Unmend native ready");
 ActionManager.PreviousRange=42;Check(!Ready(3617,2),"unknown native result never substitutes");ActionManager.PreviousRange=0;
 receipt.Record(3617,2,now);Check(Ready(3617,2),"exact actual prior rejection receipt");
 Check(!Ready(3617,2,true),"receipt alone never displaces committed native spender");ActionManager.PreviousRange=566;Check(Ready(3617,2,true),"native unavailable committed ranged fallback same as original priority");ActionManager.PreviousRange=0;Check(!Ready(3617,9),"different target not authorized");
 receipt.Record(3621,0xE0000000,now);Check(Ready(3621,0xE0000000),"self area submission rejected, same existing hostile fallback");Check(!Ready(3624,2),"never repeat failed Unmend same frame");
 now+=500;Check(!Ready(3617,2),"expired receipt not permission");receipt.Record(3624,2,now);Check(!Ready(),"own fallback row rejection remains bounded");receipt.Reset();
 ActionManager.UnmendRange=566;Check(!Ready(),"native Unmend range must be accepted");ActionManager.UnmendRange=562;Check(!Ready(),"native Unmend LOS veto");ActionManager.UnmendRange=0;
 ActionManager.NativeStatus=1;Check(!Ready(),"exact native status nonready");ActionManager.NativeStatus=0;ActionManager.UnmendActive=true;Check(!Ready(),"Unmend cooldown");ActionManager.UnmendActive=false;
 ActionManager.GcdActive=true;Check(!Ready(),"GCD still active");ActionManager.GcdActive=false;manager.ActionQueued=true;Check(!Ready(),"pending queue");manager.ActionQueued=false;manager.AnimationLock=.1f;Check(!Ready(),"anim lock");manager.AnimationLock=0;Plugin.Confirming=true;Check(!Ready(),"pending acceptance");Plugin.Confirming=false;
 actor.IsCasting=true;Check(!Ready(),"casting");actor.IsCasting=false;actor.Level=14;Check(!Ready(),"sync level");actor.Level=15;Check(Ready(),"learned Lv15");actor.Level=70;
 Plugin.SkillAllowed=false;Check(!Ready(),"disabled skill/timeline switch");Plugin.SkillAllowed=true;ActionManager.Adjusted=123;Check(!Ready(),"unverified morph");ActionManager.Adjusted=3624;
 Plugin.DataManager.Row=valid with{ActionCategory=new(3)};Check(!Ready(),"wrong actual spell row");Plugin.DataManager.Row=valid with{CanTargetParty=true};Check(!Ready(),"friendly row");Plugin.DataManager.Row=valid;
 enemy.StatusFlags=StatusFlags.None;Check(!Ready(),"non-engaged target never pulls");enemy.StatusFlags=StatusFlags.InCombat;enemy.Damageable=false;Check(!Ready(),"immune target");enemy.Damageable=true;Plugin.ObjectTable.Observed=null;Check(!Ready(),"disappeared target");Plugin.ObjectTable.Observed=enemy;
 Plugin.TargetManager.Target=null;Check(!Ready(),"manual selection changed between frame and fallback");visible=0;Check(Ready(),"same controller soft target with no visible target");Plugin.TargetManager.Target=enemy;visible=2;
 Plugin.Condition[ConditionFlag.InCombat]=false;Check(!Ready(),"no pull outside combat");Plugin.Condition[ConditionFlag.InCombat]=true;Plugin.Condition[ConditionFlag.Unconscious]=true;Check(!Ready(),"death");Plugin.Condition[ConditionFlag.Unconscious]=false;
 Plugin.IsTraining=true;Check(!Ready(),"training no secondary");Plugin.IsTraining=false;Plugin.IsTeachingProbe=true;Check(!Ready(),"preview no second submission");Plugin.IsTeachingProbe=false;Plugin.Transitioning=true;Check(!Ready(),"transition");Plugin.Transitioning=false;Plugin.ViewingCutscene=true;Check(!Ready(),"cutscene");Plugin.ViewingCutscene=false;Plugin.ClientState.IsPvP=true;Check(!Ready(),"PvP excluded");Plugin.ClientState.IsPvP=false;
 // Source-linked classifier: check the old first-veto order and preserve short-circuit receipt reads.
 int cases=0;
 foreach(bool missing in new[]{false,true})
 foreach(bool queued in new[]{false,true})
 foreach(bool confirming in new[]{false,true})
 foreach(float animation in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,-.1f,0f,.3f})
 foreach(bool teaching in new[]{false,true})
 foreach(bool casting in new[]{false,true})
 {
  manager.ActionQueued=queued;manager.AnimationLock=animation;Plugin.Confirming=confirming;
  XaiverTeachingForecast.Active=teaching;actor.StatusFlags=casting?StatusFlags.IsCasting:StatusFlags.None;
  Plugin.ConfirmationReads=0;
  var expected=missing?XaiverDecisionReason.TankActionManagerUnavailable:
   queued?XaiverDecisionReason.NativeQueuePending:confirming?XaiverDecisionReason.NativeConfirmationPending:
   !float.IsFinite(animation)?XaiverDecisionReason.NativeInvalidAnimationLock:
   animation>0&&!teaching?XaiverDecisionReason.AnimationLock:
   casting?XaiverDecisionReason.NativeCasting:(XaiverDecisionReason?)null;
  Check(XaiverTankRuntimeDiagnostics.BusyReason(missing?null:ptr,actor,now)==expected,"exact original tank gate order");
  Check(Plugin.ConfirmationReads==(missing||queued?0:1),"do not introduce or duplicate stateful receipt reads");
  cases++;
 }
 foreach(float remaining in new[]{float.NaN,float.PositiveInfinity,float.NegativeInfinity,-.1f,0f,.3f})
  Check(XaiverTankRuntimeDiagnostics.GcdRemainingReason(remaining)==(!float.IsFinite(remaining)?XaiverDecisionReason.TankInvalidGcdRemaining:(XaiverDecisionReason?)null),"exact original GCD finite check");
 foreach(int blood in new[]{-1,0,50,100,101,255})
  Check(XaiverTankRuntimeDiagnostics.DrkGaugeReason(blood)==(blood>100?XaiverDecisionReason.TankInvalidDrkGauge:(XaiverDecisionReason?)null),"exact original DRK gauge bound");
 foreach(var reason in new[]{XaiverDecisionReason.TankActionManagerUnavailable,XaiverDecisionReason.TankInvalidGcdRemaining,XaiverDecisionReason.TankInvalidDrkGauge,XaiverDecisionReason.NativeRejectionBackoff})
  Check(XaiverDiagnosticReasonPolicy.IsExplicitWait(reason),"anonymous tank wait retains typed reason");
 // Reproduce the handoff race: decision earlier in frame allows weave, then the real
 // clock advances or the native queue becomes busy before actual submission.
 actor.StatusFlags=StatusFlags.None; manager.ActionQueued=false; manager.AnimationLock=0; Plugin.Confirming=false; XaiverTeachingForecast.Active=false;
 ActionManager.GcdActive=true; ActionManager.Cycle=2.5f; ActionManager.Elapsed=.65f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==null,"first real slot");
 ActionManager.Elapsed=1.55f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,1,now)==null,"second real slot");
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,2,now)==XaiverDecisionReason.NoWeaveWindow,"third slot blocked");
 ActionManager.Elapsed=1.90f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,1,now)==XaiverDecisionReason.NoWeaveWindow,"stale second slot cannot clip GCD");
 ActionManager.Elapsed=2.50f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==XaiverDecisionReason.NoWeaveWindow,"active flag stale at expired timer blocks ability");
 ActionManager.GcdActive=false;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,2,now)==XaiverDecisionReason.NoWeaveWindow,"GCD handoff wins when ready");
 ActionManager.GcdActive=true; ActionManager.Elapsed=.60f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now,medicine:true)==null,"existing early medicine threshold preserved");
 ActionManager.Elapsed=.70f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now,medicine:true)==XaiverDecisionReason.NoWeaveWindow,"late medicine not sent");
 manager.ActionQueued=true; Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==XaiverDecisionReason.NativeQueuePending,"native queue never bypassed"); manager.ActionQueued=false;
 Plugin.Confirming=true; Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==XaiverDecisionReason.NativeConfirmationPending,"native confirmation never bypassed"); Plugin.Confirming=false;
 manager.AnimationLock=.30f; Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==XaiverDecisionReason.AnimationLock,"animation lock never bypassed"); manager.AnimationLock=0;
 ActionManager.Cycle=1.5f; ActionManager.Elapsed=.5f; Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,1,now)==XaiverDecisionReason.NoWeaveWindow,"short cycle max one");
 ActionManager.Cycle=2.5f; ActionManager.Elapsed=float.NaN; Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==XaiverDecisionReason.TankInvalidGcdRemaining,"invalid native clock rejected");
 // Level-70 DRK native prequeue: no cooldown bypass, only exact shared group and native non-recast status.
 ActionManager.Cycle=2.5f; ActionManager.Elapsed=2.20f; ActionManager.GcdActive=true; ActionManager.NativeStatus=0;
 ActionManager.Shared=57; ActionManager.Primary=57; ActionManager.Additional=-1; ActionManager.MissingSpecific=false;
 Plugin.DataManager.Row=valid with { RowId=3623, Name="Syphon Strike", ActionCategory=new(3), ClassJobLevel=2, Range=3 };
 bool Prequeue(uint row=3623,ulong target=2,uint clock=3617,float ahead=.35f)=>XaiverDrkNativeGcdQueue.Ready(ptr,actor,clock,row,target,now,ahead);
 Check(Prequeue()&&!ActionManager.LastCheckRecast,"exact level70 GCD inside 350ms only ignores shared recast for readiness");
 Check(!Prequeue(ahead:0)&&!Prequeue(ahead:.10f)&&Prequeue(ahead:.30f)&&Prequeue(ahead:.50f),"configured 0/.10/.30/.50 actually changes native readiness");
 ActionManager.Elapsed=2.04f;Check(!Prequeue(ahead:.35f)&&Prequeue(ahead:.50f),"wider legal window opens earlier");
 ActionManager.Elapsed=1.99f;Check(!Prequeue(ahead:9f)&&!Prequeue(ahead:float.NaN),"invalid or oversized values never bypass maximum native window");ActionManager.Elapsed=2.20f;
 Check(!XaiverDrkNativeGcdQueue.InWindow(2.5f,2.1f,.35f)&&!XaiverDrkNativeGcdQueue.InWindow(2.5f,2.5f,.35f),"never early outside window or when GCD is ready");
 Check(XaiverDrkNativeGcdQueue.StableUntilHandoff(2f,.3f)&&!XaiverDrkNativeGcdQueue.StableUntilHandoff(.2f,.3f),"protect expiring combo/proc");
 Check(!Prequeue(7390)&&!Prequeue(clock:999),"ability/unknown clock rejected");
 ActionManager.Primary=23;Check(!Prequeue(),"no shared recast group"); ActionManager.Additional=57;manager.Detail.IsActive=true;Check(!Prequeue(),"independent recast must be ready");manager.Detail.IsActive=false;Check(Prequeue(),"additional shared group and independent cooldown checked");ActionManager.MissingSpecific=true;Check(!Prequeue(),"unavailable independent cooldown");ActionManager.MissingSpecific=false;ActionManager.Primary=57;ActionManager.Additional=-1;
 ActionManager.NativeStatus=7;Check(!Prequeue(),"native other reason enforced");ActionManager.NativeStatus=0;
 ActionManager.Elapsed=2.0f;Check(!Prequeue(),"too early");ActionManager.Elapsed=2.20f;ActionManager.GcdActive=false;Check(!Prequeue(),"normal GCD lane owns ready clock");ActionManager.GcdActive=true;
 manager.ActionQueued=true;Check(!Prequeue(),"do not overwrite game queue");manager.ActionQueued=false;Plugin.Confirming=true;Check(!Prequeue(),"pending confirmation wins");Plugin.Confirming=false;manager.AnimationLock=.2f;Check(!Prequeue(),"animation lock wins");manager.AnimationLock=0;actor.StatusFlags=StatusFlags.IsCasting;Check(!Prequeue(),"casting wins");actor.StatusFlags=StatusFlags.None;
 actor.Level=69;Check(!Prequeue(),"initial scope only sync70");actor.Level=70;Plugin.IsTraining=true;Check(!Prequeue(),"training never queues");Plugin.IsTraining=false;
 Plugin.SkillAllowed=false;Check(!Prequeue(),"disabled row");Plugin.SkillAllowed=true;enemy.Damageable=false;Check(!Prequeue(),"immune target");enemy.Damageable=true;ActionManager.PreviousRange=566;Check(!Prequeue(),"range denied");ActionManager.PreviousRange=0;
 actor.IsCasting=true;Check(!Prequeue(),"native casting property also enforced");actor.IsCasting=false;
 Plugin.DataManager.Row=valid with { RowId=3621, Name="Unleash", ActionCategory=new(2), ClassJobLevel=6, CanTargetSelf=true, CanTargetHostile=false, EffectRange=5, Range=0 };
 Check(Prequeue(3621,0xE0000000)&&!Prequeue(3621,2),"exact self circle only self target");
 Plugin.DataManager.Row=valid with { RowId=3623, Name="Syphon Strike", ActionCategory=new(3), ClassJobLevel=2, Range=3, TargetArea=true };
 Check(!Prequeue(),"ground target prohibited");
 Plugin.DataManager.Row=valid with { RowId=3623, Name="Syphon Strike", ActionCategory=new(3), ClassJobLevel=2, Range=3, AffectsPosition=true };
 Check(!Prequeue(),"movement action prohibited");
 // One continuous native clock crosses from two legal weave slots to actual next-GCD queue.
 Plugin.DataManager.Row=valid with { RowId=3623, Name="Syphon Strike", ActionCategory=new(3), ClassJobLevel=2, Range=3 };
 ActionManager.Cycle=2.5f;ActionManager.GcdActive=true;ActionManager.Elapsed=.65f;
 Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,0,now)==null,"cycle first weave");
 ActionManager.Elapsed=1.50f;Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,1,now)==null,"cycle second weave");
 ActionManager.Elapsed=2.20f;Check(XaiverTankWeaveHandoff.Blocked(ptr,actor,3617,2,now)==XaiverDecisionReason.NoWeaveWindow&&Prequeue(),"third weave is denied and GCD can queue instead");
 var ticket=new XaiverDrkGcdQueueCycle();Check(ticket.TryMark()&&!ticket.TryMark(),"only one native prequeue attempt in same cycle, even on rejection");ticket.Reset();Check(ticket.TryMark(),"new real cycle may attempt again");
 // Actual shared dispatcher guard is source-linked. Cover the existing 21 real job profiles
 // using their already-pinned starter keys and exact scope/target timing checks.
 var normalJobs=new uint[]{19,21,32,37,20,22,30,34,39,41,23,31,38,25,27,35,42,24,28,33,40};
 var allReceipt=new XaiverOrdinaryGcdQueueReceipt();
 foreach(var job in normalJobs)
 {
  var rules=XaiverRotationEngine.FindPve(job)!;actor.ClassJob=new(job);actor.Level=90;
  var action=XaiverPveActionIdentity.RowIds.First(r=>XaiverPveActionIdentity.Key(r)==rules.StarterAction);
  Plugin.DataManager.Row=valid with {RowId=action,Name=rules.StarterAction,ClassJob=new(rules.BaseJobRow),ActionCategory=new(rules.Adapter is XaiverPveAdapterKind.Caster or XaiverPveAdapterKind.Healer?2u:3u),ClassJobLevel=1,Range=25};
  Plugin.GcdQueueAheadSeconds=.35f; ActionManager.Cycle=2.5f; ActionManager.Elapsed=2.20f;ActionManager.GcdActive=true;
  using (XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
  {
   Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,action),$"{rules.Code} ordinary GCD queue window");
   Check(XaiverOrdinaryGcdQueue.Ready(ptr,action,2),$"{rules.Code} existing native-ready selected GCD");
   Check(XaiverOrdinaryGcdQueue.TrySubmit(ptr,action,2)&&!XaiverOrdinaryGcdQueue.TrySubmit(ptr,action,2),$"{rules.Code} one native queue attempt");
  }
  Check(!XaiverOrdinaryGcdQueue.Active,"scope closes without changing normal lane");
 }
 actor.ClassJob=new(32);actor.Level=70;Plugin.DataManager.Row=valid with{RowId=3617,Name="Hard Slash",ClassJob=new(32),ActionCategory=new(3),ClassJobLevel=1};
 Plugin.TimelinePlayback.IsArmed=true;using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))Check(!XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"armed timeline remains sole owner");Plugin.TimelinePlayback.IsArmed=false;
 Plugin.TimelinePlayback.IsAutoFollowEnabled=true;using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))Check(!XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"auto follow keeps current ownership");Plugin.TimelinePlayback.IsAutoFollowEnabled=false;
 Plugin.TimelineExecutor.Active=true;using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))Check(!XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"executor ownership keeps native queue untouched");Plugin.TimelineExecutor.Active=false;
 Plugin.GcdQueueAheadSeconds=0;using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))Check(!XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"global setting zero prevents queue across job adapters");
 Plugin.GcdQueueAheadSeconds=.35f;allReceipt.Reset();using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
 {
  Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"current target queue");Plugin.TargetManager.Target=null;Check(!XaiverOrdinaryGcdQueue.TrySubmit(ptr,3617,2),"target change cancels queue");Plugin.TargetManager.Target=enemy;manager.ActionQueued=true;Check(!XaiverOrdinaryGcdQueue.TrySubmit(ptr,3617,2),"existing native queue cannot be overwritten");manager.ActionQueued=false;
 }
 actor.ClassJob=new(24);actor.Level=90;var ally=new Player{GameObjectId=3,ClassJob=new(21)};Plugin.PartyList=[new PartyMember{GameObject=ally}];
 Plugin.DataManager.Row=valid with{RowId=120,Name="Cure",ClassJob=new(6),ActionCategory=new(2),ClassJobLevel=2,CanTargetHostile=false,CanTargetParty=true,Cast100ms=15,Range=30};allReceipt.Reset();
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
 {Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,119),"healer common window");Check(XaiverOrdinaryGcdQueue.Ready(ptr,120,3)&&!XaiverOrdinaryGcdQueue.Ready(ptr,120,999),"living party member only");}
 Plugin.PartyList=[];
 Check(!XaiverOrdinaryGcdQueue.OrdinaryKey("Eukrasian Dosis")&&!XaiverOrdinaryGcdQueue.OrdinaryKey("Ten Chi Jin")&&!XaiverOrdinaryGcdQueue.OrdinaryKey("Standard Step"),"special sequence remains native-ready");
 Console.WriteLine("PASS: source-linked shared queue across all 21 actual job profiles, single-attempt, timeline/setting/target gates.");
 Console.WriteLine("PASS source-linked DRK early GCD queue: conservative window, exact row/target/shared vs individual recast, native gates and one attempt per cycle.");
 Console.WriteLine("PASS source-linked GCD handoff: two slots, late slot/item denial, native queue/confirmation/lock preserved.");
 Console.WriteLine($"PASS source-linked ordinary tank gate diagnostics: {cases} combinations, exact original evaluation order and no extra receipt reads; GCD and DRK bounds.");
 Console.WriteLine("PASS exact native DRK Unmend fallback (3–20y, prior rejection/range receipt, target and queue guards, no pull or duplicate).");
}
