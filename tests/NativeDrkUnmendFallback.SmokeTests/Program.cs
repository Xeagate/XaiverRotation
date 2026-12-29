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
 Console.WriteLine("PASS source-linked GCD handoff: two slots, late slot/item denial, native queue/confirmation/lock preserved.");
 Console.WriteLine($"PASS source-linked ordinary tank gate diagnostics: {cases} combinations, exact original evaluation order and no extra receipt reads; GCD and DRK bounds.");
 Console.WriteLine("PASS exact native DRK Unmend fallback (3–20y, prior rejection/range receipt, target and queue guards, no pull or duplicate).");
}
