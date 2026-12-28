using FFXIVClientStructs.FFXIV.Client.Game;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

static void Check(bool ok,string msg) { if(!ok) throw new Exception(msg); }
static Enemy Reset(Actor actor,uint job=32)
{
    actor.ClassJob=new(job);
    actor.Level=100;
    actor.CurrentHp=100;
    actor.IsCasting=false;
    Plugin.Options=XaiverJobCombatOption.AllowInterrupt;
    Plugin.Disabled=0;
    Plugin.Condition.Combat=true;
    Plugin.ClientState.IsPvP=false;
    Plugin.IsTraining=Plugin.IsTeachingProbe=Plugin.Waiting=Plugin.BlockSubmission=false;
    Plugin.TimelineExecutor.Active=false;
    Plugin.ObjectTable.Clear();
    Plugin.Trace.AcceptedActions.Clear();
    XaiverNativeHostileRange.Blocked.Clear();
    ActionManager.Sent.Clear();
    ActionManager.Unready.Clear();
    ActionManager.Reject=ActionManager.HostUnavailable=false;
    ActionManager.AdjustedOverride=0;
    ActionManager.BeforeStatus=null;
    Plugin.DataManager.Npcs.Rows[11]=new(1); // ordinary
    foreach(var row in new uint[]{7538,7551,7863}) Plugin.DataManager.Actions.Rows[row]=new(true,false,true,false,false);
    Plugin.DataManager.Actions.Rows[7541]=new(true,false,false,true,false);
    var e=new Enemy(2);Plugin.ObjectTable.Add(e);return e;
}
unsafe
{
    var actor=new Actor();
    ActionManager manager=new();ActionManager.Current=&manager;

    // The actual selector and hard interrupt fallback are linked from production source.
    foreach (var (job,row,level) in new (uint,uint,uint)[]{(19,7538,18),(21,7538,18),(32,7538,18),(37,7538,18),
        (23,7551,24),(31,7551,24),(38,7551,24),(20,7863,10),(22,7863,10),(30,7863,10),(34,7863,10),(39,7863,10),(41,7863,10)})
    {
        var selected=Reset(actor,job); selected.IsCasting=false;
        actor.Level=level;
        var other=new Enemy(3);Plugin.ObjectTable.Add(other);
        var candidate=XaiverJobUtilityWeave.FindInterrupt(&manager,actor,selected);
        Check(candidate?.Row==row&&candidate?.Target==other.GameObjectId,$"off-target cast job={job}");
        actor.Level=level-1;
        Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,selected)==null,$"level sync job={job}");
        actor.Level=level;
        other.Engaged=false;
        Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,selected)==null,$"uncharged mob job={job}");
    }
    var first=Reset(actor);
    var urgent=new Enemy(3){CurrentCastTime=2.3f};Plugin.ObjectTable.Add(urgent);
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)?.Target==3,"earliest legal cast");
    XaiverNativeHostileRange.Blocked.Add(3);
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)?.Target==2,"out-of-range fallback");
    XaiverNativeHostileRange.Blocked.Clear();
    ActionManager.Unready.Add((7538,3));
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)?.Target==2,"not-ready fallback");
    ActionManager.Unready.Clear();
    Plugin.IsTraining=true;first.IsCasting=false;
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"teaching does not scan");
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,urgent)?.Target==3,"teaching retains selected preview");
    Plugin.IsTraining=false;
    urgent.IsCastInterruptible=false;
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"reject non-red");
    urgent.IsCastInterruptible=true;urgent.CurrentCastTime=2.9f;
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"reject expired cast");
    urgent.CurrentCastTime=float.NaN;
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"reject invalid cast");

    first=Reset(actor,20);
    Plugin.DataManager.Npcs.Rows[11]=new(2);
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"leg sweep boss veto");
    Plugin.DataManager.Npcs.Rows[11]=new(1);
    first.StatusList.Add(new(39,5));
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)==null,"leg sweep immunity veto");
    first.StatusList.Clear();
    Check(XaiverJobUtilityWeave.FindInterrupt(&manager,actor,first)?.Row==7863,"leg sweep ordinary only");

    foreach (var job in new uint[]{19,21,32,37,23,31,38})
    {
        first=Reset(actor,job);
        var recovery=new XaiverTargetlessInterruptRecovery();
        var row=XaiverJobCombatOptions.InterruptFor(job).Row;
        Check(recovery.TryUse(actor,1000),$"targetless hard interrupt job={job}");
        Check(ActionManager.Sent.SequenceEqual(new[]{(row,first.GameObjectId)}) &&
            Plugin.Trace.AcceptedActions.Count==1,"exact native sender and receipt");
        Check(!recovery.TryUse(actor,1100)&&ActionManager.Sent.Count==1,"receipt retry");
    }
    void Deny(Action<Enemy> change,string why,uint job=32)
    {
        var e=Reset(actor,job);
        ActionManager.Current->ActionQueued=false;ActionManager.Current->AnimationLock=0;
        change(e);
        var recovery=new XaiverTargetlessInterruptRecovery();
        Check(!recovery.TryUse(actor,1000)&&ActionManager.Sent.Count==0,why);
    }
    Deny(e=>e.IsCasting=false,"missing cast");
    Deny(e=>e.Engaged=false,"unengaged target");
    Deny(e=>e.IsCastInterruptible=false,"non-interruptible");
    Deny(e=>e.CurrentCastTime=2.9f,"expired");
    Deny(e=>Plugin.Options=XaiverJobCombatOption.None,"disabled option");
    Deny(e=>Plugin.Disabled=7538,"disabled skill");
    Deny(e=>Plugin.BlockSubmission=true,"mechanic/training gate");
    Deny(e=>Plugin.Waiting=true,"receipt guard");
    Deny(e=>Plugin.TimelineExecutor.Active=true,"active timeline");
    Deny(e=>Plugin.IsTraining=true,"training");
    Deny(e=>Plugin.ClientState.IsPvP=true,"pvp");
    Deny(e=>actor.IsCasting=true,"player casting");
    Deny(e=>Plugin.Condition.Combat=false,"out of combat");
    Deny(e=>XaiverNativeHostileRange.Blocked.Add(e.GameObjectId),"native range");
    Deny(e=>ActionManager.Unready.Add((7538,e.GameObjectId)),"native recast");
    Deny(e=>ActionManager.AdjustedOverride=999,"wrong morph");
    Deny(e=>Plugin.DataManager.Actions.Rows[7538]=new(true,true,true,false,false),"pvp row");
    Deny(e=>ActionManager.HostUnavailable=true,"host unavailable");
    Deny(e=>ActionManager.BeforeStatus=()=>e.IsCasting=false,"cast vanishes during readiness");
    Deny(e=>{},"targetless leg sweep excluded",20);

    first=Reset(actor);
    var rejected=new XaiverTargetlessInterruptRecovery();
    ActionManager.Reject=true;
    Check(!rejected.TryUse(actor,1000)&&ActionManager.Sent.Count==1 &&
        Plugin.Trace.AcceptedActions.Count==0,"native reject no receipt");
    Check(!rejected.TryUse(actor,1050)&&ActionManager.Sent.Count==1,"reject backoff");
    ActionManager.Current=null;
}
Console.WriteLine("PASS: actual linked interrupt target selection and targetless hard-interrupt sender — all 13 role job rows, no target writes, native readiness/range/level/role immunity, missing/ended cast, cooldown, ownership, and receipt guards.");
