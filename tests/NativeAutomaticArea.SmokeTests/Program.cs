// Link the exact native candidate gate. Game API data are deliberately controlled fixtures;
// geometry and all native gate decisions are production code, not a parallel imitation.
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Xaiver.Dalamud;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Game;

static void Expect(bool value, string description)
{
    if (!value) throw new InvalidOperationException(description);
}
(uint Job, uint Root)[] jobs = [(19,7381),(21,41),(32,3621),(37,16141),(20,62),(22,86),(30,2254),
    (34,25780),(39,24376),(41,34614),(23,106),(31,2870),(38,15993),(25,147),(27,16511),(35,16524),
    (42,34656),(24,139),(28,16539),(33,3615),(40,24297)];
foreach (var (_, root) in jobs) Plugin.DataManager.Sheet.Rows[root] = new(root,1);
var actor = new Player();
var a = new Enemy(1, new(2,0,0));
var b = new Enemy(2, new(3,0,0));
var c = new Enemy(3, new(4,0,1));
var d = new Enemy(4, new(3,0,1));
var ineligible = new Enemy(8, new(1,0,0), false);
foreach (var (job, root) in jobs)
{
    actor.ClassJob = new(job);
    foreach (var n in new[] { 0, 1, 2, 3, 4, 2 })
    {
        Plugin.ObjectTable.Clear();
        Plugin.ObjectTable.AddRange(new[] { a,b,c,d }.Take(n).Cast<IBattleNpc>());
        Plugin.ObjectTable.Add(ineligible); // Unengaged target must never inflate the cohort.
        using var scope = XaiverOffensiveAoeGuard.Begin(actor, b);
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100) == (n>=3), $"job {job}, {n} engaged");
        if (n>=3)
            Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId), $"job {job}, actual row");
    }
    Plugin.ObjectTable.Clear();
    Plugin.ObjectTable.AddRange([a,b,c]);
    using (XaiverOffensiveAoeGuard.Begin(actor,b))
    {
        Plugin.Disabled.Add(root);
        Expect(!XaiverOffensiveAoeGuard.AreaRoute(job,100), $"job {job}, disabled starter");
        Plugin.Disabled.Clear();
        Plugin.DataManager.Sheet.Rows[root] = new(root, 101);
        Expect(!XaiverOffensiveAoeGuard.AreaRoute(job,100), $"job {job}, unlearned starter");
        Plugin.DataManager.Sheet.Rows[root] = new(root,1,new(77));
        Expect(!XaiverOffensiveAoeGuard.AreaRoute(job,100), $"job {job}, quest locked");
        UIState.Unlocks.Add(77);
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100), $"job {job}, quest confirmed");
        UIState.Unlocks.Clear();
        Plugin.DataManager.Sheet.Rows[root] = new(root,1);
    }
}
// Independently pinned PvE Action.csv blob 515b673829eedcefb61a2f1a9439393c9890ae5a
// at xivapi/ffxiv-datamining 5d45773d: exact root skill level and quest fields.
// Sweep every effective sync level at the actual native AreaRoute entry, not a planner sample.
(uint Row, byte Lv, uint Quest)[] pinnedAreaRows = [(7381,6,0),(41,10,0),(3621,6,0),(16141,10,0),
    (62,26,0),(86,40,66605),(2254,38,0),(7483,26,0),(7484,35,0),(25780,86,0),(24376,25,0),(34614,25,0),
    (106,18,0),(2870,18,0),(15993,15,0),(147,18,0),(25793,12,0),(16511,26,0),
    (16524,18,0),(16525,22,0),(7509,15,0),(34656,25,0),(139,45,66619),(16539,46,0),(3615,45,67553),(24297,46,0)];
