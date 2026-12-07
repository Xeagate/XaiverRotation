global using WPos = System.Numerics.Vector2;
using System.Numerics;

namespace BossMod
{
    // Offline values needed by the borrowed encounter component, not a mock plugin host.
    // Replays keep one Actor object per observed entity for the lifetime of a pull.
    internal sealed class Actor(uint oid, Vector2 position)
    {
        public uint OID { get; } = oid;
        public ulong InstanceID { get; init; }
        public ulong TargetID { get; set; }
        public Role Role { get; init; }
        public Vector2 Position { get; set; } = position;
        public float Rotation { get; set; }
        public ActorCastInfo? CastInfo { get; set; }
        public HashSet<uint> Statuses { get; } = [];
        public uint? FindStatus(uint id) => Statuses.Contains(id) ? id : null;
    }

    internal readonly record struct ActionID(uint ID);
    internal readonly record struct ActorCastInfo(ActionID Action, DateTime FinishAt, Vector2 LocXZ = default);
    internal readonly record struct ActorCastEvent(ActionID Action);
    internal sealed class ReplayClock
    {
        public DateTime Now { get; set; }
        public DateTime FutureTime(double seconds) => Now.AddSeconds(seconds);
    }

    internal sealed class BossModule(ReplayClock clock)
    {
        public ReplayClock WorldState { get; } = clock;
        public DateTime CastFinishAt(ActorCastInfo spell) => spell.FinishAt;
        public List<Actor> ObservedEnemies { get; } = [];
        public List<Actor> Enemies(uint oid) => ObservedEnemies.Where(a => a.OID == oid).ToList();
        public ReplayRaid Raid { get; } = new();
        public Actor PrimaryActor { get; init; } = new(0, Vector2.Zero);
        public ReplayArena Arena { get; } = new();
    }

    // Fixture provides the already validated party cohort; production participation rules are not inferred here.
    internal sealed class ReplayRaid
    {
        public Actor[] Party { get; set; } = [];
        public Actor[] WithoutSlot(bool _, bool __, bool ___) => Party;
        public (int Slot, Actor Actor)[] Slots { get; set; } = [];
        public (int Slot, Actor Actor)[] WithSlot(bool _, bool __, bool ___) => Slots;
    }

    internal abstract record AOEShape;
    internal sealed record AOEShapeCircle(float Radius) : AOEShape;
    internal sealed record AOEShapeDonut(float InnerRadius, float OuterRadius) : AOEShape;
    internal readonly record struct AOEInstance(AOEShape Shape, Vector2 Origin, float Rotation, DateTime Activation);
    internal readonly record struct SDInvertedCircle(Vector2 Center, float Radius);
    internal sealed class AIHints
    {
        public List<(SDInvertedCircle Zone, DateTime Activation)> Zones { get; } = [];
        public void AddForbiddenZone(SDInvertedCircle zone, DateTime activation) => Zones.Add((zone, activation));
        public List<(object Zone, DateTime Activation)> ShapeDescriptors { get; } = [];
        public void AddForbiddenZone(SDPrecisePosition zone, DateTime activation) => ShapeDescriptors.Add((zone, activation));
        public void AddForbiddenZone(SDRect zone, DateTime activation) => ShapeDescriptors.Add((zone, activation));
    }
    internal static class PartyRolesConfig { public enum Assignment { Unassigned } }
}

namespace BossMod.Components
{
    internal abstract class GenericAOEs(BossModule module, uint watchedAction = 0)
    {
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        protected ReplayRaid Raid => Module.Raid;
        protected uint WatchedAction { get; } = watchedAction;
        public bool KeepOnPhaseChange { get; protected set; }
        public int NumCasts { get; protected set; }
        public abstract ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor);
        public virtual void OnCastStarted(Actor caster, ActorCastInfo spell) { }
        public virtual void OnCastFinished(Actor caster, ActorCastInfo spell) { }
        public virtual void OnEventCast(Actor caster, ActorCastEvent spell) { }
        public virtual void OnActorPlayActionTimelineEvent(Actor actor, ushort id) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
    }
}
