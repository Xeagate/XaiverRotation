using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace FFXIVClientStructs.FFXIV.Client.Game { public enum ActionType { Action=1 } }
namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat } }
namespace Dalamud.Game.ClientState.Objects.Enums { [Flags] public enum StatusFlags { None = 0, InCombat = 1 } }
namespace Dalamud.Game.ClientState.Objects.Types
{
    public interface IGameObject { ulong GameObjectId { get; } }
    public interface IBattleNpc : IGameObject
    {
        bool IsTargetable { get; }
        uint CurrentHp { get; }
        uint MaxHp { get; }
        Vector3 Position { get; }
        float HitboxRadius { get; }
        ulong TargetObjectId { get; }
        uint NameId { get; }
        StatusFlags StatusFlags { get; }
        bool IsCasting { get; }
        byte CastActionType { get; }
        float CurrentCastTime { get; }
        float TotalCastTime { get; }
        ulong CastTargetObjectId { get; }
    }
}
namespace Dalamud.Game.ClientState.Objects.SubKinds
{
    public interface IPlayerCharacter : IGameObject
    {
        uint CurrentHp { get; }
        Vector3 Position { get; }
        Xaiver.Dalamud.JobRef ClassJob { get; }
    }
}
namespace Xaiver.Dalamud
{
    public record struct JobRef(uint RowId);
    public sealed class Actor : IPlayerCharacter
    {
        public ulong GameObjectId { get; set; }
        public uint CurrentHp { get; set; } = 100;
        public Vector3 Position { get; set; }
        public JobRef ClassJob { get; set; } = new(32);
    }
    public sealed class Enemy : IBattleNpc
    {
        public ulong GameObjectId { get; set; }
        public uint CurrentHp { get; set; } = 100;
        public uint MaxHp { get; set; } = 100;
        public Vector3 Position { get; set; }
        public float HitboxRadius { get; set; } = 1;
        public ulong TargetObjectId { get; set; } = 1;
        public uint NameId { get; set; }
        public StatusFlags StatusFlags { get; set; } = StatusFlags.InCombat;
        public bool IsTargetable { get; set; } = true;
        public bool Immune { get; set; }
        public bool IsCasting { get; set; }
        public byte CastActionType { get; set; } = 1;
        public float CurrentCastTime { get; set; }
        public float TotalCastTime { get; set; }
        public ulong CastTargetObjectId { get; set; }
    }
    public sealed class Objects : List<IGameObject>
    {
        public IGameObject? SearchById(ulong id) => Find(o => o.GameObjectId == id);
    }
    public record Member(IGameObject? GameObject);
    public sealed class Party : List<Member>
    {
        public int Length => Count;
    }
    public sealed class Targets { public IGameObject? Target { get; set; } }
    public sealed class Conditions
    {
        public bool InCombat { get; set; } = true;
        public bool this[ConditionFlag flag] => InCombat;
    }
    public sealed class Client { public bool IsPvP { get; set; } }
    public static class Plugin
    {
        public static Objects ObjectTable { get; } = new();
        public static Party PartyList { get; } = new();
        public static Targets TargetManager { get; } = new();
        public static Conditions Condition { get; } = new();
        public static Client ClientState { get; } = new();
    }
    internal static class XaiverPveTarget
    {
        internal static bool CanDamage(IBattleNpc npc) => Plugin.Condition.InCombat && !Plugin.ClientState.IsPvP &&
            npc is Enemy { Immune: false, IsTargetable: true, CurrentHp: > 0 };
    }
}