(uint Job,byte Minimum,uint Quest)[] pinnedAreaJobs = [(19,6,0),(21,10,0),(32,6,0),(37,10,0),
    (20,26,0),(22,40,66605),(30,38,0),(34,26,0),(39,25,0),(41,25,0),(23,18,0),(31,18,0),
    (38,15,0),(25,12,0),(27,26,0),(35,15,0),(42,25,0),(24,45,66619),(28,46,0),(33,45,67553),(40,46,0)];
foreach (var (row,level,quest) in pinnedAreaRows) Plugin.DataManager.Sheet.Rows[row]=new(row,level,new(quest));
foreach(var (job,minimum,quest) in pinnedAreaJobs)
{
    actor.ClassJob=new(job);Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange([a,b,c]);
    foreach(bool unlocked in new[]{false,true})
    {
        UIState.Unlocks.Clear();if(unlocked && quest!=0) UIState.Unlocks.Add(quest);
        for(byte level=1;level<=100;level++)
        {
            actor.Level=level;
            using var scope = XaiverOffensiveAoeGuard.Begin(actor,b);
            Expect(XaiverOffensiveAoeGuard.AreaRoute(job,level)==(level>=minimum&&(quest==0||unlocked)),
                $"actual native AoE gate sync {job}:{level} quest {quest}:{unlocked}");
        }
    }
}
UIState.Unlocks.Clear();actor.Level=100;
// Restore original generic synthetic rows for the fixture sections that separately test mutations.
foreach (var (row,_,_) in pinnedAreaRows) Plugin.DataManager.Sheet.Rows.Remove(row);
foreach (var (_,root) in jobs) Plugin.DataManager.Sheet.Rows[root]=new(root,1);
Console.WriteLine("PASS: 4200 actual area-entry sync/quest boundary cases across 21 jobs and all effective levels 1–100 (pinned Action row levels/quests).");
// Every actual group route must re-prove its three-hit cohort at final send.
// The same framework scope can lose a mob between the first candidate and the final native check.
foreach (var (job, root) in jobs)
{
    actor.ClassJob = new(job);
    Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange([a,b,c]);
    using (XaiverOffensiveAoeGuard.Begin(actor,b))
    {
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100),$"job {job} initial three-hit route");
        Plugin.ObjectTable.Remove(c);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} final removed third target");
        Plugin.ObjectTable.Add(c);
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} fresh 3-to-2-to-3 recovery: final removed third target");
    }
    Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange([a,b,c]);
    using (XaiverOffensiveAoeGuard.Begin(actor,b))
    {
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100),$"job {job} initial three-hit route before death");
        Plugin.ObjectTable[2]=c with{Health=0};
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} final dead third target");
        Plugin.ObjectTable[2]=c;
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} fresh 3-to-2-to-3 recovery: final dead third target");
    }
    Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange([a,b,c]);
    using (XaiverOffensiveAoeGuard.Begin(actor,b))
    {
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100),$"job {job} initial three-hit route before movement");
        Plugin.ObjectTable[2]=c with{Position=new(24,0,24)};
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} final third target moved out of footprint");
        Plugin.ObjectTable[2]=c;
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} fresh 3-to-2-to-3 recovery: final third target moved out of footprint");
    }
    Plugin.ObjectTable.Clear();Plugin.ObjectTable.AddRange([a,b,c]);
    using (XaiverOffensiveAoeGuard.Begin(actor,b))
    {
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100),$"job {job} initial three-hit route before engagement loss");
        Plugin.ObjectTable[2]=c with{Engaged=false};
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} final third target no longer eligible");
        Plugin.ObjectTable[2]=c;
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,b.GameObjectId),$"job {job} fresh 3-to-2-to-3 recovery: final third target no longer eligible");
    }
}
actor.ClassJob = new(32);
using (XaiverOffensiveAoeGuard.Begin(actor, b))
{
    Plugin.Condition.Fighting = false;
    Expect(!XaiverOffensiveAoeGuard.AreaRoute(32,100), "out of combat must not activate group lane");
    Plugin.Condition.Fighting = true;
}
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.AddRange([a,b,new Enemy(3,new(20,0,20)), ineligible]);
using (XaiverOffensiveAoeGuard.Begin(actor, b))
    Expect(!XaiverOffensiveAoeGuard.AreaRoute(32,100), "third enemy outside actual self circle");
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.AddRange([a,b,new Enemy(1,new(4,0,0))]);
using (XaiverOffensiveAoeGuard.Begin(actor, b))
    Expect(!XaiverOffensiveAoeGuard.AreaRoute(32,100), "duplicate ID");
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.AddRange([a,b,c,new Enemy(9,new(15,0,0))]);
actor.ClassJob = new(24);
using (XaiverOffensiveAoeGuard.Begin(actor, Plugin.ObjectTable[^1]))
    Expect(XaiverOffensiveAoeGuard.AreaRoute(24,100), "WHM three local enemies even though selected anchor is distant");
