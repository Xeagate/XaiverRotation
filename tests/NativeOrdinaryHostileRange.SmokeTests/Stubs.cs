using System.Numerics;
using XaiverRotation.Engine;
using NativeObject=FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace FFXIVClientStructs.FFXIV.Client.Game.Object { public struct GameObject { } }
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType { Action }
    public unsafe struct ActionManager
    {
        public static bool Available=true;
        public static uint? Adjusted;
        public static List<(uint Row,nint Source,nint Target)> Calls=[];
        public static Func<uint,nint,uint> Result=(_,_)=>0;
        public static Func<uint,ulong,uint> ReadyResult=(_,_)=>0;
        public uint GetActionStatus(ActionType type,uint row,ulong target,bool checkRecast=true)=>ReadyResult(row,target);
        public static float Range=0;
        public static bool TargetLegal=true;
        public static List<(uint Row,nint Target)> NativeTargetChecks=[];
        public static float GetActionRange(uint row)=>Range;
        public static bool CanUseActionOnTarget(uint row,NativeObject* target){NativeTargetChecks.Add((row,(nint)target));return TargetLegal;}
        public static ActionManager* Instance()=>Available?(ActionManager*)1:null;
        public uint GetAdjustedActionId(uint row)=>Adjusted??row;
        public static uint GetActionInRangeOrLoS(uint row,NativeObject* source,NativeObject* target)
        { Calls.Add((row,(nint)source,(nint)target));return Result(row,(nint)target); }
    }
}
namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat } }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public interface IGameObject { ulong GameObjectId{get;} nint Address{get;} }
    public interface IBattleNpc:IGameObject { bool IsTargetable{get;} uint CurrentHp{get;} Vector3 Position{get;} float HitboxRadius{get;} }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IPlayerCharacter:IGameObject { Xaiver.Dalamud.Ref ClassJob{get;} byte Level{get;} uint CurrentHp{get;} Vector3 Position{get;} float HitboxRadius{get;} }
}
namespace Lumina.Excel.Sheets
{
    public struct Action
    {
        public uint RowId;
        public Xaiver.Dalamud.Ref ActionCategory;
        public bool IsPvP, IsRoleAction, IsPlayerAction, AffectsPosition, CanTargetHostile,
            CanTargetSelf,CanTargetParty,CanTargetAlliance,CanTargetAlly,TargetArea;
        public byte CastType,EffectRange,ClassJobLevel;
        public bool Pinned;
    }
}
namespace Xaiver.Dalamud
{
    public record struct Ref(uint RowId);
    public sealed class Player:IPlayerCharacter
    { public ulong GameObjectId{get;set;}=1; public nint Address{get;set;}=100;
      public Ref ClassJob{get;set;} public byte Level{get;set;}=100; public uint CurrentHp{get;set;}=100; public Vector3 Position{get;set;} public float HitboxRadius{get;set;}=.5f; }
    public sealed class Enemy:IBattleNpc
    { public ulong GameObjectId{get;set;}=2; public nint Address{get;set;}=200;
      public Vector3 Position{get;set;} public float HitboxRadius{get;set;}=1f; public bool IsTargetable{get;set;}=true;public uint CurrentHp{get;set;}=100;public bool Attackable=true;public bool Immune=false; }
    public sealed class Friend:IGameObject
    { public ulong GameObjectId{get;set;}=4;public nint Address{get;set;}=400; }
    public sealed class Objects:List<IGameObject>
    { public Player? LocalPlayer{get;set;} public IGameObject? SearchById(ulong id)=>Find(x=>x.GameObjectId==id); }
    public sealed class Sheet<T>
    {
        public bool TryGetRow(uint id,out T row)
        {
            if(Plugin.Rows.TryGetValue(id,out var value) && value is T t) {row=t;return true;}
            row=default!;return false;
        }
    }
    public sealed class Data
    { public Sheet<T> GetExcelSheet<T>()=>new(); }
    public static class Plugin
    {
        public static Objects ObjectTable{get;}=new();
        public static Data DataManager{get;}=new();
        public static Dictionary<uint,Lumina.Excel.Sheets.Action> Rows=[];
        public static bool IsTraining,IsTeachingProbe;
        public static Dictionary<global::Dalamud.Game.ClientState.Conditions.ConditionFlag,bool> Condition = new(){{global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat,true}};
        public static class TargetManager { public static IGameObject? Target; }
    }
    internal static class XaiverPveTarget
    { internal static bool IsAttackable(IBattleNpc target)=>target is Enemy{Attackable:true,IsTargetable:true,CurrentHp:>0};
      internal static bool IsTeachingTarget(IBattleNpc target)=>IsAttackable(target);
      internal static bool HasConfirmedInvulnerability(IBattleNpc target)=>target is Enemy{Immune:true};
      internal static bool CanDamage(IBattleNpc target)=>Plugin.Condition[global::Dalamud.Game.ClientState.Conditions.ConditionFlag.InCombat]&&IsAttackable(target)&&target is Enemy{Immune:false}; }
    internal static class XaiverLocalActionRows
    { internal static string? Key(Lumina.Excel.Sheets.Action row)=>row.Pinned?XaiverPveActionIdentity.Key(row.RowId):null; }
    internal static class XaiverLiveDiagnostics
    {
        internal static List<(XaiverDecisionReason Reason,uint Row,uint Status)> Seen=[];
        internal static void Candidate(XaiverDecisionReason reason,uint row,uint nativeStatus=0)=>Seen.Add((reason,row,nativeStatus));
    }
}
