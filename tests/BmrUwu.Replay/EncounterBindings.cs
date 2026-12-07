using System.Numerics;

namespace BossMod
{
    // Offline values needed by the borrowed encounter component, not a mock plugin host.
    // Replays keep one Actor object per observed entity for the lifetime of a pull.
    internal sealed class Actor(uint oid, Vector2 position)
    {
        public uint OID { get; } = oid;
        public Vector2 Position { get; set; } = position;
        public float Rotation { get; set; }
        public HashSet<uint> Statuses { get; } = [];
        public uint? FindStatus(uint id) => Statuses.Contains(id) ? id : null;
    }

    internal readonly record struct ActionID(uint ID);
    internal readonly record struct ActorCastInfo(ActionID Action, DateTime FinishAt);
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
    }
    internal static class PartyRolesConfig { public enum Assignment { Unassigned } }
}

namespace BossMod.Components
{
    internal abstract class GenericAOEs(BossModule module)
    {
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        public int NumCasts { get; protected set; }
        public abstract ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor);
        public virtual void OnCastStarted(Actor caster, ActorCastInfo spell) { }
        public virtual void OnEventCast(Actor caster, ActorCastEvent spell) { }
        public virtual void OnActorPlayActionTimelineEvent(Actor actor, ushort id) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
    }
}