Expect(!XaiverOffensiveAoeGuard.AreaRoute(24,100), "missing scope must fail closed");
// Alternate cluster east; selected hostile north is isolated. The same production
// guard must choose a row-specific target ID and reject sending back to the old aim.
var north = new Enemy(10, new(0,0,8));
var east = new Enemy(12, new(6,0,0));
var east2 = new Enemy(13, new(7,0,0));
var east3 = new Enemy(14, new(8,0,0));
var east4 = new Enemy(15, new(8,0,1));
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.AddRange([north,east,east2,east3,east4, new Enemy(16,new(7,0,0),false)]);
foreach (var (job, root) in jobs)
{
    actor.ClassJob = new(job);
    var shape = XaiverOffensiveAoePolicy.Footprint(root)?.Shape;
    if (shape is not (XaiverAoeShape.TargetCircle or XaiverAoeShape.Cone or XaiverAoeShape.Line)) continue;
    using (XaiverOffensiveAoeGuard.Begin(actor,north))
    {
        Expect(XaiverOffensiveAoeGuard.ResolveTarget(root,north.GameObjectId)==north.GameObjectId,$"manual unchanged {job}");
        Expect(!XaiverOffensiveAoeGuard.AreaRoute(job,100),$"manual cannot use other cluster {job}");
    }
    using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
    {
        Expect(XaiverOffensiveAoeGuard.AreaRoute(job,100),$"auto alternate legal cluster {job}");
        var actual = XaiverOffensiveAoeGuard.ResolveTarget(root,north.GameObjectId);
        Expect(actual==east.GameObjectId,$"highest cluster and deterministic tie {job}, got {actual}");
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(root,actual),$"selected ID really legal {job}");
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(root,north.GameObjectId),$"old ID not authorized {job}");
        Expect(XaiverOffensiveAoeGuard.ResolveTarget(root,east2.GameObjectId)==east2.GameObjectId,$"explicit different target unchanged {job}");
        using (XaiverOffensiveAoeGuard.Begin(actor,north))
            Expect(XaiverOffensiveAoeGuard.ResolveTarget(root,north.GameObjectId)==actual,$"adapter nested scope retains auto {job}");
    }
}
// Smart scoring remains the original chosen aim, but its fresh footprint
// at the actual final check must still have three distinct eligible victims.
actor.ClassJob = new(27);
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
{
    var actual= XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId);
    Expect(actual==east.GameObjectId && XaiverOffensiveAoeGuard.SubmissionAllowed(16511,actual),"initial smart target and whole cohort valid");
    Plugin.ObjectTable.Remove(east3);Plugin.ObjectTable.Remove(east4);
    Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(16511,actual),"smart chosen aim loses third and fourth victims before submit");
    Expect(XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId)==actual,"final gate does not overwrite cached candidate or retarget");
    Plugin.ObjectTable.Add(east3);
    Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(16511,actual),"fresh same aim restored three legal hits in same scope");
    Plugin.ObjectTable.Remove(east);Plugin.ObjectTable.Add(east4);
    Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(16511,actual),"removed chosen smart aim cannot target another cohort member");
    Plugin.ObjectTable.Add(east);
}
// A still-reachable cluster is not a reason to submit on the vanished original target.
using (XaiverOffensiveAoeGuard.Begin(actor,east))
{
    Expect(XaiverOffensiveAoeGuard.AreaRoute(27,100),"manual initial target valid with three other nearby members");
    Plugin.ObjectTable.Remove(east);
    Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(16511,east.GameObjectId),"manual original target vanished even though enough neighbors remain");
    Plugin.ObjectTable.Add(east);
}
actor.ClassJob = new(27);
Plugin.NativeBlocked.Add(east.GameObjectId);
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
{
    var actual = XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId);
    Expect(actual==east2.GameObjectId,"native range/LoS blocked best aim; choose next eligible");
    Plugin.NativeBlocked.Add(actual);
    Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(16511,actual),"final ID native recheck blocks stale route");
}
Plugin.NativeBlocked.Clear();
Plugin.IsTraining=true;
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
    Expect(XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId)==north.GameObjectId,"training never retargets");
