// Native boundaries are deterministic stubs; the linked selector and Engine
// parser/observer, receipt, candidate policies and lease are the actual sources.
using System.Numerics;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat, Unconscious } }
namespace Dalamud.Game.ClientState.JobGauge.Types {
    public sealed class SCHGauge { public int Aetherflow { get; set; } = 1; }
    public sealed class SGEGauge { public int Addersgall { get; set; }=1; public bool Eukrasia { get; set; } }
}
namespace Dalamud.Game.ClientState.Objects.Enums {
    [Flags] public enum StatusFlags { None=0, Hostile=1, InCombat=2, PartyMember=4, AllianceMember=8, Friend=16 }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds { public enum BattleNpcSubKind { Pet=1 } }
namespace Dalamud.Game.ClientState.Objects.Types {
    public record Status(uint StatusId,float RemainingTime,uint SourceId=0);
    public interface IGameObject { ulong GameObjectId {get;} uint EntityId {get;} Vector3 Position {get;} }
    public interface IBattleChara : IGameObject {
        bool IsDead {get;} uint CurrentHp {get;} uint MaxHp {get;} bool IsCasting {get;}
        StatusFlags StatusFlags {get;} List<Status> StatusList {get;}
    }
    public interface IPlayerCharacter : IBattleChara { uint Level {get;} RowRef ClassJob {get;} }
    public interface IBattleNpc : IBattleChara {
        uint OwnerId {get;} byte SubKind {get;} uint BaseId {get;} uint NameId {get;} string Name {get;} bool IsTargetable {get;}
        float HitboxRadius {get;} uint CastActionId {get;} ulong CastTargetObjectId {get;} byte CastActionType {get;}
        bool IsCastInterruptible {get;} float CurrentCastTime {get;} float TotalCastTime {get;}
    }
    public class Character : IBattleChara {
        public ulong GameObjectId {get;set;} public uint EntityId {get;set;} public Vector3 Position {get;set;}
        public bool IsDead {get;set;} public uint CurrentHp {get;set;}=1000; public uint MaxHp {get;set;}=1000; public bool IsCasting {get;set;}
        public StatusFlags StatusFlags {get;set;} public List<Status> StatusList {get;}=[];
    }
    public sealed class Player : Character,IPlayerCharacter {
        public uint Level {get;set;}=70; public RowRef ClassJob {get;set;} = new(20);
    }
    public sealed class Enemy : Character,IBattleNpc {
        public uint NameId {get;set;}=1234; public string Name {get;set;}="Test enemy";
        public uint OwnerId {get;set;} public byte SubKind {get;set;} public uint BaseId {get;set;}=8168;
        public bool IsTargetable {get;set;}=true;
        // Fixture-only explicit native status result; default test targets are not confirmed immune.
        public bool ConfirmedInvulnerability {get;set;}
        public float HitboxRadius {get;set;}=0;
        public uint CastActionId {get;set;}=9942; public ulong CastTargetObjectId {get;set;}
        public byte CastActionType {get;set;}=(byte)ActionType.Action; public bool IsCastInterruptible {get;set;}
        public float CurrentCastTime {get;set;}=3; public float TotalCastTime {get;set;}=6;
    }
}
namespace Lumina.Excel.Sheets {
    public readonly record struct RowRef(uint RowId);
    public readonly record struct NativeName(string? Value){public override string ToString()=>Value??"";public static implicit operator NativeName(string s)=>new(s);}
    public struct Action {
        public NativeName Name;
        public uint RowId; public RowRef ClassJobCategory,ClassJob,ActionCategory,UnlockLink,AttackType;
        public int ClassJobLevel,Cast100ms,Range,EffectRange,CastType;
        public bool IsRoleAction,IsPvP,IsPlayerAction,TargetArea,CanTargetHostile,CanTargetSelf;
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game {
    public enum ActionType { Action=1 }
    public unsafe struct ActionManager {
        public bool ActionQueued; public float AnimationLock;
        public static HashSet<uint> Cooldown = [], Unavailable = [];
        public static Dictionary<uint,uint> Morphs=[];
        public static List<(uint Row,ulong Target,bool Ground)> Sends=[];
        public static bool Accept=true;
        public static global::System.Action? OnStatus; public static uint StatusHookRow;
        public uint GetAdjustedActionId(uint row) => Morphs.GetValueOrDefault(row,row);
        public bool IsRecastTimerActive(ActionType t,uint row)=>Cooldown.Contains(row);
        public uint GetActionStatus(ActionType t,uint row,ulong target) {
            if(StatusHookRow==0||StatusHookRow==row){var hook=OnStatus;OnStatus=null;hook?.Invoke();}return Unavailable.Contains(row)?1u:0u;
        }
        public bool UseAction(ActionType t,uint row,ulong target) { Sends.Add((row,target,false)); return Accept; }
        public bool UseActionLocation(ActionType t,uint row,ulong target,Vector3* location) { Sends.Add((row,target,true)); return Accept; }
        public static void Reset() { Cooldown.Clear();Unavailable.Clear();Morphs.Clear();Sends.Clear();Accept=true;OnStatus=null;StatusHookRow=0; }
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI {
    public unsafe struct UIState {
        public static bool Unlocked=true;
        public static UIState* Instance() => (UIState*)1;
        public bool IsUnlockLinkUnlockedOrQuestCompleted(uint id)=>Unlocked;
    }
}
namespace FFXIVClientStructs.FFXIV.Client.System.Framework {
    public unsafe struct Framework {
        public void* BGCollisionModule;
        private static Framework* f;
        public static Framework* Instance() {
            if(f==null) f=(Framework*)global::System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(Framework));
            f->BGCollisionModule=(void*)1; return f;
        }
    }
}
namespace FFXIVClientStructs.FFXIV.Common.Component.BGCollision {
    public struct Collision { public Vector3 Point,Normal; }
    public static class BGCollisionModule {
        public static bool Valid=true;
        public static bool RaycastMaterialFilter(Vector3 origin,Vector3 dir,out Collision hit,float max) {
            hit=new(){Point=new(origin.X,origin.Y-.6f,origin.Z),Normal=Vector3.UnitY};return Valid;
        }
    }
}
namespace Xaiver.Dalamud {
    using GameAction=Lumina.Excel.Sheets.Action;
    using global::Dalamud.Game.ClientState.JobGauge.Types;
    internal static class Plugin {
        internal static XaiverTimelinePlayback TimelinePlayback = new();
        internal static Config SavedJobOptionConfiguration = new();
        internal static Client ClientState = new();
        internal static Conditions Condition = new();
        internal static Duty DutyState = new();
        internal static Executor TimelineExecutor = new();
        internal static Party PartyList = new();
        internal static Objects ObjectTable = new();
        internal static Targets TargetManager = new();
        internal static Data DataManager = new();
        internal static Gauges JobGauges = new();
        internal static Buddy BuddyList = new();
        internal static TraceSink Trace = new();
        internal static bool IsTraining,IsTeachingProbe,Transitioning,ViewingCutscene,Pending,SkillBlocked;
        internal static float? BmrEta=3;
        internal static int BmrCalls;
        internal static unsafe bool WaitingForActionConfirmation(ActionManager* m,long now)=>Pending;
        internal static bool AllowsSkill(uint parent,uint row)=>!SkillBlocked;
        internal static bool TrainingBlocksSubmission(uint row,string name,ulong target,bool verifiedHostileMitigation)=>IsTraining||IsTeachingProbe;
        internal static float? TankDefenseRaidwideIn(Vector3 pos){BmrCalls++;return BmrEta;}
        internal sealed class Client { public uint TerritoryType=733; public bool IsLoggedIn=true,IsPvP; }
        internal sealed class Conditions { public bool Combat=true,Unconscious; public bool this[ConditionFlag f]=> f==ConditionFlag.InCombat?Combat:Unconscious; }
        internal sealed class Duty { public RowRef ContentFinderCondition=new(280); }
        internal sealed class Executor { public bool Active; public bool RetryPending {get;set;} }
        internal sealed class Member { public uint EntityId; public IGameObject? GameObject; }
        internal sealed class Party : List<Member?> { public int Length=>Count; public bool IsAlliance; }
        internal sealed class Targets { public IGameObject? Target {get;set;} }
        internal sealed class Objects : List<IGameObject> { public IPlayerCharacter? LocalPlayer; }
        internal sealed class Config { public HashSet<uint> AutoNonTankPartyMitigationJobs=[],AutoTankDefenseJobs=[]; public Dictionary<uint,HashSet<uint>> SplitPartyMitigationActions=[]; public bool AutoTankRaidwideFor(uint job)=>false;public bool AutoReprisalFor(uint job)=>false; public float? BmrRaidwideLeadSeconds=5; }
        internal sealed class Data { public Sheet<GameAction> ActionSheet=new(); public Sheet<T> GetExcelSheet<T>() where T:struct => (Sheet<T>)(object)ActionSheet; }
        internal sealed class Sheet<T> where T:struct { public Dictionary<uint,T> Rows=[]; public bool TryGetRow(uint row,out T value)=>Rows.TryGetValue(row,out value); }
        internal sealed class Gauges {
            public SCHGauge Sch=new();public SGEGauge Sge=new();
            public T Get<T>()=>typeof(T)==typeof(SCHGauge)?(T)(object)Sch:(T)(object)Sge;
        }
        internal sealed class Pet {public IGameObject? GameObject;}
        internal sealed class Buddy {public Pet? PetBuddy;}
        internal sealed class TraceSink {public void Accepted(uint row,string name,long now){}}
    }
    internal static class XaiverPveTarget {
        internal static bool IsAttackable(IBattleNpc e) => e.IsTargetable && e.CurrentHp>0 && !e.IsDead && (e.StatusFlags & StatusFlags.Hostile)!=0;
        internal static bool HasConfirmedInvulnerability(IBattleNpc e) => e is Enemy { ConfirmedInvulnerability: true };
    }
    internal static class XaiverManualChannel { internal static bool ActiveNow; internal static bool Active(IPlayerCharacter p)=>ActiveNow; }
    internal static class XaiverNativeHostileRange { internal static bool InRange=true; internal static bool Allows(uint row,ulong actor)=>InRange; }
    internal static class XaiverLiveDiagnostics
    {
        internal static readonly List<(uint Job,XaiverDecisionStage Stage,XaiverDecisionReason Reason,uint Row,string Detail,uint NativeStatus)> Records=[];
        internal static bool SubmissionResult(bool accepted,uint row)=>accepted;
        internal static void Record(uint job,XaiverDecisionStage stage,XaiverDecisionReason reason,
            string detail="",uint row=0,uint nativeStatus=0,XaiverRotationStopTrigger? stopTrigger=null)
            =>Records.Add((job,stage,reason,row,detail,nativeStatus));
    }
}
