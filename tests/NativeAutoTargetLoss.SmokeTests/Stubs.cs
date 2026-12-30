using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;

namespace FFXIVClientStructs.FFXIV.Client.Game { public enum ActionType { Action=1 } }
namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat, BoundByDuty, BoundByDuty56, BoundByDuty95 } }
namespace Dalamud.Game.ClientState.Objects.Enums { [Flags] public enum StatusFlags { None = 0, InCombat = 1, AllianceMember = 2, Hostile = 4 } }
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
        uint EntityId { get; }
        bool IsDead { get; }
        StatusFlags StatusFlags { get; }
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
        public uint EntityId => (uint)GameObjectId;
        public bool IsDead { get; set; }
        public StatusFlags StatusFlags { get; set; }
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
    public record Member(IGameObject? GameObject, ulong ContentId = 0, uint EntityId = 0, uint CurrentHP = 0, JobRef Territory = default);
    public sealed class Party : List<Member>
    {
        public int Length => Count;
        public bool IsAlliance { get; set; }
        public nint GroupManagerAddress { get; set; } = 1;
        public List<Member> Alliance { get; } = new();
        public nint GetAllianceMemberAddress(int i) => i < Alliance.Count ? i + 1 : 0;
        public Member? CreateAllianceMemberReference(nint addr) => addr > 0 && addr <= Alliance.Count ? Alliance[(int)addr-1] : null;
    }
    public sealed class Targets { public IGameObject? Target { get; set; } }
    public sealed class Conditions
    {
        public bool InCombat { get; set; } = true;
        public bool Bound { get; set; }
        public bool this[ConditionFlag flag] => flag == ConditionFlag.InCombat ? InCombat : Bound;
    }
    public sealed class Client { public bool IsPvP { get; set; } public uint TerritoryType { get; set; } = 123; }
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