Plugin.IsTraining=false;
Plugin.IsTeachingProbe=true;
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
    Expect(XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId)==north.GameObjectId,"teaching probe never retargets");
Plugin.IsTeachingProbe=false;
// Adjusted row geometry and skill enablement, not a stale base-row permit.
actor.ClassJob = new(31);
Plugin.DataManager.Sheet.Rows[25786]=new(25786,1);
ActionManager.Adjusted[2870]=25786;
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
{
    Plugin.Disabled.Add(25786);
    Expect(!XaiverOffensiveAoeGuard.AreaRoute(31,100),"disabled synced upgrade denies area route");
    Plugin.Disabled.Clear();
    Expect(XaiverOffensiveAoeGuard.AreaRoute(31,100),"verified synced upgrade gives exact route");
}
ActionManager.Adjusted.Clear();
Plugin.DataManager.Sheet.Rows[2266]=new(2266,1);
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
    Expect(XaiverOffensiveAoeGuard.ResolveTarget(2266,north.GameObjectId)==north.GameObjectId,"Ninja committed mudra not retargeted");
Plugin.ObjectTable.Clear();
Plugin.ObjectTable.AddRange([north,east,east2]);
using (XaiverOffensiveAoeGuard.Begin(actor,north,smartAuto:true))
    Expect(XaiverOffensiveAoeGuard.ResolveTarget(16511,north.GameObjectId)==north.GameObjectId,"two enemies never grant AoE");
// Exercise actual scoped guard and native validator with controlled native state.
var monkTarget = new Enemy(101, new(6,0,0));
var second = new Enemy(102, new(7,0,0));
var third = new Enemy(103, new(8,0,0));
var potentialUnengaged = new Enemy(104, new(0,0,11),false);
actor.ClassJob=new(20);actor.Level=70;
Plugin.ObjectTable.LocalPlayer=actor;
Plugin.TargetManager.Target=monkTarget;
Plugin.ObjectTable.Clear(); Plugin.ObjectTable.Add(monkTarget);
Plugin.JobGauges.Chakra.Chakra=5;
Plugin.MonkOption = XaiverMeleeQuickOption.MonkRangedChakra;
const uint hf = XaiverMonkRangedChakra.HowlingFist, en = XaiverMonkRangedChakra.Enlightenment;
Plugin.DataManager.Sheet.Rows[hf]=new(hf,40,new(XaiverMonkRangedChakra.HowlingQuest),
    Category:4, JobCategory:21,Range:10,EffectRange:10);
