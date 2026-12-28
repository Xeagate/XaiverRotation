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
Console.WriteLine("PASS: actual native 21-job area entry route, 0/1/2/3/4/2 engaged enemies, learned/enabled/quest checks, local circles, exact geometry, smart per-row ID, manual/teaching/committed routes, native range and scope.");

namespace Dalamud.Game.ClientState.Conditions
{
    public enum ConditionFlag { InCombat }
}
namespace Dalamud.Game.ClientState.Objects.Types
{
    public readonly record struct ClassJobRef(uint RowId);
    public interface IPlayerCharacter { ClassJobRef ClassJob {get;} Vector3 Position {get;} }
    public sealed class Player : IPlayerCharacter
    {
        public ClassJobRef ClassJob { get;set; }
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
    }
    public sealed record Enemy(ulong GameObjectId,Vector3 Position,bool Engaged=true) : IBattleNpc
    {
        public float HitboxRadius => 0;
    }
}
namespace Lumina.Excel.Sheets
{
    public readonly record struct UnlockRef(uint RowId);
    public readonly record struct Action(uint RowId, byte ClassJobLevel, UnlockRef UnlockLink=default, bool IsPvP=false,
        bool CanTargetHostile=true, bool TargetArea=false)
    { public UnlockRef ActionCategory => new(2); }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public unsafe struct ActionManager
    {
        public static readonly Dictionary<uint,uint> Adjusted = new();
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
        internal static bool CanContinueAuto(IPlayerCharacter actor, IBattleNpc enemy) => enemy.Engaged;
    }
    internal static class XaiverLocalActionRows
    {
        internal static string? Key(GameAction action) => action.RowId != 0 ? "verified" : null;
    }
    internal sealed class FakeCondition
    {
        internal bool Fighting=true;
        public bool this[global::Dalamud.Game.ClientState.Conditions.ConditionFlag _] => Fighting;
    }
    internal sealed class FakeObjectTable : List<IBattleNpc>
    {
        internal IBattleNpc? SearchById(ulong id) => Find(e=>e.GameObjectId==id);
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
    internal static class XaiverNativeHostileRange
    {
        internal static bool Allows(uint row, ulong target) => !Plugin.NativeBlocked.Contains(target);
    }
    internal static class Plugin
    {
        public static bool IsTraining, IsTeachingProbe;
        public static HashSet<ulong> NativeBlocked {get;} = new();
        public static FakeCondition Condition {get;}=new();
        public static FakeObjectTable ObjectTable {get;}=new();
        public static FakeDataManager DataManager {get;}=new();
        public static HashSet<uint> Disabled {get;}=new();
        public static bool AllowsSkill(uint row, uint adjusted=0) => !Disabled.Contains(row) &&
            (adjusted==0 || !Disabled.Contains(adjusted)) && XaiverOffensiveAoeGuard.CandidateAllowed(adjusted==0?row:adjusted);
    }
}
