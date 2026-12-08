global using WDir = System.Numerics.Vector2;
using System.Numerics;

namespace BossMod
{
    internal enum Role { None, Tank, Healer, Melee, Ranged }
    internal sealed class ReplayArena
    {
        public ReplayArenaBounds Bounds { get; } = new();
        public Vector2 Center { get; init; } = new(100, 100);
        public List<(Vector2 From, Vector2 To, uint Color)> Lines { get; } = [];
        public List<(Vector2 Center, float Radius, uint Color)> Circles { get; } = [];
        public List<(Vector2 Center, float Radius, uint Color)> FilledZones { get; } = [];
        public List<(Vector2 Center, float Radius, uint Color, float Thickness)> CustomOutlines { get; } = [];
        public List<Actor> MarkedActors { get; } = [];
        public void Actor(Actor a) => MarkedActors.Add(a);
        public void Actor(Actor a, uint color, bool emphasize) => MarkedActors.Add(a);
        public void AddLine(Vector2 from, Vector2 to, uint color) => Lines.Add((from, to, color));
        public void AddCircleUnfilled(Vector2 center, float radius, uint color) => Circles.Add((center, radius, color));
        public void AddCircleUnfilled(Vector2 center, float radius, uint color, float thickness) =>
            CustomOutlines.Add((center, radius, color, thickness));
        public void ZoneCircle(Vector2 center, float radius, uint color) => FilledZones.Add((center, radius, color));
    }
    internal sealed record ReplayArenaBounds(float MapResolution = 0.5f);
    // Retain emitted descriptors for assertions only. No navigation, collision or distance-field evaluation.
    internal sealed record SDPrecisePosition(Vector2 Center, WDir Direction, float Resolution, Vector2 ActorPosition, float Tolerance);
    internal sealed record SDRect(Vector2 Origin, WDir Direction, float Front, float Back, float HalfWidth);
}

namespace BossMod.Components
{
    // Minimal storage/signatures for this excerpt; do not emulate GenericWildCharge's live lifecycle.
    internal abstract class GenericWildCharge(BossModule module, float halfWidth, uint watchedAction, float length)
    {
        protected enum PlayerRole { None, TargetNotFirst, Share, Avoid }
        protected readonly PlayerRole[] PlayerRoles = new PlayerRole[8];
        protected BossModule Module { get; } = module;
        protected ReplayClock WorldState => Module.WorldState;
        protected ReplayRaid Raid => Module.Raid;
        protected ReplayArena Arena => Module.Arena;
        protected Actor? Source { get; set; }
        protected DateTime Activation { get; set; }
        public (float HalfWidth, uint WatchedAction, float Length) ConstructorInputs { get; } =
            (halfWidth, watchedAction, length);
        public virtual void OnEventIcon(Actor actor, uint iconID, ulong targetID) { }
        public virtual void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) { }
    }
}