Plugin.DataManager.Sheet.Rows[en]=new(en,74,Category:4, JobCategory:21,Range:10,EffectRange:10);
UIState.Unlocks.Add(XaiverMonkRangedChakra.HowlingQuest);
using (XaiverOffensiveAoeGuard.Begin(actor,monkTarget,smartAuto:true))
{
    Expect(!XaiverOffensiveAoeGuard.CandidateAllowed(hf),"normal group guard still denies one target");
    using (XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor,monkTarget,false))
    {
        Expect(XaiverOffensiveAoeGuard.CandidateAllowed(hf) && XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"single selected native valid far Chakra");
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,second.GameObjectId),"wrong aim rejected");
        Expect(XaiverOffensiveAoeGuard.ResolveTarget(hf,monkTarget.GameObjectId)==monkTarget.GameObjectId,"no alternate aim");
        Plugin.ObjectTable.Add(potentialUnengaged);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"late unengaged near boundary veto");
        Plugin.ObjectTable.Remove(potentialUnengaged);
        Plugin.ObjectTable.Add(second);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"two enemies in ordinary single permission still blocked");
        Plugin.ObjectTable.Remove(second);
        Plugin.NativeBlocked.Add(monkTarget.GameObjectId);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"native LoS rechecked");
        Plugin.NativeBlocked.Clear();
        Plugin.MonkOption=XaiverMeleeQuickOption.None;
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"explicit preference disabled mid-scope");
        Plugin.MonkOption=XaiverMeleeQuickOption.MonkRangedChakra;
        Plugin.TargetManager.Target=second;
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"manual target switch supersedes solo");
        Plugin.TargetManager.Target=monkTarget;
        Plugin.Transitioning=true;
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"real safety transition");
        Plugin.Transitioning=false;
        Plugin.ViewingCutscene=true;
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"cutscene never sends");
        Plugin.ViewingCutscene=false;
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(hf,monkTarget.GameObjectId),"same legal target resumes after release");
        foreach (byte level in new byte[]{40,70,74,96,100})
        {
            actor.Level=level;
            var wanted=XaiverMonkRangedChakra.ExpectedRow(level);
            ActionManager.Adjusted[hf]=wanted;
            foreach (byte chakra in new byte[]{0,4,5,10})
            {
                Plugin.JobGauges.Chakra.Chakra=chakra;
                Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(wanted,monkTarget.GameObjectId)==(chakra>=5),$"native exact level {level}, chakra {chakra}");
            }
            var wrong=wanted==hf?en:hf;
            Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(wrong,monkTarget.GameObjectId),$"wrong synced morph {level}");
        }
        UIState.Unlocks.Clear();
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"base job quest missing");
        UIState.Unlocks.Add(XaiverMonkRangedChakra.HowlingQuest);
        ActionManager.Rejected=true;
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"native readiness rejected");
        ActionManager.Rejected=false;
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"native recovery same scope");
    }
    Expect(!XaiverOffensiveAoeGuard.CandidateAllowed(en),"disposed solo scope does not leak");
}
// User-reported threshold: sample center/hitbox distances around 5m and 10m.
// Native range remains independently authoritative and must reject when blocked.
actor.Level=100;
Plugin.JobGauges.Chakra.Chakra=5;
ActionManager.Adjusted[hf]=en;
foreach (float hitbox in new[]{0f,1.5f,3f})
foreach (float effective in new[]{3f,3.01f,4.99f,5f,5.01f,6f,8f,10f,10.01f})
{
    var exact = new Enemy(201,new(effective+hitbox,0,0), Radius:hitbox);
    Plugin.TargetManager.Target=exact;
    Plugin.ObjectTable.Clear(); Plugin.ObjectTable.Add(exact);
    using (XaiverOffensiveAoeGuard.Begin(actor,exact,smartAuto:true))
    using (XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor,exact,false))
    {
        // Floating point boundary tolerance: derive the same actual effective value from the fixture.
        var actual = exact.Position.X - hitbox;
        bool eligible = actual>3f && actual<=10f;
        foreach (byte chakra in new byte[]{4,5,10})
        {
            Plugin.JobGauges.Chakra.Chakra=chakra;
            Expect(XaiverOffensiveAoeGuard.CandidateAllowed(en)==(eligible&&chakra>=5),
                $"solo candidate at {actual}m radius {hitbox}, chakra {chakra}");
            Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(en,exact.GameObjectId)==(eligible&&chakra>=5),
                $"solo submission at {actual}m radius {hitbox}, chakra {chakra}");
        }
        Plugin.NativeBlocked.Add(exact.GameObjectId);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(en,exact.GameObjectId),"native veto preserved at all distances");
        Plugin.NativeBlocked.Clear();
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(en,exact.GameObjectId)==eligible,"native release recovers");
    }
}
Plugin.TargetManager.Target=monkTarget;
Plugin.ObjectTable.Clear(); Plugin.ObjectTable.Add(monkTarget);
using (XaiverOffensiveAoeGuard.Begin(actor,monkTarget,smartAuto:true))
{
    Plugin.ObjectTable.Add(second);
    Plugin.ObjectTable.Add(third);
    using (XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor,monkTarget,true))
    {
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"explicit three-target group");
        Plugin.ObjectTable.Remove(third);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"fresh sample drops group to two; not solo");
        Plugin.ObjectTable.Add(third);
        Plugin.ObjectTable.Add(potentialUnengaged);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(en,monkTarget.GameObjectId),"group cannot touch potential unengaged");
        Plugin.ObjectTable.Remove(potentialUnengaged);
    }
}
foreach (var reason in new[]{XaiverDecisionReason.MonkRangedScopeMissing,XaiverDecisionReason.MonkRangedGaugeUnavailable,
    XaiverDecisionReason.MonkRangedSkillUnverified,XaiverDecisionReason.MonkRangedQuestUnverified,
    XaiverDecisionReason.MonkRangedCollateral,XaiverDecisionReason.MonkRangedSelectionMissing,
    XaiverDecisionReason.PlannerRangeGate,XaiverDecisionReason.NativeNotReady})
    Expect(XaiverLiveDiagnostics.Samples.Any(x=>x.Reason==reason),$"typed local rejection: {reason}");
