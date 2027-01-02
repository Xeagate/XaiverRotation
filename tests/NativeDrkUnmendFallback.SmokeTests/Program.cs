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
 bool Ready(uint prior=0,ulong previousTarget=0,bool committed=false,bool freshAreaLoss=false)=>XaiverDrkUnmendFallback.Ready(ptr,actor,enemy,visible,3617,prior,previousTarget,committed,receipt,now,freshAreaLoss);
 void Check(bool b,string message){if(!b)throw new Exception(message);}
 foreach(float distance in new[]{3.001f,4f,5f,5.001f,8f,10f,20f}){enemy.Position=new(distance+1,0,0);Check(Ready(),$"native-ready Unmend at {distance}");Check(ActionManager.LastTarget==2&&ActionManager.LastRangeActor==100&&ActionManager.LastRangeTarget==200,"actual selected native IDs");}
 foreach(float distance in new[]{3f,20.01f,float.NaN}){enemy.Position=new(distance+1,0,0);Check(!Ready(),"no range expansion");}
 // The UI/planar hitbox distance can say near while the native range check disagrees.
 // Require a pinned, enabled melee starter and its actual recognized native veto before using a native-ready ranged fallback.
 Plugin.DataManager.ExtraRows[3617]=valid with{RowId=3617,Name="Hard Slash",ClassJobLevel=1,ActionCategory=new(3),Range=-1};
 foreach(float edge in new[]{1.7f,2.63f,3f})
 {
  enemy.Position=new(edge+enemy.HitboxRadius,0,0);
  Check(XaiverMeleeUptime.TankNear(edge,false)&&!Ready(),"within nominal 3y and native melee legal: no ranged replacement");
  ActionManager.PreviousRange=566;Check(Ready(),"1.7/2.63/3y geometry but affirmative native melee range veto: independently legal ranged fallback");
  ActionManager.PreviousRange=562;Check(Ready(),"affirmative native sight veto and independently legal ranged fallback");
  ActionManager.PreviousRange=42;Check(!Ready(),"unknown native result does not grant alternate");
  ActionManager.PreviousRange=566;Plugin.DisabledRows.Add(3617);Check(!Ready(),"disabled starter cannot serve as native near-range proof");Plugin.DisabledRows.Clear();
  ActionManager.UnmendRange=566;Check(!Ready(),"native veto on alternate remains binding");ActionManager.UnmendRange=0;ActionManager.PreviousRange=0;
 }
 Plugin.DataManager.ExtraRows.Remove(3617);
 enemy.Position=new(5,0,0);Check(!Ready(3617,2),"legal prior GCD not replaced");
 ActionManager.PreviousRange=566;Check(Ready(3617,2),"fresh range rejection permits legal backup inside 3–5y");
 ActionManager.PreviousRange=562;Check(Ready(3617,2),"fresh LOS rejection permits legal backup only when Unmend native ready");
 ActionManager.PreviousRange=42;Check(!Ready(3617,2),"unknown native result never substitutes");ActionManager.PreviousRange=0;
 receipt.Record(3617,2,now);Check(Ready(3617,2),"exact actual prior rejection receipt");
 Check(!Ready(3617,2,true),"receipt alone never displaces committed native spender");ActionManager.PreviousRange=566;Check(Ready(3617,2,true),"native unavailable committed ranged fallback same as original priority");ActionManager.PreviousRange=0;Check(!Ready(3617,9),"different target not authorized");
 // Source-linked multi-target handoff: the actual old fallback rejected a self-targeted
 // area candidate without a native receipt, even after its final three-target proof vanished.
 const ulong self=0xE0000000;
 var three=new[]{new XaiverAoeEnemy(2,new(4,0)),new XaiverAoeEnemy(3,new(2,0)),new XaiverAoeEnemy(4,new(1,0))};
 var two=three[..2];
 bool lost=!XaiverOffensiveAoePolicy.Allows(3621,Vector2.Zero,null,two);
 Check(XaiverOffensiveAoePolicy.Allows(3621,Vector2.Zero,null,three)&&lost,"actual three-to-two footprint change");
 Check(!Ready(3621,self),"no prior receipt or affirmative loss: never replace a legal group GCD");
 Check(Ready(3621,self,false,lost)&&Ready(16468,self,false,lost),"proven fresh group loss permits actual native Unmend");
 Check(!Ready(7391,self,false,lost)&&!Ready(36931,self,false,lost)&&!Ready(3621,self,true,lost),"no displacement of protected spender or free chain");
 Check(!Ready(3621,2,false,lost),"self-only area proof cannot authorize an unrelated prior action");
 Check(!XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,true,4,false,true),"ordinary group has priority when three still in range");
 receipt.Record(3621,0xE0000000,now);Check(Ready(3621,0xE0000000),"self area submission rejected, same existing hostile fallback");Check(!Ready(3624,2),"never repeat failed Unmend same frame");
 now+=500;Check(!Ready(3617,2),"expired receipt not permission");receipt.Record(3624,2,now);Check(!Ready(),"own fallback row rejection remains bounded");receipt.Reset();
 ActionManager.UnmendRange=566;Check(!Ready(),"native Unmend range must be accepted");ActionManager.UnmendRange=562;Check(!Ready(),"native Unmend LOS veto");ActionManager.UnmendRange=0;
 ActionManager.NativeStatus=1;Check(!Ready(),"exact native status nonready");ActionManager.NativeStatus=0;ActionManager.UnmendActive=true;Check(!Ready(),"Unmend cooldown");ActionManager.UnmendActive=false;
 ActionManager.GcdActive=true;Check(!Ready(),"GCD still active");ActionManager.GcdActive=false;manager.ActionQueued=true;Check(!Ready(),"pending queue");manager.ActionQueued=false;manager.AnimationLock=.1f;Check(!Ready(),"anim lock");manager.AnimationLock=0;Plugin.Confirming=true;Check(!Ready(),"pending acceptance");Plugin.Confirming=false;
 actor.IsCasting=true;Check(!Ready(),"casting");actor.IsCasting=false;actor.Level=14;Check(!Ready(),"sync level");actor.Level=15;Check(Ready(),"learned Lv15");actor.Level=70;
 Plugin.SkillAllowed=false;Check(!Ready(),"disabled skill/timeline switch");Plugin.SkillAllowed=true;ActionManager.Adjusted=123;Check(!Ready(),"unverified morph");ActionManager.Adjusted=3624;
 Plugin.DataManager.Row=valid with{ActionCategory=new(3)};Check(!Ready(),"wrong actual spell row");Plugin.DataManager.Row=valid with{CanTargetParty=true};Check(!Ready(),"friendly row");Plugin.DataManager.Row=valid;
 enemy.StatusFlags=StatusFlags.None;Check(!Ready(),"non-engaged target never pulls");
 // The existing explicit manual selector permits a still-live current hostile while the
 // NPC combat flag is transiently unavailable. A damaged selected enemy actually aiming
 // at the local player is positive engagement evidence, unlike a fresh untouched NPC.
 enemy.CurrentHp=1;enemy.TargetObjectId=actor.GameObjectId;
 Check(Ready()&&XaiverDrkUnmendFallback.SubmissionEngaged(2),"damaged, alive, manually selected NPC targeting the local player must not stall solely on a missing NPC combat flag");
 foreach(var distance in new[]{3.001f,4f,8f,20f})
 {
  enemy.Position=new(distance+1,0,0);
  Check(Ready()&&XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,true,distance,false,false),"same alternate evidence at every legal ranged boundary");
 }
 Check(!XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,false,8,false,false),"no GCD permission before native ready/valid early lane");
 Check(!XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,true,8,true,false)&&!XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,true,8,false,true),"never displace existing legal melee or area candidate");
 ActionManager.GcdActive=true;Check(!Ready(),"fallback never queues an active GCD");
 ActionManager.Cycle=2.5f;ActionManager.Elapsed=2.2f;Check(XaiverDrkUnmendFallback.MayPlan(actor,enemy,visible,true,8,false,false)&&XaiverDrkNativeGcdQueue.Ready(ptr,actor,3617,3624,2,now,.35f),"same ordinary plan and exact native early queue");
 manager.AnimationLock=.1f;Check(!Ready()&&!XaiverDrkNativeGcdQueue.Ready(ptr,actor,3617,3624,2,now,.35f),"lock preserved on both lanes");manager.AnimationLock=0;ActionManager.GcdActive=false;
 Plugin.TargetManager.Target=null;Check(!Ready()&&!XaiverDrkUnmendFallback.MayPlan(actor,enemy,0,true,8,false,false)&&!XaiverDrkUnmendFallback.SubmissionEngaged(2),"alternate evidence does not authorize soft target or changed selection");Plugin.TargetManager.Target=enemy;
 var attackAlly=new Player{GameObjectId=4};Plugin.PartyList=[new PartyMember{GameObject=attackAlly}];enemy.TargetObjectId=4;Check(Ready(),"damaged visible hostile attacks a living party member");
 attackAlly.CurrentHp=0;Check(!Ready(),"unavailable party member cannot prove alternate engagement");Plugin.PartyList=[];enemy.TargetObjectId=actor.GameObjectId;
 enemy.CurrentHp=0;Check(!Ready(),"dead target never receives action");enemy.CurrentHp=1;
 enemy.Damageable=false;Check(!Ready(),"immune or forbidden target never receives action");enemy.Damageable=true;
 enemy.Position=new(5,0,0);
 enemy.CurrentHp=100;Check(!Ready(),"untouched NPC must never be pulled by the alternate evidence");
 enemy.CurrentHp=1;enemy.TargetObjectId=999;Check(!Ready()&&!XaiverDrkUnmendFallback.SubmissionEngaged(2),"unrelated target must never acquire permission");
 enemy.CurrentHp=100;enemy.TargetObjectId=0;enemy.StatusFlags=StatusFlags.InCombat;enemy.Damageable=false;Check(!Ready(),"immune target");enemy.Damageable=true;Plugin.ObjectTable.Observed=null;Check(!Ready(),"disappeared target");Plugin.ObjectTable.Observed=enemy;
 Plugin.TargetManager.Target=null;Check(!Ready(),"manual selection changed between frame and fallback");visible=0;Check(Ready(),"same controller soft target with no visible target");Plugin.TargetManager.Target=enemy;visible=2;
 Plugin.Condition[ConditionFlag.InCombat]=false;Check(!Ready(),"no pull outside combat");Plugin.Condition[ConditionFlag.InCombat]=true;Plugin.Condition[ConditionFlag.Unconscious]=true;Check(!Ready(),"death");Plugin.Condition[ConditionFlag.Unconscious]=false;
 Plugin.IsTraining=true;Check(!Ready(),"training no secondary");Plugin.IsTraining=false;Plugin.IsTeachingProbe=true;Check(!Ready(),"preview no second submission");Plugin.IsTeachingProbe=false;Plugin.Transitioning=true;Check(!Ready(),"transition");Plugin.Transitioning=false;Plugin.ViewingCutscene=true;Check(!Ready(),"cutscene");Plugin.ViewingCutscene=false;Plugin.ClientState.IsPvP=true;Check(!Ready(),"PvP excluded");Plugin.ClientState.IsPvP=false;
 // Actual alternate starter selector: original selected-pull only tested the melee starter.
 Plugin.Condition[ConditionFlag.InCombat]=false; enemy.Position=new(12,0,0);
 enemy.CurrentHp=100;enemy.StatusFlags=StatusFlags.None;enemy.TargetObjectId=0;
 foreach(var (job,starter,row,key,category) in new (uint,uint,uint,string,uint)[]{
  (19,9,24,"Shield Lob",3),(21,31,46,"Tomahawk",3),(32,3617,3624,"Unmend",2),(37,16137,16143,"Lightning Shot",3)})
 {
  actor.ClassJob=new(job);actor.Level=70;
  Plugin.DataManager.Row=valid with{RowId=row,Name=key,ActionCategory=new(category)};
  ActionManager.RangeByRow[starter]=566;ActionManager.RangeByRow[row]=0;
  uint Pull(uint priorRange=566,uint? adjusted=null)=>XaiverSelectedPullRanged.Ready(ptr,actor,enemy,starter,adjusted??starter,priorRange,now);
  Check(Pull()==row,"verified alternate when ordinary starter actual native range rejected");
  Check(Pull(0)==0&&Pull(42)==0&&Pull(566,starter+1)==0,"never replace native-ready, unknown rejection or adjusted starter");
  foreach(var edge in new[]{1.7f,2.63f,3f})
  {
   enemy.Position=new(edge+enemy.HitboxRadius,0,0);
   Check(Pull(0)==0,"at apparent melee distance and native starter legal, preserve starter");
   Check(Pull()==row,"at apparent melee distance with explicit native starter veto, use only native-ready alternate");
  }
  enemy.Position=new(21,0,0);Check(Pull()==row,"20y boundary");
  enemy.Position=new(21.1f,0,0);Check(Pull()==0,"beyond native row range");enemy.Position=new(12,0,0);
  Plugin.Condition[ConditionFlag.InCombat]=true;Check(Pull()==0,"alternate is for explicit pull path only, never ordinary combat");Plugin.Condition[ConditionFlag.InCombat]=false;
  Plugin.SkillAllowed=false;Check(Pull()==0,"disabled ranged skill");Plugin.SkillAllowed=true;
  actor.Level=14;Check(Pull()==0,"unlearned ranged skill");actor.Level=70;
  Plugin.TargetManager.Target=null;Check(Pull()==0,"selection changed");Plugin.TargetManager.Target=enemy;
  enemy.Damageable=false;Check(Pull()==0,"confirmed invulnerability");enemy.Damageable=true;
  ActionManager.RangeByRow[row]=562;Check(Pull()==0,"alternate native range veto");ActionManager.RangeByRow[row]=0;
  ActionManager.NativeStatus=7;Check(Pull()==0,"alternate native status veto");ActionManager.NativeStatus=0;
  Plugin.IsTraining=true;Check(Pull()==0,"teaching cannot grant pull");Plugin.IsTraining=false;
  manager.ActionQueued=true;Check(Pull()==0,"busy queue");manager.ActionQueued=false;
  Plugin.Confirming=true;Check(Pull()==0,"pending confirmation");Plugin.Confirming=false;
  ActionManager.RangeByRow.Clear();
 }
 actor.ClassJob=new(32);actor.Level=70;Plugin.DataManager.Row=valid;
 enemy.StatusFlags=StatusFlags.InCombat;Plugin.Condition[ConditionFlag.InCombat]=true;enemy.Position=new(5,0,0);
 Console.WriteLine("PASS: source-linked selected tank pull range alternatives, four rows; sole existing sender and independent native legality.");
 Console.WriteLine("PASS: DRK multi-target three-to-two fresh footprint fallback and protected sequence rejection.");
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
 // Native public Action sheet: VPR hotbar roots are job41/player actions;
 // exactly these ordinary continuation/finisher rows are job0/non-hotbar actions.
 actor.ClassJob=new(41);actor.Level=100;ActionManager.Primary=57;ActionManager.Additional=-1;
 ActionManager.Cycle=2.12f;ActionManager.Elapsed=1.82f;ActionManager.GcdActive=true;
 foreach(var (root,level) in new (uint,uint)[]{(34606,1),(34607,10),(34614,25),(34615,35)})
  Plugin.DataManager.ExtraRows[root]=valid with {RowId=root,Name=XaiverPveActionIdentity.Key(root)!,ClassJob=new(41),ClassJobCategory=new(196),ActionCategory=new(3),ClassJobLevel=level,Range=root>=34614?0:-1,CanTargetSelf=root>=34614,CanTargetHostile=root<34614};
 var viperFailures=new List<string>();int viperCases=0;
 void ViperCheck(bool expected,bool actual,string message){viperCases++;if(expected!=actual)viperFailures.Add(message);}
 foreach(var (row,root,level) in new (uint,uint,uint)[]{(34608,34606,5),(34609,34607,20),(34610,34606,30),(34611,34607,30),(34612,34606,30),(34613,34607,30),(34616,34614,40),(34617,34615,45),(34618,34614,50),(34619,34615,50)})
 {
  bool area=row>=34616;ulong on=area?self:2;
  var data=valid with {RowId=row,Name=XaiverPveActionIdentity.Key(row)!,ClassJob=new(0),ClassJobCategory=new(196),ActionCategory=new(3),ClassJobLevel=level,Range=area?0:-1,IsPlayerAction=false,CanTargetSelf=area,CanTargetHostile=!area};
  Plugin.DataManager.ExtraRows[row]=data; ActionManager.AdjustedRows[root]=row;allReceipt.Reset();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
  {
   ViperCheck(true,XaiverOrdinaryGcdQueue.TryOpen(ptr,root),$"{row}: actual hasted GCD window");
   ViperCheck(true,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: exact native parent ordinary GCD");
   ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,area?2:self),$"{row}: target family");
   ActionManager.AdjustedRows.Remove(root);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: no native transform");ActionManager.AdjustedRows[root]=row;
   ActionManager.AdjustedRows[row]=34620;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: stale morph");ActionManager.AdjustedRows.Remove(row);
   Plugin.DisabledRows.Add(root);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: root disabled");Plugin.DisabledRows.Clear();
   Plugin.DisabledRows.Add(row);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: row disabled");Plugin.DisabledRows.Clear();
   actor.Level=(byte)(level-1);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: sync lower level");actor.Level=100;
   var parent=Plugin.DataManager.ExtraRows[root];Plugin.DataManager.ExtraRows[root]=parent with{ClassJob=new(32)};ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: wrong native parent job");Plugin.DataManager.ExtraRows[root]=parent;
   Plugin.DataManager.ExtraRows[row]=data with{ClassJobCategory=new(0)};ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: wrong morph category");Plugin.DataManager.ExtraRows[row]=data;
   Plugin.DataManager.ExtraRows.Remove(root);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: missing parent");Plugin.DataManager.ExtraRows[root]=parent;
   Plugin.DataManager.ExtraRows[root]=parent with{ClassJobLevel=101};ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: unlearned parent");Plugin.DataManager.ExtraRows[root]=parent;
   Plugin.DataManager.ExtraRows[root]=parent with{IsPlayerAction=false};ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: non-hotbar parent");Plugin.DataManager.ExtraRows[root]=parent;
   ActionManager.GroupsByRow[row]=61;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: wrong shared recast");ActionManager.GroupsByRow.Remove(row);
   ActionManager.AdjustedRows.Remove(root);var wrongRoot=area?34606u:34614u;ActionManager.AdjustedRows[wrongRoot]=row;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: wrong target family transform");ActionManager.AdjustedRows.Remove(wrongRoot);ActionManager.AdjustedRows[root]=row;
   actor.ClassJob=new(32);ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: wrong job");actor.ClassJob=new(41);
   ActionManager.Elapsed=1.5f;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: outside configured queue window");ActionManager.Elapsed=1.82f;
   Plugin.DataManager.ExtraRows[row]=data with{AffectsPosition=true};ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: movement");Plugin.DataManager.ExtraRows[row]=data;
   ActionManager.NativeStatus=42;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: exact native status");ActionManager.NativeStatus=0;
   Plugin.TargetManager.Target=null;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: target lost");Plugin.TargetManager.Target=enemy;
   manager.ActionQueued=true;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: native queue occupied");manager.ActionQueued=false;
   manager.AnimationLock=.1f;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: animation lock");manager.AnimationLock=0;
   if(!area){ActionManager.RangeByRow[row]=565;ViperCheck(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,on),$"{row}: native range veto");ActionManager.RangeByRow.Remove(row);}
   ViperCheck(true,XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,on),$"{row}: first actual receipt");
   ViperCheck(false,XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,on),$"{row}: duplicate receipt");
  }
  ActionManager.AdjustedRows.Remove(root);Plugin.DataManager.ExtraRows.Remove(row);
 }
 // Unknown and sequence-specific jobless rows stay on their native-ready lane.
 foreach(var row in new uint[]{34627,34628,34629,34630,34631,34634,34635,34636,34637,34640})
 {
  Plugin.DataManager.ExtraRows[row]=valid with{RowId=row,Name=XaiverPveActionIdentity.Key(row)!,ClassJob=new(0),ClassJobCategory=new(196),ActionCategory=new(3),ClassJobLevel=50,Range=-1,IsPlayerAction=false};
  ActionManager.AdjustedRows[34606]=row;allReceipt.Reset();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
    ViperCheck(false,XaiverOrdinaryGcdQueue.TryOpen(ptr,34606)&&XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: special row never ordinary queue");
  ActionManager.AdjustedRows.Remove(34606);Plugin.DataManager.ExtraRows.Remove(row);
 }
 foreach(var root in new uint[]{34606,34607,34614,34615}) Plugin.DataManager.ExtraRows.Remove(root);
 Console.WriteLine($"VPR ordinary native morph regression: {viperCases-viperFailures.Count}/{viperCases}");
 if(viperFailures.Count>0)throw new Exception(string.Join("\n",viperFailures));
 ActionManager.Cycle=2.5f;ActionManager.Elapsed=2.20f;
 // Actual shared native queue, not just the charge helper: accepting a
 // single valid charge while its specific cooldown is active must prevent
 // a filler from claiming the only queue receipt. Zero is denied whether
 // the recast appears active or inactive.
 actor.ClassJob=new(31);actor.Level=70;ActionManager.Primary=61;ActionManager.Additional=57;
 Plugin.DataManager.Row=valid with {RowId=16498,Name="Drill",ClassJob=new(31),ClassJobCategory=new(96),ActionCategory=new(3),ClassJobLevel=58,Range=25};
 ActionManager.ToolMaximum=1;ActionManager.ToolCurrent=1;manager.Detail.IsActive=true;allReceipt.Reset();
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
 {
   Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,2866),"Machinist shared GCD can prequeue");
   Check(XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"single Drill charge is legal while its own recast is active");
   ActionManager.ToolCurrent=0;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"no charge active specific");
   manager.Detail.IsActive=false;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"no charge even contradictory inactive specific");
   manager.Detail.IsActive=true;ActionManager.ToolCurrent=1;ActionManager.NativeStatus=1;
   Check(!XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"positive charge does not bypass native status");ActionManager.NativeStatus=0;
   ActionManager.ToolMaximum=2;Check(!XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"inconsistent synced max rejected");ActionManager.ToolMaximum=1;
   Check(XaiverOrdinaryGcdQueue.TrySubmit(ptr,16498,2)&&!XaiverOrdinaryGcdQueue.TrySubmit(ptr,16498,2),"actual charge claims only one queue receipt");
 }
 actor.Level=94;ActionManager.ToolMaximum=2;ActionManager.ToolCurrent=1;allReceipt.Reset();
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
 {
   Check(XaiverOrdinaryGcdQueue.TryOpen(ptr,2866)&&XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"synced double tier one charge");
   ActionManager.ToolCurrent=2;Check(XaiverOrdinaryGcdQueue.Ready(ptr,16498,2),"double tier full charge");
 }
 // Exact SGE Phlegma ranks: common active GCD and independent charge
 // recast coexist. A legal remaining charge must win the single receipt.
 var sageFailures=new List<string>();int sageChecks=0;
 void Sage(bool expected,bool actual,string label){sageChecks++;if(expected!=actual)sageFailures.Add(label);}
 actor.ClassJob=new(40);
 ActionManager.GroupsByRow[24283]=57;ActionManager.Additional=57;
 foreach(var (row,level,name) in new (uint,byte,string)[]{(24289,26,"Phlegma"),(24307,72,"Phlegma II"),(24313,82,"Phlegma III")})
 {
   actor.Level=level;
   var parent=valid with{RowId=24289,Name="Phlegma",ClassJob=new(40),ClassJobCategory=new(181),ActionCategory=new(2),ClassJobLevel=26,Range=6,EffectRange=5,CastType=2};
   var spell=parent with{RowId=row,Name=name,ClassJobLevel=level};
   Plugin.DataManager.ExtraRows[24289]=parent;Plugin.DataManager.ExtraRows[row]=spell;
   ActionManager.GroupsByRow[row]=13;ActionManager.GroupsByRow[24289]=13;ActionManager.AdjustedRows[24289]=row;
   ActionManager.ToolMaximum=2;ActionManager.ToolCurrent=1;manager.Detail.IsActive=true;allReceipt.Reset();
   using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
   {
      Sage(true,XaiverOrdinaryGcdQueue.TryOpen(ptr,24283),$"{row}: open");
      Sage(true,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: legal one charge while charging");
      ActionManager.ToolCurrent=2;Sage(true,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: legal two charges");
      ActionManager.ToolCurrent=0;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: zero charge");
      manager.Detail.IsActive=false;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: zero despite inactive timer");
      ActionManager.ToolCurrent=1;ActionManager.ToolMaximum=0;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: unknown synced maximum");
      ActionManager.ToolMaximum=1;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: contradictory synced maximum");
      ActionManager.ToolMaximum=2;ActionManager.ToolCurrent=3;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: invalid current");
      ActionManager.ToolCurrent=1;ActionManager.NativeStatus=42;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: native veto");ActionManager.NativeStatus=0;
      Plugin.DisabledRows.Add(24289);Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: root disabled");Plugin.DisabledRows.Clear();
      ActionManager.AdjustedRows[24289]=999;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: wrong adjustment");ActionManager.AdjustedRows[24289]=row;
      ActionManager.RangeByRow[row]=565;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: range veto");ActionManager.RangeByRow.Remove(row);
      Plugin.TargetManager.Target=null;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: target loss");Plugin.TargetManager.Target=enemy;
      actor.Level=(byte)(level-1);Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: level changed");actor.Level=level;
      ActionManager.GroupsByRow[row]=57;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: no separate cooldown");ActionManager.GroupsByRow[row]=13;
      ActionManager.GroupsByRow[row]=12;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: wrong action recast");ActionManager.GroupsByRow[row]=13;
      ActionManager.MissingSpecific=true;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: missing recast detail");ActionManager.MissingSpecific=false;
      manager.Detail.IsActive=true;manager.ActionQueued=true;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: native queue occupied");manager.ActionQueued=false;
      manager.AnimationLock=.1f;Sage(false,XaiverOrdinaryGcdQueue.Ready(ptr,row,2),$"{row}: animation lock");manager.AnimationLock=0;
      ActionManager.ToolCurrent=0;Sage(false,XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,2),$"{row}: exhausted between selection/send");
      ActionManager.ToolCurrent=1;Sage(true,XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,2),$"{row}: exact native receipt");
      Sage(false,XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,2),$"{row}: no duplicate");
   }
   Plugin.DataManager.ExtraRows.Remove(row);Plugin.DataManager.ExtraRows.Remove(24289);
   ActionManager.GroupsByRow.Remove(row);ActionManager.GroupsByRow.Remove(24289);ActionManager.AdjustedRows.Remove(24289);
 }
 ActionManager.GroupsByRow.Remove(24283);
 Console.WriteLine($"SGE exact charged GCD native queue: {sageChecks-sageFailures.Count}/{sageChecks}");
 if(sageFailures.Count>0)throw new Exception(string.Join("\n",sageFailures));
 ActionManager.Primary=57;ActionManager.Additional=-1;manager.Detail.IsActive=false;ActionManager.ToolCurrent=0;ActionManager.ToolMaximum=1;allReceipt.Reset();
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
 // Source-linked actual high-level DRK ordinary lane: transformed actions
 // have ClassJob 0 while normal combo rows are ClassJob 32.
 actor.ClassJob=new(32);actor.Level=96;Plugin.TargetManager.Target=enemy;Plugin.ObjectTable.Observed=enemy;
 Plugin.DataManager.Row=valid with{RowId=3617,Name="Hard Slash",ClassJob=new(32),ActionCategory=new(3),ClassJobLevel=1,Range=3};
 Plugin.DataManager.ExtraRows[36928]=valid with{RowId=36928,Name="Scarlet Delirium",ClassJob=new(0),ActionCategory=new(3),ClassJobLevel=96,Range=-1,IsPlayerAction=false};
 ActionManager.GcdActive=true;ActionManager.Cycle=2.5f;ActionManager.Elapsed=2.20f;ActionManager.NativeStatus=0;
 ActionManager.AdjustedRows[7392]=36928;allReceipt.Reset();
 var known=new Dictionary<string,uint>{{"Bloodspiller",7392},{"Quietus",7391},{"Scarlet Delirium",36928},{"Comeuppance",36929},{"Torcleaver",36930},{"Impalement",36931}};
 bool Wait(bool area=false,bool near=true)=>XaiverDrkDeliriumQueuePriority.ShouldWait(ptr,actor,enemy,near,area,3617,key=>known.GetValueOrDefault(key));
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
 {
  bool opened=XaiverOrdinaryGcdQueue.TryOpen(ptr,3617);
  Check(opened&&XaiverOrdinaryGcdQueue.Ready(ptr,3617,2)&&!XaiverOrdinaryGcdQueue.Ready(ptr,36928,2),"original queue remains conservative: basic accepted, special morph not");
 }
 foreach(var row in new uint[]{36928,36929,36930})
 {
  var key=XaiverDarkKnightPolicy.EnhancedFreeSpenderName(7392,row)!;
  Plugin.DataManager.ExtraRows[row]=valid with{RowId=row,Name=key,ClassJob=new(0),ActionCategory=new(3),ClassJobLevel=96,Range=-1,IsPlayerAction=false};
  ActionManager.AdjustedRows[7392]=row;
  Check(Wait()&&!ActionManager.LastCheckRecast,"each of three current exact free morphs reserves native-ready GCD without ignoring actual recast at submission");
  allReceipt.Reset();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt))
   Check(!(!Wait()&&XaiverOrdinaryGcdQueue.TryOpen(ptr,3617))&&!XaiverOrdinaryGcdQueue.Active,"actual tank gate leaves ordinary queue unopened");
  ActionManager.GcdActive=false;Check(!Wait(),"native-ready clock belongs to original planner");ActionManager.GcdActive=true;
 }
 ActionManager.AdjustedRows[7392]=7392;
 Check(!Wait(),"no exact morph means ordinary route still available");
 Plugin.DataManager.ExtraRows[36931]=valid with{RowId=36931,Name="Impalement",ClassJob=new(0),ActionCategory=new(3),ClassJobLevel=96,Range=0,EffectRange=5,CastType=2,IsPlayerAction=false,CanTargetSelf=true,CanTargetHostile=false};
 ActionManager.AdjustedRows[7391]=36931;
 Check(!Wait()&&Wait(area:true),"only permitted AoE mode may protect Impalement");
 Plugin.DisabledRows.Add(36931);Check(!Wait(area:true),"disabled child must not suppress ordinary attacks");Plugin.DisabledRows.Clear();
 Plugin.DisabledRows.Add(7391);Check(!Wait(area:true),"disabled parent must not suppress ordinary attacks");Plugin.DisabledRows.Clear();
 ActionManager.NativeStatus=7;Check(!Wait(area:true),"native non-recast rejection is authoritative");ActionManager.NativeStatus=0;
 ActionManager.Primary=23;Check(!Wait(area:true),"unknown shared group cannot protect a morph");ActionManager.Additional=57;manager.Detail.IsActive=true;Check(!Wait(area:true),"independent cooldown denies protect");manager.Detail.IsActive=false;Check(Wait(area:true),"independent ready exact group");ActionManager.Primary=57;ActionManager.Additional=-1;
 ActionManager.AdjustedRows[7391]=7391;ActionManager.AdjustedRows[7392]=36928;
 ActionManager.PreviousRange=566;Check(!Wait(),"hostile native range denied");ActionManager.PreviousRange=0;
 enemy.CurrentHp=0;Check(!Wait(),"enemy already dead");enemy.CurrentHp=100;
 actor.Level=95;Check(!Wait(),"68–95 uses original free ordinary spender, not enhanced hold");actor.Level=96;
 Check(!Wait(near:false),"original tank distance gate retained");
 manager.AnimationLock=.1f;Check(!Wait(),"native animation lock");manager.AnimationLock=0;
 manager.ActionQueued=true;Check(!Wait(),"never overwrite queue");manager.ActionQueued=false;
 ActionManager.Elapsed=2.05f;Check(!Wait(),"no defer outside configured early window");ActionManager.Elapsed=2.20f;
 Plugin.GcdQueueAheadSeconds=0;Check(!Wait(),"0 disables early guard as well");Plugin.GcdQueueAheadSeconds=.35f;
 Plugin.TimelinePlayback.IsArmed=true;Check(!Wait(),"timeline exclusion retained");Plugin.TimelinePlayback.IsArmed=false;
 Plugin.DataManager.ExtraRows[36928]=Plugin.DataManager.ExtraRows[36928] with{ClassJobCategory=new(0)};
 Check(!Wait(),"unverified morph metadata cannot hold GCD");
 ActionManager.AdjustedRows.Clear();Plugin.DataManager.ExtraRows.Clear();
 // Actual newly linked proof, all ranged rows and current native identities.
 actor.StatusFlags=StatusFlags.InCombat; actor.IsCasting=false; actor.Level=100;
 enemy.StatusFlags=StatusFlags.None;enemy.CurrentHp=50;enemy.MaxHp=100;enemy.Position=new(13,0,0);enemy.TargetObjectId=actor.GameObjectId;
 Plugin.ObjectTable.LocalPlayer=actor;Plugin.ObjectTable.Observed=enemy;Plugin.TargetManager.Target=enemy;
 manager.ActionQueued=false;manager.AnimationLock=0;Plugin.Confirming=false;Plugin.SkillAllowed=true;ActionManager.NativeStatus=0;
 ActionManager.UnmendRange=0;ActionManager.PreviousRange=0;ActionManager.Adjusted=3624;
 (uint job,uint row,int category,byte level)[] visibleRows=[(19,24,3,15),(19,7384,2,64),(21,46,3,15),(32,3624,2,15),
   (37,16143,3,15),(22,90,3,15),(30,2247,3,15),(34,7486,3,15),(39,24386,2,15),(39,24388,2,82),
   (41,34632,3,15),(41,34633,3,82),(20,25763,4,40),(20,16474,4,74)];
 foreach(var (job,row,category,level) in visibleRows)
 {
  actor.ClassJob=new(job);actor.Level=level;enemy.Position=new(job==20?9:13,0,0);
  Plugin.DataManager.Row=valid with{RowId=row,ClassJob=new(job),ClassJobLevel=level,ActionCategory=new((uint)category)};
  Check(XaiverVisibleRangedEngagement.CanKeep(actor,enemy),"exact current damaged NPC can stay in ranged lane");
  using(var scope=XaiverVisibleRangedEngagement.Begin(actor,enemy,true))
  {
   Check(XaiverVisibleRangedEngagement.RangedEngaged(actor,enemy)&&XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),$"exact native candidate {job}/{row}");
   Check(XaiverVisibleRangedEngagement.TargetlessDefense,"fresh scoped selection retains independent targetless defense");
   Check(XaiverTankDefensePolicy.DefenseWindow(false,true,true,false,false),"existing targetless idle GCD defense window");
   bool Defense(uint move,ulong aim,string name,bool hasEvent)=>XaiverVisibleRangedEngagement.IndependentDefenseMatches(move,aim,name,7531,0xE0000000,"Rampart",hasEvent);
   Check(Defense(7531,0xE0000000,"Rampart",true),"exact independent verified mitigation event may use existing sender");
   Check(!Defense(row,2,"attack",true)&&!Defense(7531,2,"Rampart",true)&&!Defense(7531,0xE0000000,"other",true)&&!Defense(7531,0xE0000000,"Rampart",false),"no attack, wrong aim, wrong row, or unverified targetless mitigation");
   using(var existing=XaiverVisibleRangedEngagement.Begin(actor,enemy,true,targetlessDefense:false))
    Check(XaiverVisibleRangedEngagement.Active&&!XaiverVisibleRangedEngagement.TargetlessDefense,"already ordinary-visible selection keeps original defense classification");
   Check(XaiverVisibleRangedEngagement.TargetlessDefense,"original defense classification restored after nested candidate");
   Check(ActionManager.LastRangeActor==actor.Address&&ActionManager.LastRangeTarget==enemy.Address&&ActionManager.LastTarget==2,"same live native object");
   Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,123456,2),"no unrelated/area/utility row");
   Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,9),"no retarget");
   actor.Level=(byte)(level-1);Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"unlearned level");actor.Level=level;
   Plugin.SkillAllowed=false;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"disabled");Plugin.SkillAllowed=true;
   enemy.CurrentHp=100;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"fresh NPC");enemy.CurrentHp=50;
   enemy.CurrentHp=0;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"dead NPC");enemy.CurrentHp=50;
   enemy.Damageable=false;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"untargetable/immune");enemy.Damageable=true;
   enemy.TargetObjectId=999;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"unknown victim");enemy.TargetObjectId=actor.GameObjectId;
   Plugin.TargetManager.Target=null;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"changed visible target");Plugin.TargetManager.Target=enemy;
   Plugin.ObjectTable.Observed=new Enemy{GameObjectId=2,Address=999,CurrentHp=50,TargetObjectId=1};Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"same ID replaced native instance");Plugin.ObjectTable.Observed=enemy;
   var rangedAlly=new Player{GameObjectId=4,Address=400};Plugin.PartyList=[new PartyMember{GameObject=rangedAlly}];enemy.TargetObjectId=4;
   Check(XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"living party victim");
   rangedAlly.CurrentHp=0;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"dead party member doesn't grant proof");Plugin.PartyList=[];enemy.TargetObjectId=actor.GameObjectId;
   var beforeQuest=Plugin.DataManager.Row;Plugin.DataManager.Row=beforeQuest with{UnlockLink=new(1234)};
   global::FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.Locked=true;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"native quest locked");
   global::FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.Locked=false;global::FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.Missing=true;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"unknown quest");
   global::FFXIVClientStructs.FFXIV.Client.Game.UI.UIState.Missing=false;Plugin.DataManager.Row=beforeQuest;
   enemy.Position=new(3,0,0);Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"not a near filler");enemy.Position=new(job==20?9:13,0,0);
   var previousPosition=enemy.Position;enemy.Position=new(27,0,0);Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"out of range");enemy.Position=previousPosition;
   ActionManager.UnmendRange=ActionManager.PreviousRange=562;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"native LOS denied");ActionManager.UnmendRange=ActionManager.PreviousRange=0;
   ActionManager.NativeStatus=7;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"native readiness authoritative");ActionManager.NativeStatus=0;
   manager.ActionQueued=true;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"queue");manager.ActionQueued=false;
   manager.AnimationLock=.1f;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"animation lock");manager.AnimationLock=0;
   actor.IsCasting=true;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"cast");actor.IsCasting=false;
   Plugin.Confirming=true;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"pending confirmation");Plugin.Confirming=false;
   Plugin.Condition[ConditionFlag.InCombat]=false;Check(!XaiverVisibleRangedEngagement.SubmissionAllowed(ptr,row,2),"cannot initiate pull");Plugin.Condition[ConditionFlag.InCombat]=true;
  }
  Check(!XaiverVisibleRangedEngagement.Active,"scope closes without affecting existing lanes");
 }
 // AE #485 narrow reproduction against the exact native queue entry points. The old
 // baseline ran the same readiness fixture without an approach observation argument.
 var approachFailures=new List<string>();int approachCases=0;
 void ExpectApproach(bool expected,bool actual,string label)
 {approachCases++;if(expected!=actual)approachFailures.Add(label+$": expected {expected}, got {actual}");}
 Plugin.ObjectTable.LocalPlayer=actor;Plugin.ObjectTable.Observed=enemy;Plugin.TargetManager.Target=enemy;
 enemy.CurrentHp=50;enemy.StatusFlags=StatusFlags.InCombat;enemy.TargetObjectId=1;enemy.Damageable=true;
 enemy.Address=200;enemy.HitboxRadius=1;actor.Address=100;actor.CurrentHp=100;
 ActionManager.Primary=57;ActionManager.Additional=-1;ActionManager.Shared=57;
 ActionManager.NativeStatus=0;ActionManager.PreviousRange=ActionManager.UnmendRange=0;
 ActionManager.AdjustedRows.Clear();ActionManager.Adjusted=3624;
 ActionManager.UnmendActive=false;ActionManager.GcdActive=true;
 manager.Combo.Timer=0;manager.AnimationLock=0;manager.ActionQueued=false;
 var queueCases=new (string name,float ahead,float elapsed,Vector3 from,Vector3 to,Vector3 enemyFrom,Vector3 enemyTo,int sampleMs,bool expected)[]
 {
  ("approaching early",.35f,2.20f,new(0,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,false),
  ("approaching late",.35f,2.36f,new(0,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,true),
  ("150 setting",.15f,2.36f,new(0,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,true),
  ("0 setting",0,2.36f,new(0,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,false),
  ("stationary",.35f,2.20f,new(.4f,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,true),
  ("retreating",.35f,2.20f,new(.8f,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),100,true),
  ("outside cannot reach in GCD",.35f,2.20f,new(0,0,0),new(.4f,0,0),new(20,0,0),new(20,0,0),100,true),
  ("stale sample",.35f,2.20f,new(0,0,0),new(.4f,0,0),new(4.8f,0,0),new(4.8f,0,0),300,true),
  ("moving enemy not stable",.35f,2.20f,new(0,0,0),new(.4f,0,0),new(5.4f,0,0),new(4.8f,0,0),100,true),
  ("moving on different floor",.35f,2.20f,new(0,4,0),new(.4f,4,0),new(4.8f,0,0),new(4.8f,0,0),100,true),
  ("already within nominal range",.35f,2.20f,new(0,0,0),new(.4f,0,0),new(4,0,0),new(4,0,0),100,true),
 };
 foreach(var (job,row,category,level) in visibleRows.Take(5).Where(x=>x.row!=7384))
 foreach(var c in queueCases)
 {
  actor.ClassJob=new(job);actor.Level=90;
  var rule=XaiverRotationEngine.FindPve(job)!;
  var reference=XaiverPveActionIdentity.RowIds.First(x=>XaiverPveActionIdentity.Key(x)==rule.StarterAction);
  Plugin.DataManager.Row=valid with{RowId=row,Name=XaiverPveActionIdentity.Key(row)!,ClassJob=new(job),ClassJobLevel=15,
      ActionCategory=new((uint)category),ClassJobCategory=new(job==32?98u:1u),Range=20};
  Plugin.GcdQueueAheadSeconds=c.ahead;ActionManager.Cycle=2.5f;ActionManager.Elapsed=c.elapsed;
  actor.Position=c.from;enemy.Position=c.enemyFrom;
  var tracker=new XaiverRangedApproachObservation();
  var at=Environment.TickCount64;
  var key=new XaiverRangedApproachKey(job,actor.Level,actor.GameObjectId,actor.Address,enemy.GameObjectId,enemy.Address,1);
  tracker.Observe(key,c.from,c.enemyFrom,enemy.HitboxRadius,at-c.sampleMs);
  var proof=tracker.Observe(key,c.to,c.enemyTo,enemy.HitboxRadius,at);
  actor.Position=c.to;enemy.Position=c.enemyTo;allReceipt.Reset();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,proof))
  {
   bool open=XaiverOrdinaryGcdQueue.TryOpen(ptr,reference);
   bool wanted=open&&XaiverOrdinaryGcdQueue.Ready(ptr,row,2);
   ExpectApproach(c.expected,wanted,$"{job}/{row} shared {c.name}");
   ExpectApproach(c.expected,open&&XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,2),$"{job}/{row} actual submit admission {c.name}");
  }
  if(job==32)
  {
   actor.Level=70;
   tracker.Reset();key=key with{Level=70};tracker.Observe(key,c.from,c.enemyFrom,enemy.HitboxRadius,at-c.sampleMs);
   proof=tracker.Observe(key,c.to,c.enemyTo,enemy.HitboxRadius,at);
   using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,proof))
    ExpectApproach(c.expected,XaiverDrkNativeGcdQueue.Ready(ptr,actor,3617,row,2,Environment.TickCount64,c.ahead),$"DRK Lv70 special {c.name}");
  }
 }
 // Exercise every existing job starter with the same movement sample. The new gate
 // must not change ordinary in-range/other GCD selection or committed ranged rows.
 foreach(var job in normalJobs)
 {
  actor.ClassJob=new(job);actor.Level=90;actor.Position=new(.4f,0,0);enemy.Position=new(4.8f,0,0);
  var rule=XaiverRotationEngine.FindPve(job)!;
  var row=XaiverPveActionIdentity.RowIds.First(x=>XaiverPveActionIdentity.Key(x)==rule.StarterAction);
  Plugin.DataManager.Row=valid with{RowId=row,Name=rule.StarterAction,ClassJob=new(rule.BaseJobRow),ClassJobLevel=1,
    ActionCategory=new(rule.Adapter is XaiverPveAdapterKind.Caster or XaiverPveAdapterKind.Healer?2u:3u),Range=25};
  var key=new XaiverRangedApproachKey(job,actor.Level,1,100,2,200,1);
  var tracker=new XaiverRangedApproachObservation();var at=Environment.TickCount64;
  tracker.Observe(key,Vector3.Zero,enemy.Position,1,at-100);
  var proof=tracker.Observe(key,actor.Position,enemy.Position,1,at);
  Plugin.GcdQueueAheadSeconds=.35f;ActionManager.GcdActive=true;ActionManager.Elapsed=2.20f;allReceipt.Reset();
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,proof))
   ExpectApproach(true,XaiverOrdinaryGcdQueue.TryOpen(ptr,row)&&XaiverOrdinaryGcdQueue.Ready(ptr,row,2)&&XaiverOrdinaryGcdQueue.TrySubmit(ptr,row,2),$"{rule.Code} unchanged ordinary starter");
 }
 foreach(var (job,row,category,level) in visibleRows.Where(x=>!XaiverRangedApproachProof.IsLowPotencyTankFiller(x.job,x.row)))
 {
  actor.ClassJob=new(job);actor.Level=90;
  var key=new XaiverRangedApproachKey(job,actor.Level,1,100,2,200,1);
  // Even synthetic positive closing proof cannot delay a committed/non-targeted row.
  var proof=new XaiverRangedApproachProof(key,.4f,4,Environment.TickCount64);
  using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,proof))
   ExpectApproach(true,XaiverOrdinaryGcdQueue.AllowsRangedPrequeue(row,2,.30f,Environment.TickCount64),$"{job}/{row} unchanged non-tank or committed ranged row");
 }
 actor.ClassJob=new(32);actor.Level=70;actor.Position=new(.4f,0,0);enemy.Position=new(4.8f,0,0);
 var currentKey=new XaiverRangedApproachKey(32,70,1,100,2,200,1);
 var currentProof=new XaiverRangedApproachProof(currentKey,.4f,4,Environment.TickCount64);
 Plugin.DataManager.Row=valid;allReceipt.Reset();ActionManager.GcdActive=true;ActionManager.Elapsed=2.20f;
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,currentProof))
 {
  ExpectApproach(false,XaiverOrdinaryGcdQueue.AllowsRangedPrequeue(3624,2,.30f,Environment.TickCount64),"positive exact approach proof blocks speculative DRK");
  ExpectApproach(true,XaiverOrdinaryGcdQueue.AllowsRangedPrequeue(3624,2,.30f,currentProof.SampledAt+101),"proof expires");
  enemy.Address=201;
  ExpectApproach(true,XaiverOrdinaryGcdQueue.AllowsRangedPrequeue(3624,2,.30f,Environment.TickCount64),"same ID different native address does not inherit movement");
  enemy.Address=200;
  ActionManager.Elapsed=2.36f;Plugin.DisabledRows.Add(3624);
  ExpectApproach(true,XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"late speculative window can open");
  ExpectApproach(false,XaiverOrdinaryGcdQueue.Ready(ptr,3624,2),"manual ranged switch still blocks in late window");
  ExpectApproach(false,XaiverOrdinaryGcdQueue.TrySubmit(ptr,3624,2),"manual switch rechecked before actual send");
  Plugin.DisabledRows.Clear();
 }
 using(XaiverOrdinaryGcdQueue.Begin(actor,enemy,allReceipt,currentProof))
 {
  ActionManager.GcdActive=false;
  ExpectApproach(false,XaiverOrdinaryGcdQueue.TryOpen(ptr,3617),"truly ready clock never enters speculative scope");
  ExpectApproach(true,XaiverOrdinaryGcdQueue.TrySubmit(ptr,3624,2),"actual-ready ordinary lane not delayed");
  ExpectApproach(true,XaiverDrkUnmendFallback.Ready(ptr,actor,enemy,2,3617,0,0,false,receipt,Environment.TickCount64),"actual-ready ranged fallback unchanged during approach");
 }
 var observer=new XaiverRangedApproachObservation();
 var sampleAt=Environment.TickCount64;
 observer.Observe(currentKey,Vector3.Zero,enemy.Position,1,sampleAt-100);
 ExpectApproach(false,observer.Observe(currentKey with{Territory=2},actor.Position,enemy.Position,1,sampleAt).Blocks(3624,.30f,sampleAt),"territory change invalidates movement");
 observer.Reset();observer.Observe(currentKey,Vector3.Zero,enemy.Position,1,sampleAt-100);
 ExpectApproach(false,observer.Observe(currentKey with{TargetAddress=201},actor.Position,enemy.Position,1,sampleAt).Blocks(3624,.30f,sampleAt),"new native target address invalidates movement");
 observer.Reset();observer.Observe(currentKey,Vector3.Zero,enemy.Position,1,sampleAt-100);
 ExpectApproach(false,observer.Observe(currentKey,actor.Position,enemy.Position,float.NaN,sampleAt).Blocks(3624,.30f,sampleAt),"invalid hitbox resets observation");
 observer.Reset();observer.Observe(currentKey,Vector3.Zero,enemy.Position,1,sampleAt-100);
 ExpectApproach(false,observer.Observe(currentKey,actor.Position,enemy.Position,2,sampleAt).Blocks(3624,.30f,sampleAt),"changing hitbox size not motion");
 if(approachFailures.Count!=0)throw new Exception($"AE #485 regression: {approachFailures.Count}/{approachCases} failed:\n"+string.Join("\n",approachFailures));
 Console.WriteLine($"PASS AE #485 source-linked native queue: {approachCases}/{approachCases}, four tanks + Lv70 DRK exact queue, actual projected closing vs stationary, 350/150/0.");
 Console.WriteLine("PASS source-linked selected injured visible ranged lane: 14 rows, native address/range/status, level, target and queue guard negatives.");
 Console.WriteLine("PASS: real source-linked Lv96+ 3-link/Impalement early-lane protection, no special prequeue or stale lock.");
 Console.WriteLine("PASS: source-linked shared queue across all 21 actual job profiles, single-attempt, timeline/setting/target gates.");
 Console.WriteLine("PASS source-linked DRK early GCD queue: conservative window, exact row/target/shared vs individual recast, native gates and one attempt per cycle.");
 Console.WriteLine("PASS source-linked GCD handoff: two slots, late slot/item denial, native queue/confirmation/lock preserved.");
 Console.WriteLine($"PASS source-linked ordinary tank gate diagnostics: {cases} combinations, exact original evaluation order and no extra receipt reads; GCD and DRK bounds.");
 Console.WriteLine("PASS exact native DRK Unmend fallback (3–20y, prior rejection/range receipt, target and queue guards, no pull or duplicate).");
}
