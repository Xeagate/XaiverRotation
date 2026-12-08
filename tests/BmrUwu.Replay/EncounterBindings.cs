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
        public Vector2 PosRot => Position;
        public ReplayClass Class { get; init; }
        public ActorCastInfo? CastInfo { get; set; }
        public HashSet<uint> Statuses { get; } = [];
        public Dictionary<uint, byte> StatusExtras { get; } = [];
        public ReplayStatus? FindStatus(uint id, DateTime? _ = null) => Statuses.Contains(id) || StatusExtras.ContainsKey(id)
            ? new ReplayStatus(StatusExtras.GetValueOrDefault(id)) : null;
        public ActorTetherInfo Tether { get; set; }
        public bool IsTargetable { get; set; }
        public byte EventState { get; set; }
        public float PendingHPRatio { get; set; } = 1f;
    }

    internal readonly record struct ReplayStatus(byte Extra);
    internal readonly record struct ActorStatus(uint ID, byte Extra);
    internal readonly record struct ActorTetherInfo(uint ID, ulong Target = 0);
    internal readonly record struct ActionID(uint ID);
    internal readonly record struct ActorCastInfo(ActionID Action, DateTime FinishAt, Vector2 LocXZ = default,
        float Rotation = default, Vector3 Location = default, ulong TargetID = default, double NPCRemainingTime = default);
    internal readonly record struct ActorCastEvent(ActionID Action);
    internal sealed class ReplayClock
    {
        public DateTime Now { get; set; }
        public DateTime CurrentTime => Now;
        public ReplayActorLookup Actors { get; } = new();
        public ReplayRaid Party { get; } = new();
        public DateTime FutureTime(double seconds) => Now.AddSeconds(seconds);
    }

    internal sealed class ReplayActorLookup
    {
        public Dictionary<ulong, Actor> ByInstance { get; } = [];
        public Actor? Find(ulong id) => ByInstance.GetValueOrDefault(id);
    }

    internal abstract class BossComponent(BossModule module)
    {
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        protected ReplayArena Arena => Module.Arena;
        protected ReplayRaid Raid => Module.Raid;
        public virtual void Update() { }
        public virtual void OnCastStarted(Actor caster, ActorCastInfo spell) { }
        public virtual void OnCastFinished(Actor caster, ActorCastInfo spell) { }
        public virtual void OnEventCast(Actor caster, ActorCastEvent spell) { }
        public virtual void OnStatusGain(Actor actor, ref ActorStatus status) { }
        public virtual void AddHints(int slot, Actor actor, TextHints hints) { }
        public virtual void DrawArenaBackground(int slot, Actor actor) { }
        public virtual void OnActorCreated(Actor actor) { }
        public virtual void OnActorDestroyed(Actor actor) { }
        public virtual void DrawArenaForeground(int slot, Actor actor) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
    }

    internal sealed class BossModule(ReplayClock clock)
    {
        public ReplayClock WorldState { get; } = clock;
        public DateTime CastFinishAt(ActorCastInfo spell) => spell.FinishAt;
        public DateTime CastFinishAt(ActorCastInfo? spell) => spell?.FinishAt ?? WorldState.Now;
        private readonly List<Actor> observedEnemies = [];
        private readonly Dictionary<uint, List<Actor>> enemiesByOid = [];
        public List<Actor> Enemies(uint oid)
        {
            if (!enemiesByOid.TryGetValue(oid, out var matching))
                enemiesByOid[oid] = matching = observedEnemies.Where(a => a.OID == oid).ToList();
            return matching;
        }
        public void ObserveEnemy(params Actor[] actors)
        {
            foreach (var actor in actors)
            {
                observedEnemies.Add(actor);
                if (enemiesByOid.TryGetValue(actor.OID, out var matching)) matching.Add(actor);
            }
        }
        public void ForgetEnemy(Actor actor)
        {
            observedEnemies.Remove(actor);
            if (enemiesByOid.TryGetValue(actor.OID, out var matching)) matching.Remove(actor);
        }
        public ReplayRaid Raid => WorldState.Party;
        public Actor PrimaryActor { get; init; } = new(0, Vector2.Zero);
        public ReplayArena Arena { get; } = new();
    }

    // Fixture provides the already validated party cohort; production participation rules are not inferred here.
    internal sealed class ReplayRaid
    {
        public Actor[] Party { get; set; } = [];
        public Actor[] WithoutSlot(bool _ = false, bool __ = false, bool ___ = false) => Party;
        public (int Slot, Actor Actor)[] Slots { get; set; } = [];
        public Actor? this[int slot]
        {
            get
            {
                foreach (var (n, actor) in Slots)
                    if (slot == n) return actor;
                return null;
            }
        }
        public int FindSlot(ulong instanceId)
        {
            if (instanceId == 0) return -1;
            foreach (var (slot, actor) in Slots)
                if (actor.InstanceID == instanceId) return slot;
            return -1;
        }
        public (int Slot, Actor Actor)[] WithSlot(bool _ = false, bool __ = false, bool ___ = false) => Slots;
    }

    // Shape distance is captured, not used for navigation by the harness.
    internal readonly record struct ReplayShapeDistance(AOEShape Shape, Vector2 Origin, float Rotation);
    internal abstract record AOEShape
    {
        public ReplayShapeDistance Distance(Vector2 origin, float rotation) => new(this, origin, rotation);
    }
    internal sealed record AOEShapeCircle(float Radius) : AOEShape;
    internal sealed record AOEShapeRect(float LengthFront, float HalfWidth) : AOEShape;
    internal sealed record AOEShapeDonut(float InnerRadius, float OuterRadius) : AOEShape;
    internal record struct AOEInstance(AOEShape Shape, Vector2 Origin, float Rotation, DateTime Activation = default)
    {
        public AOEInstance(AOEShape shape, Vector2 origin, float rotation, DateTime activation,
            ulong actorID, ReplayShapeDistance shapeDistance, int? arenaProjectionLayer, bool? restrictToArenaProjectionLayer)
            : this(shape, origin, rotation, activation)
        {
            ActorID = actorID;
            ShapeDistance = shapeDistance;
            ArenaProjectionLayer = arenaProjectionLayer;
            RestrictToArenaProjectionLayer = restrictToArenaProjectionLayer;
        }
        public uint Color { get; set; }
        public bool Risky { get; set; } = true;
        public ulong ActorID { get; }
        public ReplayShapeDistance? ShapeDistance { get; }
        public int? ArenaProjectionLayer { get; }
        public bool? RestrictToArenaProjectionLayer { get; }
        public bool Check(Vector2 position) => Shape is AOEShapeCone cone
            ? Vector2.DistanceSquared(position, Origin) <= cone.Radius * cone.Radius &&
                position.InCone(Origin, new(MathF.Sin(Rotation), MathF.Cos(Rotation)), cone.HalfAngle)
            : throw new NotSupportedException("Only a cone predicate is needed for this replay.");
    }
    internal readonly record struct SDInvertedCircle(Vector2 Center, float Radius);
    internal sealed class AIHints
    {
        public List<(int Slot, Actor Actor, int ActiveStacks)> BaseStackHintCalls { get; } = [];
        public List<(SDInvertedCircle Zone, DateTime Activation)> Zones { get; } = [];
        public void AddForbiddenZone(SDInvertedCircle zone, DateTime activation) => Zones.Add((zone, activation));
        public List<(object Zone, DateTime Activation)> ShapeDescriptors { get; } = [];
        public void AddForbiddenZone(SDPrecisePosition zone, DateTime activation = default) => ShapeDescriptors.Add((zone, activation));
        public void AddForbiddenZone(SDRect zone, DateTime activation) => ShapeDescriptors.Add((zone, activation));
        public void AddForbiddenZone(SDInvertedRect zone, DateTime activation) => ShapeDescriptors.Add((zone, activation));
        public void AddForbiddenZone(SDCircle zone, DateTime activation = default) => ShapeDescriptors.Add((zone, activation));
        public void AddForbiddenZone(SDCone zone, DateTime activation) => ShapeDescriptors.Add((zone, activation));
        public List<ReplayProximityGoal> GoalZones { get; } = [];
        public static ReplayProximityGoal GoalProximity(Vector2 spot, float radius, float weight) =>
            new(spot, radius, weight);
        public sealed class Enemy
        {
            public const int PriorityForbidden = -4;
            public int Priority { get; set; }
            public bool ForbidDOTs { get; set; }
            public Vector2 DesiredPosition { get; set; }
        }
        public Dictionary<Actor, Enemy> ObservedEnemies { get; } = [];
        public Enemy? FindEnemy(Actor actor) => ObservedEnemies.GetValueOrDefault(actor);
        public enum PredictedDamageType { Tankbuster, Raidwide }
        public List<(uint Slots, DateTime Activation, PredictedDamageType Type)> Damage { get; } = [];
        public void AddPredictedDamage(BitMask slots, DateTime activation, PredictedDamageType type = PredictedDamageType.Raidwide) =>
            Damage.Add((slots.Raw, activation, type));
    }
    internal enum ReplayClass { None, Damage, Support }
    internal static class ReplayClassExtensions
    {
        public static bool IsDD(this ReplayClass actorClass) => actorClass == ReplayClass.Damage;
    }
    internal sealed class PartyRolesConfig
    {
        public enum Assignment { Unassigned, MT, OT, R2 }
        public Assignment[] Resolved { get; set; } = new Assignment[8];
        public Assignment[] AssignmentsPerSlot(ReplayRaid party) => Resolved;
    }
}