Expect(XaiverLiveDiagnostics.Samples.Any(x=>x.Reason==XaiverDecisionReason.NativeNotReady&&x.Status==1),
    "native readiness return code observed");
// Exact missing-flag solo proof: no extra collateral permission and no ordinary AoE expansion.
actor.Level=70;ActionManager.Adjusted[hf]=hf;
Plugin.MonkOption=XaiverMeleeQuickOption.MonkRangedChakra;Plugin.JobGauges.Chakra.Chakra=5;
var injured=new Enemy(201,new(8,0,0),false,0,50,actor.GameObjectId);
Plugin.ObjectTable.Clear();Plugin.ObjectTable.Add(injured);Plugin.TargetManager.Target=injured;
using (XaiverOffensiveAoeGuard.Begin(actor,injured))
using (XaiverVisibleRangedEngagement.Begin(actor,injured,true))
{
    Expect(!XaiverOffensiveAoeGuard.CandidateAllowed(hf),"normal group lane still refuses raw-missing flag enemy");
    using (XaiverOffensiveAoeGuard.BeginMonkRangedChakra(actor,injured,true))
    {
        Expect(XaiverOffensiveAoeGuard.SubmissionAllowed(hf,injured.GameObjectId),"same selected injured victim solo Chakra only");
        Plugin.ObjectTable.Add(second);Plugin.ObjectTable.Add(third);
        Expect(!XaiverOffensiveAoeGuard.SubmissionAllowed(hf,injured.GameObjectId),"even with group permission, alternate evidence never expands targets");
    }
}
Console.WriteLine("PASS: production Monk scoped guard/native row: Lv40/70/74/96/100, five/ten chakra, exact target/quest/morph/LoS, fresh collateral and release, no ordinary AoE exception leakage.");
Console.WriteLine("PASS: 84 same-scope final-cohort losses and 84 fresh 3-to-2-to-3 recoveries across all 21 jobs (removed/dead/moved/unengaged), fresh smart/manual aim and no retarget.");
Console.WriteLine("PASS: actual native 21-job area entry route, 0/1/2/3/4/2 engaged enemies, learned/enabled/quest checks, local circles, exact geometry, smart per-row ID, manual/teaching/committed routes, native range and scope.");

