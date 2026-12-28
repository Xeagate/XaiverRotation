using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat } }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public sealed record Status(uint StatusId, float RemainingTime);
    public interface IBattleNpc
    {
        ulong GameObjectId { get; }
        uint CastActionId { get; }
        bool IsCasting { get; }
        bool IsCastInterruptible { get; }
        float CurrentCastTime { get; }
        float TotalCastTime { get; }
        uint BaseId { get; }
        List<Status> StatusList { get; }
    }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IPlayerCharacter
    {
        uint Level { get; }
        uint CurrentHp { get; }
        uint MaxHp { get; }
        ulong GameObjectId { get; }
        bool IsCasting { get; }
        Lumina.Excel.Sheets.RowRef ClassJob { get; }
    }
}
namespace Lumina.Excel.Sheets
{
    public record struct RowRef(uint RowId);
    public record struct Action(bool IsRoleAction, bool IsPvP, bool CanTargetHostile, bool CanTargetSelf, bool TargetArea);
    public record struct BNpcBase(int Rank);
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType { Action }
    public unsafe struct ActionManager
    {
        public bool ActionQueued;
        public float AnimationLock;
        public static ActionManager* Current;
        public static bool HostUnavailable;
        public static List<(uint Row, ulong Target)> Sent = new();
        public static HashSet<(uint Row, ulong Target)> Unready = new();
        public static uint AdjustedOverride;
        public static bool Reject;
        public static System.Action? BeforeStatus;
        public static ActionManager* Instance() => HostUnavailable ? null : Current;
        public uint GetAdjustedActionId(uint row) => AdjustedOverride == 0 ? row : AdjustedOverride;
        public uint GetActionStatus(ActionType a, uint row, ulong target)
        {
            BeforeStatus?.Invoke();
            return Unready.Contains((row,target)) ? 1u : 0u;
        }
        public bool UseAction(ActionType a, uint row, ulong target)
        {
            Sent.Add((row,target));
            return !Reject;
        }
    }
}
namespace Xaiver.Dalamud
{
    internal sealed class Actor : IPlayerCharacter
    {
        public uint Level { get; set; } = 100;
        public uint CurrentHp { get; set; } = 100;
        public uint MaxHp { get; set; } = 100;
        public ulong GameObjectId { get; set; } = 1;
        public bool IsCasting { get; set; }
        public Lumina.Excel.Sheets.RowRef ClassJob { get; set; } = new(32);
    }
    internal sealed class Enemy(ulong id) : IBattleNpc
    {
        public ulong GameObjectId { get; set; } = id;
        public uint CastActionId { get; set; } = 100;
        public bool IsCasting { get; set; } = true;
        public bool IsCastInterruptible { get; set; } = true;
        public float CurrentCastTime { get; set; } = 1;
        public float TotalCastTime { get; set; } = 3;
        public uint BaseId { get; set; } = 11;
        public List<Status> StatusList { get; } = new();
        public bool Attackable { get; set; } = true;
        public bool Engaged { get; set; } = true;
    }
    internal sealed class Sheet<T> where T:struct
    {
        public Dictionary<uint,T> Rows { get; } = new();
        public bool TryGetRow(uint k,out T v) => Rows.TryGetValue(k,out v);
    }
    internal sealed class Data
    {
        public Sheet<Lumina.Excel.Sheets.Action> Actions {get;} = new();
        public Sheet<Lumina.Excel.Sheets.BNpcBase> Npcs {get;} = new();
        public Sheet<T> GetExcelSheet<T>() where T:struct
            => typeof(T)==typeof(Lumina.Excel.Sheets.Action) ? (Sheet<T>)(object)Actions : (Sheet<T>)(object)Npcs;
    }
    internal sealed class Condition
    {
        public bool Combat=true;
        public bool this[ConditionFlag f]=>Combat;
    }
    internal sealed class Client { public bool IsPvP; }
    internal sealed class Timeline { public bool Active; }
    internal sealed class Objects : List<object>
    {
        public object? SearchById(ulong id) => this.OfType<IBattleNpc>().FirstOrDefault(x=>x.GameObjectId==id);
    }
    internal sealed class TraceLog
    {
        public List<(uint, string)> AcceptedActions = new();
        public void Accepted(uint row,string name,long now)=>AcceptedActions.Add((row,name));
    }
    internal static unsafe class Plugin
    {
        public static bool IsTraining,IsTeachingProbe,Waiting,BlockSubmission;
        public static uint Disabled;
        public static readonly Condition Condition=new();
        public static readonly Client ClientState=new();
        public static readonly Data DataManager=new();
        public static readonly Objects ObjectTable=new();
        public static readonly Timeline TimelineExecutor=new();
        public static readonly TraceLog Trace=new();
        public static XaiverJobCombatOption Options = XaiverJobCombatOption.AllowInterrupt;
        public static XaiverJobCombatOption CombatOptionsFor(uint _) => Options;
        public static bool AllowsSkill(uint row) => row != Disabled;
        public static bool WaitingForActionConfirmation(ActionManager* _,long now)=>Waiting;
        public static bool TrainingBlocksSubmission(uint row,string name,ulong target)=>BlockSubmission;
    }
    internal static class XaiverPveTarget { public static bool IsAttackable(IBattleNpc enemy)=>enemy is Enemy {Attackable:true}; }
    internal static class XaiverTargetSelector
    {
        public static bool CanContinueAuto(IPlayerCharacter actor,IBattleNpc enemy)=>enemy is Enemy {Attackable:true,Engaged:true};
    }
    internal static class XaiverNativeHostileRange
    {
        public static HashSet<ulong> Blocked = new();
        public static bool Allows(uint row,ulong target)=>!Blocked.Contains(target);
    }
    internal static class XaiverLiveDiagnostics
    {
        public static uint Readiness(uint status,uint row)=>status;
        public static bool SubmissionResult(bool result,uint row)=>result;
    }
}
