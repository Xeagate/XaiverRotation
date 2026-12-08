using System.Numerics;

namespace BossMod
{
    // Offline-only stand-ins: store outputs without rendering, simulating damage or controlling movement.
    internal readonly record struct SDInvertedRect(Vector2 Origin, Vector2 Direction, float Front, float Back, float HalfWidth);
    internal readonly record struct SDCircle(Vector2 Center, float Radius);
    internal static class Colors { internal const uint Object = 1, Danger = 2, Safe = 3, AOE = 4; }
    internal enum PlayerPriority { Irrelevant, Interesting, Normal, Danger }
    internal sealed class TextHints { public List<string> Items { get; } = []; public void Add(string text) => Items.Add(text); }
    internal sealed class GlobalHints { public List<string> Items { get; } = []; public void Add(string text) => Items.Add(text); }
    internal struct BitMask(uint raw)
    {
        public uint Raw { get; private set; } = raw;
        public bool this[int slot]
        {
            get => slot is >= 0 and < 32 && (Raw & (1u << slot)) != 0;
            set { if (value) Set(slot); else Clear(slot); }
        }
        public static bool operator ==(BitMask lhs, BitMask rhs) => lhs.Raw == rhs.Raw;
        public static bool operator !=(BitMask lhs, BitMask rhs) => !(lhs == rhs);
        public override bool Equals(object? obj) => obj is BitMask mask && this == mask;
        public override int GetHashCode() => Raw.GetHashCode();
        public void Clear(int slot)
        {
            if (slot is >= 0 and < 32) Raw &= ~(1u << slot);
        }
        public void Reset() => Raw = 0;
        public int NumSetBits() => BitOperations.PopCount(Raw);
        public void Set(int slot)
        {
            if (slot is >= 0 and < 32) Raw |= 1u << slot;
        }
    }
    internal static class Service { public static ReplayConfiguration Config { get; } = new(); }
    internal sealed class ReplayConfiguration
    {
        public Stormblood.Ultimate.UWU.UWUConfig Mistral { get; } = new();
        public PartyRolesConfig Roles { get; } = new();
        public Dawntrail.Ultimate.DMU.DMUConfig Dmu { get; } = new();
        public T Get<T>() where T : class => (Mistral as T) ?? (Roles as T) ?? (Dmu as T) ?? throw new NotSupportedException(typeof(T).Name);
    }
    internal static class SisterGeometry
    {
        internal readonly record struct Degrees(float Deg);
        public static float LengthSq(this Vector2 pos) => pos.LengthSquared();
        public static Degrees ToAngle(this Vector2 pos) => new(MathF.Atan2(pos.X, pos.Y) * (180 / MathF.PI));
        public static Vector2 Normalized(this Vector2 pos) => pos == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(pos);
        public static bool InCircle(this Vector2 pos, Vector2 origin, float radius) => Vector2.DistanceSquared(pos, origin) <= radius * radius;
        public static Actor? ClosestTo(this IEnumerable<Actor> party, Vector2 origin) =>
            party.MinBy(a => Vector2.DistanceSquared(a.Position, origin));
    }
}

namespace BossMod.Stormblood.Ultimate.UWU
{
    // Only settings read by the ported component, with the pinned defaults.
    // The harness injects resolved group/slot pairs from its fixture, not the upstream config UI.
    internal sealed class ReplayFrictionGroups
    {
        public List<(int Slot, int Group)> Assignments { get; } = [];
        public List<(int Slot, int Group)> Resolve(ReplayRaid raid) => Assignments;
    }

    internal sealed class UWUConfig
    {
        public enum MistralSong2Strategy { NA, Outrange }
        public ReplayFrictionGroups P1Friction { get; } = new();
        public bool P1FastAwaken { get; set; }
        public PartyRolesConfig.Assignment P1MesohighEast { get; set; } = PartyRolesConfig.Assignment.R2;
        public bool P1MistralSongFixedLocation = true;
        public MistralSong2Strategy P1MistralSong2 = MistralSong2Strategy.NA;
    }
}

namespace BossMod.Components
{
    internal abstract class CastCounter(BossModule module, uint watchedAction)
    {
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        protected ReplayRaid Raid => Module.Raid;
        protected ReplayArena Arena => Module.Arena;
        public uint WatchedAction { get; } = watchedAction;
        public int NumCasts { get; protected set; }
        public virtual void OnCastStarted(Actor caster, ActorCastInfo spell) { }
        public virtual void OnCastFinished(Actor caster, ActorCastInfo spell) { }
        public virtual void OnEventCast(Actor caster, ActorCastEvent spell)
        {
            if (spell.Action.ID == WatchedAction) ++NumCasts;
        }
        public virtual void AddGlobalHints(Actor actor, GlobalHints hints) { }
        // This fixture only represents a single-floor arena. Reject any authored floor instead of simulating it.
        protected static bool ArenaProjectionLayerApplies(Actor actor, int? layer, bool? restrict) =>
            layer is null ? true : throw new NotSupportedException("Projection layers are not represented in the replay.");
        protected static bool ArenaProjectionLayerParticipantApplies(Actor actor, int? layer, bool? restrict) =>
            ArenaProjectionLayerApplies(actor, layer, restrict);
        public virtual void Update() { }
        public virtual void OnTethered(Actor source, in ActorTetherInfo tether) { }
        public virtual void OnUntethered(Actor source, in ActorTetherInfo tether) { }
        public virtual void OnEventIcon(Actor actor, uint iconID, ulong targetID) { }
        public virtual void AddHints(int slot, Actor actor, TextHints hints) { }
        public virtual PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor) => PlayerPriority.Irrelevant;
        public virtual void DrawArenaForeground(int pcSlot, Actor pc) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
    }
}