namespace Dalamud.Game.ClientState.Conditions
{
    public enum ConditionFlag { InCombat, Unconscious }
}
namespace Dalamud.Game.ClientState.Objects.Enums { [Flags] public enum StatusFlags { None=0, InCombat=1, Hostile=2 } }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public readonly record struct ClassJobRef(uint RowId);
    public interface IPlayerCharacter { ClassJobRef ClassJob {get;} Vector3 Position {get;} byte Level {get;} uint CurrentHp {get;} ulong GameObjectId {get;} bool IsCasting {get;} nint Address {get;} global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags StatusFlags {get;} }
    public sealed class Player : IPlayerCharacter
    {
        public ClassJobRef ClassJob { get;set; }
        public byte Level {get;set;}=100;
        public uint CurrentHp => 100;
        public ulong GameObjectId => 999;
        public bool IsCasting => false;
        public nint Address=>(nint)GameObjectId;
        public global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags StatusFlags=>global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags.InCombat;
        public Vector3 Position => Vector3.Zero;
    }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IBattleNpc
    {
        ulong GameObjectId {get;}
        Vector3 Position {get;}
        float HitboxRadius {get;}
        bool Engaged {get;}
        uint CurrentHp {get;}
        nint Address {get;}
        uint MaxHp {get;}
        ulong TargetObjectId {get;}
        global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags StatusFlags {get;}
    }
    public sealed record Enemy(ulong GameObjectId,Vector3 Position,bool Engaged=true,float Radius=0,uint Health=100,ulong Victim=999) : IBattleNpc
    {
        public float HitboxRadius => Radius;
        public uint CurrentHp => Health;
        public uint MaxHp=>100;
        public ulong TargetObjectId=>Victim;
        public global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags StatusFlags=>Engaged?global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags.InCombat:global::Dalamud.Game.ClientState.Objects.Enums.StatusFlags.None;
        public nint Address => (nint)GameObjectId;
    }
}
namespace Lumina.Excel.Sheets
{
    public readonly record struct UnlockRef(uint RowId);
    public readonly record struct Action(uint RowId, byte ClassJobLevel, UnlockRef UnlockLink=default, bool IsPvP=false,
        bool CanTargetHostile=true, bool TargetArea=false, uint Category=2, uint JobCategory=21,
        int Range=0, int EffectRange=0)
    { public UnlockRef ActionCategory => new(Category); public UnlockRef ClassJobCategory => new(JobCategory);
        public int Cast100ms => 0; public bool IsPlayerAction => true; public bool CanTargetSelf => false; public bool AffectsPosition => false; public bool IsRoleAction => false; }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType { Action }
    public unsafe struct ActionManager
    {
        public static readonly Dictionary<uint,uint> Adjusted = new();
        public static bool Rejected;
        public bool ActionQueued => false;
        public float AnimationLock => 0;
        public uint GetActionStatus(ActionType type,uint row,ulong target) => Rejected ? 1u : 0u;
        public bool IsRecastTimerActive(ActionType type,uint row) => false;
        private static readonly ActionManager* state = (ActionManager*)System.Runtime.InteropServices.NativeMemory.Alloc(1);
        public static ActionManager* Instance() => state;
        public uint GetAdjustedActionId(uint row) => Adjusted.GetValueOrDefault(row,row);
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
    public unsafe struct UIState
    {
        public static readonly HashSet<uint> Unlocks = new();
        private static readonly UIState* state = (UIState*)System.Runtime.InteropServices.NativeMemory.Alloc(1);
        public static UIState* Instance() => state;
        public bool IsUnlockLinkUnlockedOrQuestCompleted(uint row) => Unlocks.Contains(row);
    }
}
namespace Xaiver.Dalamud
{
    internal static class XaiverTargetSelector
    {
        // This stand-in is intentionally an input boundary: actual cohort construction
        // and geometry come from production guard; the game's target filtering is not simulated.
        internal static bool CanContinueAuto(IPlayerCharacter actor, IBattleNpc enemy) => enemy.Engaged && enemy.CurrentHp > 0;
    }
    internal static class XaiverLocalActionRows
    {
        internal static string? Key(GameAction action) => action.RowId switch
        {
           25763=>"Howling Fist",16474=>"Enlightenment",0=>null,_=>"verified"
        };
    }
    internal sealed class FakeCondition
    {
        internal bool Fighting=true;
        public bool this[global::Dalamud.Game.ClientState.Conditions.ConditionFlag flag] => flag ==
            global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat && Fighting;
    }
    internal sealed class FakeObjectTable : List<IBattleNpc>
    {
        internal IBattleNpc? SearchById(ulong id) => Find(e=>e.GameObjectId==id);
        internal IPlayerCharacter? LocalPlayer {get;set;}
    }
    internal sealed class FakeDataManager
    {
        internal FakeActionSheet Sheet {get;} = new();
        public FakeActionSheet GetExcelSheet<T>() => Sheet;
    }
    internal sealed class FakeActionSheet
    {
        internal Dictionary<uint,GameAction> Rows {get;} = new();
        public bool TryGetRow(uint row,out GameAction action) => Rows.TryGetValue(row,out action);
    }
    internal static class XaiverLiveDiagnostics
    {
        internal static readonly List<(XaiverDecisionReason Reason,uint Row,uint Status)> Samples=new();
        internal static void Candidate(XaiverDecisionReason reason,uint row,uint nativeStatus=0) => Samples.Add((reason,row,nativeStatus));
        internal static uint Readiness(uint status,uint row)=>status;
    }
    internal static class XaiverPveTarget { internal static bool CanDamage(IBattleNpc enemy)=>enemy.CurrentHp>0; }
    internal sealed class PartyMember { public IPlayerCharacter? GameObject {get;set;} }
    internal static class XaiverNativeHostileRange
    {
        internal static bool Allows(uint row, ulong target) => !Plugin.NativeBlocked.Contains(target);
    }
    internal sealed class NativeTarget { internal IBattleNpc? Target; }
    internal sealed class NativeClient { public bool IsLoggedIn=>true; public bool IsPvP=>false; }
    internal sealed class NativeGauge
    {
        public global::Dalamud.Game.ClientState.JobGauge.Types.MNKGauge Chakra {get;}=new();
        public T Get<T>() => (T)(object)Chakra;
    }
    internal static class Plugin
    {
        public static bool IsTraining, IsTeachingProbe, Transitioning, ViewingCutscene;
        public static PartyMember?[] PartyList=[];
        public static unsafe bool WaitingForActionConfirmation(ActionManager* manager,long now)=>false;
        public static XaiverMeleeQuickOption MonkOption;
        public static XaiverMeleeQuickOption MeleeQuickOptions(uint job)=>MonkOption;
        public static NativeTarget TargetManager {get;}=new();
        public static NativeClient ClientState {get;}=new();
        public static NativeGauge JobGauges {get;}=new();
        public static HashSet<ulong> NativeBlocked {get;} = new();
        public static FakeCondition Condition {get;}=new();
        public static FakeObjectTable ObjectTable {get;}=new();
        public static FakeDataManager DataManager {get;}=new();
        public static HashSet<uint> Disabled {get;}=new();
        public static bool AllowsSkill(uint row, uint adjusted=0) => !Disabled.Contains(row) &&
            (adjusted==0 || !Disabled.Contains(adjusted)) && XaiverOffensiveAoeGuard.CandidateAllowed(adjusted==0?row:adjusted);
    }
}

namespace Dalamud.Game.ClientState.JobGauge.Types { public sealed class MNKGauge { public byte Chakra {get;set;} } }
