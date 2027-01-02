using System.Runtime.InteropServices;
using XaiverRotation.Engine;
namespace Dalamud.Game.ClientState.Conditions
{
    public enum ConditionFlag {InCombat,OccupiedInCutSceneEvent}
    public sealed class Flags { public bool Combat,Cutscene; public bool this[ConditionFlag flag]=>flag==ConditionFlag.InCombat?Combat:Cutscene; }
}
namespace Dalamud.Game.ClientState.JobGauge.Types {public struct MNKGauge{public byte Chakra;}}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public record struct Job(uint RowId);
    public record struct Status(uint StatusId);
    public interface IPlayerCharacter { Job ClassJob{get;} int Level{get;} bool IsCasting{get;} ulong GameObjectId{get;} List<Status> StatusList{get;} }
    public class Actor:IPlayerCharacter{public Job ClassJob=>new(20);public int Level{get;set;} public bool IsCasting{get;set;} public ulong GameObjectId=>123;public List<Status>StatusList{get;}=[];}
}
namespace Lumina.Excel.Sheets {public struct Action {public uint Row; public bool IsPvP=>false;public bool CanTargetSelf=>true;public bool CanTargetHostile=>false;public bool TargetArea=>false;}}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType{Action}
    public unsafe struct ActionManager
    {
        static ActionManager* instance=(ActionManager*)NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        public static List<uint> Sent=[];
        public static uint Unready,Reject;
        public bool ActionQueued;public float AnimationLock;
        public static ActionManager* Instance()=>instance;
        public static void Reset(){Sent.Clear();Unready=Reject=0;*instance=default;}
        public uint GetAdjustedActionId(uint id)=>id;
        public bool IsRecastTimerActive(ActionType t,uint id)=>false;
        public uint GetActionStatus(ActionType t,uint id,ulong target)=>id==Unready?1u:0u;
        public bool UseAction(ActionType t,uint id,ulong target){if(target!=0xE0000000)throw new Exception("not self");Sent.Add(id);return id!=Reject;}
    }
}
namespace Xaiver.Dalamud
{
    using global::Dalamud.Game.ClientState.Conditions;
    using global::Dalamud.Game.ClientState.JobGauge.Types;
    using FFXIVClientStructs.FFXIV.Client.Game;
    using GameAction=Lumina.Excel.Sheets.Action;
    public static unsafe class Plugin
    {
        public static Flags Condition=new();public static Gauges JobGauges=new();public static Sheet DataManager=new();public static Receipt Trace=new();
        public static uint Blocked;public static bool Training,Waiting;
        public static bool WaitingForActionConfirmation(ActionManager* m,long now)=>Waiting;
        public static bool AllowsSkill(uint row,uint adjusted=0,bool automaticBurst=true)=>Blocked==0 || row!=Blocked&&adjusted!=Blocked;
        public static bool TrainingBlocksSubmission(uint row,string name,ulong target)=>Training;
    }
    public sealed class Gauges {public byte Chakra;public T Get<T>()=>(T)(object)new MNKGauge{Chakra=Chakra};}
    public sealed class Sheet {public Sheet GetExcelSheet<T>()=>this;public bool TryGetRow(uint row,out GameAction action){action=new(){Row=row};return true;}}
    public sealed class Receipt{public void Accepted(uint row,string name,long now){}}
    public static class XaiverTimelineExecutor {public static long? Countdown;public static long? ReadCountdown()=>Countdown;}
    public static class XaiverLocalActionRows {public static string Key(GameAction action)=>action.Row switch{4262=>"Form Shift",XaiverMonkMeditation.Steeled=>"Steeled Meditation",XaiverMonkMeditation.Forbidden=>"Forbidden Meditation",_=>""};}
    public static class XaiverLiveDiagnostics {public static uint Readiness(uint s,uint row)=>s;public static bool SubmissionResult(bool ok,uint row)=>ok;}
}