namespace BossMod.Components
{
    internal abstract class GenericAOEs(BossModule module, uint watchedAction = 0)
    {
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        protected ReplayRaid Raid => Module.Raid;
        protected ReplayArena Arena => Module.Arena;
        protected uint WatchedAction { get; } = watchedAction;
        // Replay binding for the pinned base class's closest floor helper.
        protected static int IndexOfClosestLayer(ReadOnlySpan<float> values, float y)
        {
            var bestIndex = 0;
            for (int i = 1; i < values.Length; ++i)
                if (Math.Abs(values[i] - y) < Math.Abs(values[bestIndex] - y)) bestIndex = i;
            return bestIndex;
        }
        public bool KeepOnPhaseChange { get; protected set; }
        public int NumCasts { get; protected set; }
        public abstract ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor);
        public virtual void OnCastStarted(Actor caster, ActorCastInfo spell) { }
        public virtual void OnCastFinished(Actor caster, ActorCastInfo spell) { }
        public virtual void OnEventCast(Actor caster, ActorCastEvent spell) { }
        public virtual void OnActorEAnim(Actor actor, uint state) { }
        public virtual void OnActorPlayActionTimelineEvent(Actor actor, ushort id) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
        {
            foreach (var aoe in ActiveAOEs(slot, actor))
                if (aoe.Risky && aoe.ArenaProjectionLayer is null)
                    hints.ShapeDescriptors.Add((aoe.ShapeDistance ?? aoe.Shape.Distance(aoe.Origin, aoe.Rotation), aoe.Activation));
        }
    }
}
