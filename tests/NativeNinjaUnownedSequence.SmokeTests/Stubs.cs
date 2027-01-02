using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;
namespace Dalamud.Game.ClientState.Objects.Types
{
    public readonly record struct Row(uint RowId);
    public readonly record struct Status(uint StatusId,uint SourceId,float RemainingTime);
    public interface IBattleChara { List<Status> StatusList {get;} }
    public interface IBattleNpc:IBattleChara { uint NameId{get;} ulong GameObjectId{get;} }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    using global::Dalamud.Game.ClientState.Objects.Types;
    public interface IPlayerCharacter:IBattleChara { Row ClassJob{get;} uint EntityId{get;} uint CurrentHp{get;} byte Level{get;} }
    public class Actor:IPlayerCharacter
    {
        public Row ClassJob{get;set;}=new(30);public uint EntityId=>42;public uint CurrentHp=>1;public byte Level{get;set;}
        public List<Status> StatusList{get;}=new();
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType { Action }
    public unsafe struct ActionManager
    {
        public static bool Available=true;
        private static readonly ActionManager* State=(ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        public static readonly Dictionary<uint,uint> Rows=new();
        public static ActionManager* Instance()=>Available?State:null;
        public uint GetAdjustedActionId(uint row)=>Rows.GetValueOrDefault(row,row);
        public uint GetActionStatus(ActionType type,uint id,ulong target,bool check=true)=>0;
        public static int GetAdjustedRecastTime(ActionType type,uint id)=>2500;
        public ComboState Combo;
        public struct ComboState{public float Timer;public uint Action;}
    }
}
namespace Lumina.Excel.Sheets { public readonly record struct Action(uint RowId,byte ClassJobLevel,string Name); }
namespace Dalamud.Game.ClientState.JobGauge.Enums { public enum DreadCombo { HuntersCoil,SwiftskinsCoil,Dreadwinder } }
namespace Dalamud.Game.ClientState.JobGauge.Types
{
    using Dalamud.Game.ClientState.JobGauge.Enums;
    public sealed class NINGauge { public int Kazematoi; }
    public sealed class SAMGauge { public bool HasGetsu,HasKa; }
    public sealed class RPRGauge { public int LemureShroud,EnshroudedTimeRemaining; }
    public sealed class VPRGauge { public int SerpentCombo,AnguineTribute;public DreadCombo DreadCombo; }
}
namespace Xaiver.Dalamud
{
    using global::Dalamud.Game.ClientState.Objects.SubKinds;
    using global::Dalamud.Game.ClientState.Objects.Types;
    internal static class XaiverPveTarget {internal static bool IsAttackable(IBattleNpc target)=>true;}
    internal static class XaiverLocalActionRows {internal static string Key(GameAction a)=>a.Name;}
    internal static class XaiverVerifiedMonkSamuraiPositionals {internal static string? Read(IPlayerCharacter a,IBattleNpc t)=>null;}
    internal static class XaiverMeleeFacing {internal static XaiverEnemyArc Read(IPlayerCharacter a,IBattleNpc t)=>XaiverEnemyArc.Unknown;}
    internal class Data { internal Sheet GetExcelSheet<T>()=>new(); }
    internal class Sheet {internal bool TryGetRow(uint id,out GameAction a){a=default;return false;}}
    internal class Gauges { internal T Get<T>() where T:new()=>new(); }
    // The unowned/manual preview fixture never opens an ordinary auto GCD scope.
    // Native DRG queue handoff is exercised by its dedicated source-linked test.
    internal static class XaiverOrdinaryGcdQueue
    {
        internal static unsafe bool Ready(global::FFXIVClientStructs.FFXIV.Client.Game.ActionManager* manager,uint row,ulong target)=>false;
    }

    internal static class Plugin
    {
        internal static readonly Data DataManager=new(); internal static readonly Gauges JobGauges=new();
        internal static XaiverMeleeQuickOption MeleeQuickOptions(uint job)=>default;
    }
}
