// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Excerpt from BossMod/Components/GenericAOEs.cs; only visibility narrowed for the isolated host.
using System.Runtime.InteropServices;

namespace BossMod.Components;

// For simple AOEs, formerly known as SelfTargetedAOEs and LocationTargetedAOEs, that happens at the end of the cast
internal class SimpleAOEs(BossModule module, uint aid, AOEShape shape, int maxCasts = int.MaxValue, double riskyWithSecondsLeft = default, float[]? arenaProjectionLayers = null, bool? restrictToArenaProjectionLayer = true, int? arenaProjectionLayer = null) : GenericAOEs(module, aid)
{
    public SimpleAOEs(BossModule module, uint aid, float radius, int maxCasts = int.MaxValue, double riskyWithSecondsLeft = default, float[]? arenaProjectionLayers = null, bool? restrictToArenaProjectionLayer = true, int? arenaProjectionLayer = null)
        : this(module, aid, new AOEShapeCircle(radius), maxCasts, riskyWithSecondsLeft, arenaProjectionLayers, restrictToArenaProjectionLayer, arenaProjectionLayer) { }
    public readonly AOEShape Shape = shape;
    public int MaxCasts = maxCasts; // used for staggered aoes, when showing all active would be pointless
    public uint Color; // can be customized if needed
    public bool Risky = true; // can be customized if needed
    public int? MaxDangerColor;
    public int? MaxRisky; // set a maximum amount of AOEs that are considered risky
    public readonly double RiskyWithSecondsLeft = riskyWithSecondsLeft; // can be used to delay risky status of AOEs, so AI waits longer to dodge, if 0 it will just use the bool Risky
    public float[]? ArenaProjectionLayers = arenaProjectionLayers; // y value of each layer
    public int? ArenaProjectionLayer = arenaProjectionLayer; // explicit ID takes precedence over height-based selection
    public bool? RestrictToArenaProjectionLayer = restrictToArenaProjectionLayer;

    public readonly List<AOEInstance> Casters = [];

    protected int? ResolveArenaProjectionLayer(float y)
        => !RestrictToArenaProjectionLayer.HasValue ? null : ArenaProjectionLayer
            ?? (ArenaProjectionLayers is { Length: > 0 } layers ? IndexOfClosestLayer(layers, y) : null);

    public ReadOnlySpan<AOEInstance> ActiveCasters
    {
        get
        {
            var count = Casters.Count;
            var max = count > MaxCasts ? MaxCasts : count;
            return CollectionsMarshal.AsSpan(Casters)[..max];
        }
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = Casters.Count;
        if (count == 0)
        {
            return [];
        }

        var time = WorldState.CurrentTime;
        var max = count > MaxCasts ? MaxCasts : count;
        var hasMaxDangerColor = count > MaxDangerColor;

        var aoes = CollectionsMarshal.AsSpan(Casters);
        for (var i = 0; i < max; ++i)
        {
            ref var aoe = ref aoes[i];
            var color = (hasMaxDangerColor && i < MaxDangerColor) ? Colors.Danger : Color;
            var risky = Risky && (MaxRisky == null || i < MaxRisky);

            if (RiskyWithSecondsLeft != default)
            {
                risky &= aoe.Activation.AddSeconds(-RiskyWithSecondsLeft) <= time;
            }
            aoe.Color = color;
            aoe.Risky = risky;
        }
        return aoes[..max];
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            var origin = spell.LocXZ;
            var rotation = spell.Rotation;
            var layer = ResolveArenaProjectionLayer(spell.Location.Y);
            Casters.Add(new(Shape, origin, rotation, Module.CastFinishAt(spell), actorID: caster.InstanceID, shapeDistance: Shape.Distance(origin, rotation),
                arenaProjectionLayer: layer, restrictToArenaProjectionLayer: RestrictToArenaProjectionLayer));
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            var count = Casters.Count;
            var id = caster.InstanceID;
            var aoes = CollectionsMarshal.AsSpan(Casters);
            for (var i = 0; i < count; ++i)
            {
                if (aoes[i].ActorID == id)
                {
                    Casters.RemoveAt(i);
                    return;
                }
            }
        }
    }
}
