using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Xaiver.Dalamud;
using GameAction = Lumina.Excel.Sheets.Action;

unsafe
{
    var manager = ActionManager.Instance();
    var actor = new Player(19,60);
    var target = new Enemy(123,true);
    Plugin.Sheet.Rows[3539]=new(3539,60,new(67573));
    Plugin.Sheet.Rows[21]=new(21,26,new(12345));
    UIState.Unlocks.Add(12345);
    manager->Combo = new(15,10);
    bool Ready() => XaiverTankQuestSyncNative.ReadyRageAfterLockedRoyal(ActionManager.Instance(),actor,target,21,3539);
    void Check(bool actual, string name) { if (!actual) throw new Exception(name); }
    Check(Ready(),"verified native Rage after locked Royal");
    actor.Level=59; Check(!Ready(),"Lv59 normal route"); actor.Level=60;
    actor.Level=70; Check(Ready(),"Lv70 quest-incomplete route"); actor.Level=60;
    UIState.Unlocks.Add(67573); Check(!Ready(),"already unlocked Royal never fallback"); UIState.Unlocks.Remove(67573);
    UIState.Available=false; Check(!Ready(),"unknown quest state fails closed"); UIState.Available=true;
    UIState.Unlocks.Remove(12345); Check(!Ready(),"Rage itself not learned"); UIState.Unlocks.Add(12345);
    Plugin.Sheet.Rows[3539]=new(3539,60,new(0)); Check(!Ready(),"no Royal quest evidence"); Plugin.Sheet.Rows[3539]=new(3539,60,new(67573));
    Plugin.Sheet.Rows.Remove(3539); Check(!Ready(),"missing exact Royal data"); Plugin.Sheet.Rows[3539]=new(3539,60,new(67573));
    manager->Adjusted=3539; Check(!Ready(),"native has adjusted to Royal"); manager->Adjusted=21;
    Plugin.Disabled.Add(3539); Check(!Ready(),"Royal disabled"); Plugin.Disabled.Clear();
    Plugin.Disabled.Add(21); Check(!Ready(),"Rage disabled"); Plugin.Disabled.Clear();
    manager->Status=7; Check(!Ready(),"native rejection"); manager->Status=0;
    manager->Recast=true; Check(!Ready(),"native recast"); manager->Recast=false;
    Plugin.NativeRange=false; Check(!Ready(),"native range/LoS rejected"); Plugin.NativeRange=true;
    target.Damageable=false; Check(!Ready(),"target not damageable"); target.Damageable=true;
    manager->Combo=new(15,0); Check(!Ready(),"expired combo"); manager->Combo=new(16,10); Check(!Ready(),"not Riot combo");
    manager->Combo=new(15,10);
    Check(!XaiverTankQuestSyncNative.ReadyRageAfterLockedRoyal(manager,actor,target,21,9999),"wrong configured Royal row");
    Check(!XaiverTankQuestSyncNative.ReadyRageAfterLockedRoyal(null,actor,target,21,3539),"missing manager");
    actor.ClassJob=new(21); Check(!Ready(),"wrong job");
    Console.WriteLine("PASS: actual native PLD quest-incomplete Rage fallback; level, exact quest, adjusted row, both skill switches, combo, recast, native status, target and range gates.");
}

namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public record struct Job(uint RowId);
    public interface IPlayerCharacter { Job ClassJob {get;} byte Level {get;} }
    public sealed class Player(uint job, byte level) : IPlayerCharacter { public Job ClassJob {get;set;}=new(job); public byte Level {get;set;}=level; }
    public sealed class Enemy(ulong id,bool damage) : IBattleNpc { public ulong GameObjectId => id; public bool Damageable {get;set;}=damage; }
}
namespace Dalamud.Game.ClientState.Objects.Types
{
    public interface IBattleNpc { ulong GameObjectId {get;} bool Damageable {get;} }
}
namespace Lumina.Excel.Sheets
{
    public readonly record struct UnlockRef(uint RowId);
    public readonly record struct Action(uint RowId,byte ClassJobLevel, UnlockRef UnlockLink, bool IsPvP=false);
}
namespace FFXIVClientStructs.FFXIV.Client.Game
{
    public enum ActionType { Action }
    public record struct ComboDetails(uint Action,float Timer);
    public unsafe struct ActionManager
    {
        public ComboDetails Combo;
        public uint Adjusted, Status;
        public bool Recast;
        private static readonly ActionManager* state = (ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        static ActionManager(){state->Adjusted=21;}
        public static ActionManager* Instance()=>state;
        public uint GetAdjustedActionId(uint row)=>Adjusted;
        public bool IsRecastTimerActive(ActionType type,uint row)=>Recast;
        public uint GetActionStatus(ActionType type,uint row,ulong target)=>Status;
    }
}
namespace FFXIVClientStructs.FFXIV.Client.Game.UI
{
    public unsafe struct UIState
    {
        public static bool Available=true;
        public static readonly HashSet<uint> Unlocks=new();
        private static readonly UIState* state=(UIState*)System.Runtime.InteropServices.NativeMemory.Alloc(1);
        public static UIState* Instance()=>Available?state:null;
        public bool IsUnlockLinkUnlockedOrQuestCompleted(uint row)=>Unlocks.Contains(row);
    }
}
namespace Xaiver.Dalamud
{
    internal static class XaiverPveTarget { internal static bool CanDamage(IBattleNpc enemy)=>enemy.Damageable; }
    internal static class XaiverNativeHostileRange { internal static bool Allows(uint row,ulong target)=>Plugin.NativeRange; }
    internal static class XaiverLocalActionRows { internal static string? Key(GameAction action)=>action.RowId switch {21=>"Rage of Halone",3539=>"Royal Authority",_=>null}; }
    internal sealed class ActionSheet
    {
        internal readonly Dictionary<uint,GameAction> Rows=new();
        internal bool TryGetRow(uint id,out GameAction action)=>Rows.TryGetValue(id,out action);
    }
    internal sealed class Data { public ActionSheet GetExcelSheet<T>()=>Plugin.Sheet; }
    internal static class Plugin
    {
        internal static readonly ActionSheet Sheet=new();
        internal static readonly Data DataManager=new();
        internal static readonly HashSet<uint> Disabled=new();
        internal static bool NativeRange=true;
        internal static bool AllowsSkill(uint row,uint adjusted=0)=>!Disabled.Contains(row)&&!Disabled.Contains(adjusted);
    }
}
