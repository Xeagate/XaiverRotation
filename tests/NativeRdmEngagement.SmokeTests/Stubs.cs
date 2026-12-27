using System.Numerics;
using XaiverRotation.Engine;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game;
using NativeAction = Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag {InCombat} }
namespace Dalamud.Game.ClientState.Objects.Enums { [Flags] public enum StatusFlags {None=0,InCombat=1,IsCasting=2} }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public interface IActor {ulong GameObjectId{get;} uint CurrentHp{get;} Vector3 Position{get;} StatusFlags StatusFlags{get;}}
    public interface IBattleNpc:IActor {float HitboxRadius{get;}}
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IPlayerCharacter:IActor {uint Level{get;} Lumina.Excel.Sheets.RowRef ClassJob{get;}}
}
namespace Lumina.Excel.Sheets
{
    public record struct RowRef(uint RowId);
    public record struct Action(uint RowId, RowRef ClassJob, RowRef ClassJobCategory, RowRef UnlockLink,
        RowRef ActionCategory, uint ClassJobLevel, bool AffectsPosition, bool IsPvP, bool IsRoleAction,
        uint MaxCharges,uint Recast100ms,uint CooldownGroup,string Name);
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType {Action}
    public unsafe struct ActionManager
    {
        public bool ActionQueued; public float AnimationLock;
        public static uint Adjusted,ManualAdjusted,Count,ManualCount,Max,ManualMax,Status,Attempts,Last;
        public static int Group,ManualGroup,CountCalls,DropOnRead;
        public static bool GcdActive; public static float Recast,Elapsed;
        public static bool Reject;
        public static Action? BeforeStatus;
        public uint GetActionStatus(ActionType t,uint a,ulong target){BeforeStatus?.Invoke();return Status;}
        public int GetRecastGroup(int t,uint a)=>a==16527?Group:ManualGroup;
        public static uint GetMaxCharges(uint a,uint level)=>a==16527?Max:ManualMax;
        public uint GetCurrentCharges(uint a){if(++CountCalls==DropOnRead)Count=ManualCount=1;return a==16527?Count:ManualCount;}
        public uint GetAdjustedActionId(uint a)=>a==16527?Adjusted:ManualAdjusted;
        public bool IsRecastTimerActive(ActionType t,uint a)=>GcdActive;
        public float GetRecastTime(ActionType t,uint a)=>Recast;
        public float GetRecastTimeElapsed(ActionType t,uint a)=>Elapsed;
        public bool UseAction(ActionType t,uint a,ulong target){Attempts++;Last=a;if(Reject)return false;Count--;ManualCount--;return true;}
    }
}
namespace Xaiver.Dalamud
{
    public sealed class Actor:IPlayerCharacter
    {
        public uint Level{get;set;}=70; public ulong GameObjectId{get;set;}=1; public uint CurrentHp{get;set;}=10;
        public Vector3 Position{get;set;} public StatusFlags StatusFlags{get;set;}
        public Lumina.Excel.Sheets.RowRef ClassJob{get;set;}=new(35);
    }
    public sealed class Enemy:IBattleNpc
    {
        public ulong GameObjectId{get;set;}=2; public uint CurrentHp{get;set;}=10;
        public Vector3 Position{get;set;}=new(3,0,0); public StatusFlags StatusFlags{get;set;}=StatusFlags.InCombat;
        public float HitboxRadius{get;set;} public bool Hostile=true;
    }
    public sealed class Conditions{public bool Combat=true;public bool this[ConditionFlag flag]=>Combat;}
    public sealed class Objects{public IPlayerCharacter? LocalPlayer;}
    public sealed class Targets{public object? Target;}
    public sealed class Executor{public bool Active;}
    public sealed class Playback{public bool IsArmed;}
    public sealed class Sheet
    {
        public Dictionary<uint,NativeAction> Rows=new();
        public bool TryGetRow(uint a,out NativeAction row)=>Rows.TryGetValue(a,out row);
    }
    public sealed class Data{public Sheet Sheet=new();public Sheet GetExcelSheet<T>()=>Sheet;}
    public static class Plugin
    {
        public static bool IsTraining,Allow=true;public static XaiverRedMageQuickOption RedMageQuickOptions;
        public static Executor TimelineExecutor=new(); public static Playback TimelinePlayback=new();
        public static Conditions Condition=new(); public static Objects ObjectTable=new(); public static Targets TargetManager=new(); public static Data DataManager=new();
        public static bool AllowsSkill(uint a,uint b)=>Allow;
    }
    public static class XaiverPveTarget {public static bool CanDamage(IBattleNpc t)=>t is Enemy {Hostile:true,CurrentHp:>0};}
    public static class UiZhTw {public static string Label(string s)=>s;}
}
