using System.Numerics;
using XaiverRotation.Engine;
using Xaiver.Dalamud;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Conditions;

namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat, Unconscious, BoundByDuty, BoundByDuty56, BoundByDuty95 } }
namespace Dalamud.Game.ClientState.JobGauge.Types { public struct PLDGauge { public int OathGauge; } }
namespace Dalamud.Game.ClientState.Objects.Enums
{
    [Flags] public enum StatusFlags { None=0, InCombat=1, Hostile=2, PartyMember=4 }
}
namespace Dalamud.Game.ClientState.Objects.Types
{
    public interface IGameObject { ulong GameObjectId {get;} Vector3 Position {get;} }
    public interface IBattleChara : IGameObject { List<Status> StatusList {get;} }
    public interface IBattleNpc : IBattleChara
    {
        uint BaseId {get;} uint NameId {get;} uint MaxHp {get;} uint CurrentHp {get;} bool IsTargetable {get;} bool IsDead {get;}
        StatusFlags StatusFlags {get;} ulong TargetObjectId {get;} float HitboxRadius {get;}
        bool IsCasting {get;} bool IsCastInterruptible {get;} uint CastActionId {get;} byte CastActionType {get;}
        ulong CastTargetObjectId {get;} float CurrentCastTime {get;} float TotalCastTime {get;}
    }
    public readonly record struct Status(uint StatusId,float RemainingTime);
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IPlayerCharacter : IBattleChara
    {
        RowRef ClassJob {get;} byte Level {get;} uint EntityId {get;} uint CurrentHp {get;} uint MaxHp {get;} uint CurrentMp {get;}
        bool IsCasting {get;} bool IsDead {get;} StatusFlags StatusFlags {get;}
    }
}
public readonly record struct RowRef(uint RowId);
namespace Lumina.Excel.Sheets
{
    public struct ContentFinderCondition
    { public uint RowId; public RowRef ContentType,TerritoryType; public bool HighEndDuty,PvP,IsInDutyFinder,LevelingRoulette,HighLevelRoulette,LevelCapRoulette,ExpertRoulette,MSQRoulette,TrialRoulette,NormalRaidRoulette,AllianceRoulette; }
    public struct Action
    {
        public uint RowId; public string Name; public RowRef ClassJobCategory, ActionCategory, UnlockLink, AttackType;
        public bool IsPlayerAction, IsPvP, CanTargetSelf, CanTargetHostile, TargetArea, IsRoleAction;
        public int Range, EffectRange, Cast100ms, ClassJobLevel, CastType, Recast100ms;
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType : byte { Action=1 }
    public struct ActionManager
    {
        public bool ActionQueued; public float AnimationLock;
        public static bool Cooldown, Reject, Unavailable, Morph;
        public static int SubmissionCalls;
        public static float RecastTotal=90, RecastElapsed=0;
        public static Dictionary<uint,(float Total,float Elapsed)> RowClocks=[];
        public static Dictionary<uint,uint> RowMorphs=[];
        public uint GetAdjustedActionId(uint action)=>Morph?action+1:RowMorphs.GetValueOrDefault(action,action);
        public bool IsRecastTimerActive(ActionType type,uint action)=>Cooldown||RowClocks.ContainsKey(action);
        public uint GetActionStatus(ActionType type,uint action,ulong target,bool checkRecast=true)=>Unavailable||checkRecast&&(Cooldown||RowClocks.ContainsKey(action))?1u:0u;
        public float GetRecastTime(ActionType type,uint action)=>RowClocks.TryGetValue(action,out var clock)?clock.Total:RecastTotal;
        public float GetRecastTimeElapsed(ActionType type,uint action)=>RowClocks.TryGetValue(action,out var clock)?clock.Elapsed:RecastElapsed;
        public bool UseAction(ActionType type,uint action,ulong target){SubmissionCalls++;return !Reject;}
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
    public unsafe struct UIState
    {
        private static readonly UIState* state=(UIState*)System.Runtime.InteropServices.NativeMemory.Alloc((nuint)sizeof(UIState));
        public static bool Unlocked=true;
        public static UIState* Instance()=>state;
        public bool IsUnlockLinkUnlockedOrQuestCompleted(uint id)=>Unlocked;
    }
}
namespace Xaiver.Dalamud
{
    public sealed class Player : IPlayerCharacter
    {
        public ulong GameObjectId {get;set;}=9;
        public uint EntityId => (uint)GameObjectId;
        public Vector3 Position {get;set;}=Vector3.Zero;
        public List<Status> StatusList {get;}=[];
        public RowRef ClassJob {get;set;}=new(19);
        public byte Level {get;set;}=70; public uint CurrentHp {get;set;}=10000; public uint MaxHp {get;set;}=10000;
        public uint CurrentMp {get;set;}=10000; public bool IsCasting {get;set;} public bool IsDead {get;set;}
        public StatusFlags StatusFlags {get;set;}=StatusFlags.PartyMember|StatusFlags.InCombat;
    }
    public sealed class Enemy : IBattleNpc
    {
        public ulong GameObjectId {get;set;}=12;
        public Vector3 Position {get;set;}=new(0,0,4);
        public List<Status> StatusList {get;}=[];
        public uint BaseId {get;set;}=XaiverUcobRaidPreview.Bahamut;
        public uint CurrentHp {get;set;}=100000; public uint MaxHp {get;set;}=100000; public uint NameId {get;set;}=123; public bool IsTargetable {get;set;}=true; public bool IsDead {get;set;}
        public StatusFlags StatusFlags {get;set;}=StatusFlags.Hostile|StatusFlags.InCombat;
        public ulong TargetObjectId {get;set;}=9; public float HitboxRadius {get;set;}=2;
        public bool IsCasting {get;set;}=true; public bool IsCastInterruptible {get;set;} public uint CastActionId {get;set;}=9942;
        public byte CastActionType {get;set;}=1; public ulong CastTargetObjectId {get;set;}=12;
        public float CurrentCastTime {get;set;}=1.2f; public float TotalCastTime {get;set;}=6;
    }
    public sealed class Objects : List<IGameObject> { public IPlayerCharacter? LocalPlayer {get;set;} }
    public sealed class PartyMember { public IGameObject? GameObject {get;set;} public uint EntityId=>GameObject is IPlayerCharacter p?p.EntityId:0; }
    public sealed class Party : List<PartyMember> { public int Length=>Count; public bool IsAlliance {get;set;} }
    public sealed class Client { public bool IsPvP; public bool IsLoggedIn=true; public uint TerritoryType=733; }
    public sealed class Duty { public RowRef ContentFinderCondition=new(1); }
    public sealed class Conditions { public bool Bound; public bool this[ConditionFlag flag] => flag==ConditionFlag.InCombat || flag==ConditionFlag.BoundByDuty&&Bound; }
    public sealed class Executor { public bool Active,RetryPending; }
    public sealed class Gauges { public T Get<T>() where T:struct=>default; }
    public sealed class Settings
    {
        public HashSet<uint> AutoTankDefenseJobs=[];
        public Dictionary<uint,XaiverTankPullDefenseOptions> Pull=[];
        public XaiverTankPullDefenseOptions TankPullDefenseFor(uint job)=>Pull.GetValueOrDefault(job,XaiverTankPullDefenseOptions.Default);
        public HashSet<uint> Group=new(){19,21,32,37}, Reprisal=[];
        public float? BmrRaidwideLeadSeconds=5, NativeSelfBusterLeadSeconds=3.5f;
        public bool AutoTankRaidwideFor(uint job)=>Group.Contains(job);
        public bool AutoReprisalFor(uint job)=>Reprisal.Contains(job);
    }
    public sealed class Data
    {
        public Dictionary<uint,Lumina.Excel.Sheets.Action> Rows=[];
        public Dictionary<uint,Lumina.Excel.Sheets.ContentFinderCondition> Duties=[];
        public Sheet<T> GetExcelSheet<T>() where T:struct=>new(typeof(T)==typeof(Lumina.Excel.Sheets.Action)? (object)Rows:Duties);
    }
    public sealed class Sheet<T>(object rows) where T:struct
    {
        public bool TryGetRow(uint id,out T value)
        {
            if (rows is Dictionary<uint,T> dict && dict.TryGetValue(id,out value))return true;
            value=default;return false;
        }
    }
    internal sealed class LocalCharacter { public bool IsLoaded=true; public ulong ContentId=1234; }
    internal static class Plugin
    {
        public static LocalCharacter PlayerState=new();
        public static Client ClientState=new(); public static Duty DutyState=new(); public static Conditions Condition=new();
        public static Party PartyList=new(); public static Objects ObjectTable=new(); public static Executor TimelineExecutor=new();
        public static Gauges JobGauges=new(); public static Data DataManager=new(); public static Settings? SavedJobOptionConfiguration=new();
        public static XaiverTimelinePlayback TimelinePlayback=new();
        public static bool IsTraining=false, IsTeachingProbe=false, Transitioning=false, ViewingCutscene=false, Allowed=true, Waiting=false;
        public static bool AllowsSkill(uint parent,uint action)=>Allowed;
        public static bool RotationEnabledFor(uint job)=>true;
        public static unsafe bool WaitingForActionConfirmation(FFXIVClientStructs.FFXIV.Client.Game.ActionManager* manager,long tick)=>Waiting;
        public static int BmrReads;
        public static bool BmrAvailable=true;
        public static float? TankDefenseRaidwideIn(Vector3 pos){BmrReads++;return BmrAvailable ? 1 : null;}
        public static float? ConfirmedLocalTankbusterIn(){BmrReads++;return BmrAvailable ? 1 : null;}
    }
    internal static class XaiverPveTarget
    {
        internal static bool CanDamage(IBattleNpc npc)=>IsAttackable(npc);
        internal static bool IsAttackable(IBattleNpc npc)=>npc.CurrentHp>0 && npc.IsTargetable && !npc.IsDead &&
            (npc.StatusFlags & StatusFlags.Hostile)!=0;
    }
    internal static class XaiverJobUtilityWeave { internal readonly record struct Candidate(uint Row,string Name,ulong Target); }
    internal static class XaiverLocalActionRows { internal static string Key(Lumina.Excel.Sheets.Action action)=>action.Name; }
    internal static class XaiverMitigationObservation
    {
        internal static List<(XaiverDecisionReason Reason,uint Row)> TankReasons=[];
        internal static void TankGate(IPlayerCharacter actor,long now,XaiverDecisionReason reason,uint row=0)=>TankReasons.Add((reason,row));
        internal static void TargetlessSpecRejected(IPlayerCharacter actor,IBattleNpc enemy,long now,XaiverMitigationJournal.Diagnostic reason) {}
        internal static void Tank(IPlayerCharacter actor,XaiverTankDefenseEvent evt,long now,
            XaiverMitigationJournal.Decision decision,string message,uint row=0,XaiverMitigationJournal.Diagnostic reason=XaiverMitigationJournal.Diagnostic.None) {}
    }
}
