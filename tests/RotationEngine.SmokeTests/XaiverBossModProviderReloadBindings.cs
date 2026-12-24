using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Ipc;

namespace Dalamud.Plugin.Ipc
{
    internal interface IGate { bool HasFunction { get; } bool HasAction { get; } }
    internal interface ICallGateSubscriber<TResult> : IGate { TResult InvokeFunc(); }
    internal interface ICallGateSubscriber<T, TResult> : IGate { TResult InvokeFunc(T a); void InvokeAction(T a); }
    internal interface ICallGateSubscriber<T, U, TResult> : IGate { TResult InvokeFunc(T a, U b); }

    internal interface ICallGateSubscriber<T, U, V, TResult> : IGate { TResult InvokeFunc(T a, U b, V c); }

    internal sealed class Gate<T, U, V, TResult>(Func<T, U, V, TResult> f) : ICallGateSubscriber<T, U, V, TResult>
    {
        public bool HasFunction { get; set; }
        public bool HasAction => false;
        public TResult InvokeFunc(T a, U b, V c) => f(a, b, c);
    }

    internal sealed class Gate<TResult>(Func<TResult> f) : ICallGateSubscriber<TResult>
    {
        public bool HasFunction { get; set; } = true;
        public bool HasAction => false;
        public TResult InvokeFunc() => f();
    }

    internal sealed class Gate<T, TResult>(Func<T, TResult> f) : ICallGateSubscriber<T, TResult>
    {
        public bool HasFunction { get; set; } = true;
        public Action<T>? Action { private get; init; }
        public bool HasAction => Action != null;
        public TResult InvokeFunc(T a) => f(a);
        public void InvokeAction(T a) => Action!(a);
    }

    internal sealed class Gate<T, U, TResult>(Func<T, U, TResult> f) : ICallGateSubscriber<T, U, TResult>
    {
        public bool HasFunction { get; set; } = true;
        public bool HasAction => false;
        public TResult InvokeFunc(T a, U b) => f(a, b);
    }
}

namespace Dalamud.Plugin
{
    internal sealed record ReplayPlugin(bool IsLoaded, string InternalName, string Name);
    internal interface IDalamudPluginInterface
    {
        IEnumerable<ReplayPlugin> InstalledPlugins { get; }
        ICallGateSubscriber<R> GetIpcSubscriber<R>(string key);
        ICallGateSubscriber<T, R> GetIpcSubscriber<T, R>(string key);
        ICallGateSubscriber<T, U, R> GetIpcSubscriber<T, U, R>(string key);
        ICallGateSubscriber<T, U, V, R> GetIpcSubscriber<T, U, V, R>(string key);
    }
}

namespace Dalamud.Game.ClientState.Conditions
{
    internal enum ConditionFlag { Mounted, InFlight, InCombat, Unconscious }
}

namespace Dalamud.Game.ClientState.Objects.Types
{
    internal record struct ReplayStatus(uint StatusId, ushort Param, float RemainingTime, uint SourceId = 0);
    internal interface IBattleNpc
    {
        uint NameId { get; }
        bool IsDead => false;
        uint CurrentHp => 1;
        uint BaseId => 0;
        uint EntityId => (uint)GameObjectId;
        bool IsCasting => false;
        bool IsTargetable => true;
        byte CastActionType => 0;
        uint CastActionId => 0;
        float CurrentCastTime => 0;
        float TotalCastTime => 0;
        ReplayStatus[] StatusList => [];
        ulong GameObjectId { get; }
        Vector3 Position { get; }
        float Rotation { get; }
        float HitboxRadius { get; }
    }
}

namespace Xaiver.Dalamud
{
    // Only IPC descriptors and command receipts are observed; no native sessions or movement.
    internal sealed class XaiverVnavPositionalFallback
    {
        internal XaiverVnavPositionalFallback(global::Dalamud.Plugin.IDalamudPluginInterface _, string providerId) { }
        internal bool Active => false;
        internal string? Status => null;
        internal void Clear() { }
        internal void Tick(uint territory, ulong actorId, ulong targetId, string goal, long age, long now,
            Vector3 actor, Vector3 target, float heading, float radius, Func<Vector3, bool> safe, long headStart) =>
            throw new InvalidOperationException("Fallback should not run in this fixture.");
    }

    internal static class XaiverMeleeFacing
    {
        internal static XaiverRotation.Engine.XaiverEnemyArc Read(Plugin.ReplayActor actor, IBattleNpc target)
            => XaiverRotation.Engine.XaiverEnemyArc.Unknown;
    }

    internal static class XaiverPveTarget
    {
        internal static bool IsAttackable(IBattleNpc npc) => false;
    }

    internal static partial class Plugin
    {
        internal static List<bool> MovementCommands { get; } = [];
        internal static bool TrySetBossModNativeMovement(bool enabled, string providerId)
        {
            MovementCommands.Add(enabled);
            return true;
        }

        internal static bool VnavPositionalFallbackEnabled => false;
        internal static ReplayObjectTable ObjectTable { get; } = new();
        internal static ReplayTargetManager TargetManager { get; } = new();
        internal static ReplayCondition Condition { get; } = new();
        internal static ReplayClientState ClientState { get; } = new();
        internal sealed record ReplayActor(uint CurrentHp, ulong GameObjectId) :
            global::Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter
        {
            public ReplayStatus[] StatusList { get; set; } = [];
            public float HitboxRadius => 0.5f;
        }
        internal sealed class ReplayObjectTable : List<object> { public ReplayActor? LocalPlayer { get; set; } }
        internal static bool Transitioning, ViewingCutscene;
        internal static ReplayDuty DutyState { get; } = new();
        internal sealed class ReplayDuty
        {
            public ReplayDuty ContentFinderCondition => this;
            public uint RowId { get; set; }
        }
        internal sealed class ReplayTargetManager { public object? Target { get; set; } }
        internal sealed class ReplayCondition : HashSet<ConditionFlag> { public bool this[ConditionFlag key] => Contains(key); }
        internal sealed class ReplayClientState { public uint TerritoryType { get; set; } public bool IsLoggedIn, IsPvP; }
    }
}
