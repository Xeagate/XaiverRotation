using System.Numerics;
namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat, Unconscious } }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public record Job(uint RowId);
    public interface IBattleNpc { ulong GameObjectId {get;} nint Address {get;} Vector3 Position {get;} float HitboxRadius {get;} bool Damageable {get;} }
    public sealed record Enemy(ulong GameObjectId,nint Address,Vector3 Position,float HitboxRadius,bool Damageable):IBattleNpc;
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    using global::Dalamud.Game.ClientState.Objects.Types;
    public interface IPlayerCharacter { uint CurrentHp {get;} Job ClassJob {get;} ulong GameObjectId {get;} nint Address {get;} Vector3 Position {get;} }
    public sealed record Player(uint CurrentHp,Job ClassJob,ulong GameObjectId,nint Address,Vector3 Position):IPlayerCharacter;
}
namespace Xaiver.Dalamud
{
    using global::Dalamud.Game.ClientState.Conditions;
    using global::Dalamud.Game.ClientState.Objects.SubKinds;
    using global::Dalamud.Game.ClientState.Objects.Types;
    internal static class Plugin
    {
        internal static Client ClientState=new();
        internal static Table ObjectTable=new();
        internal static Targets TargetManager=new();
        internal static Dictionary<ConditionFlag,bool> Condition=new(){{ConditionFlag.InCombat,true},{ConditionFlag.Unconscious,false}};
        internal static bool Transitioning {get;set;} internal static bool ViewingCutscene {get;set;} internal static bool IsTraining {get;set;} internal static bool IsTeachingProbe {get;set;}
        internal class Client {public bool IsLoggedIn=true;public bool IsPvP {get;set;}public uint TerritoryType=733;}
        internal class Table { public IPlayerCharacter? LocalPlayer;public IBattleNpc? Enemy;public IBattleNpc? SearchById(ulong id)=>Enemy?.GameObjectId==id?Enemy:null;}
        internal class Targets {public IBattleNpc? Target;}
    }
    internal static class XaiverPveTarget {internal static bool CanDamage(IBattleNpc enemy)=>enemy.Damageable;}
}
