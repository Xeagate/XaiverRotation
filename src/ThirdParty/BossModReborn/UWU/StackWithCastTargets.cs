// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Excerpts from BossMod/Components/StackSpread.cs; only class visibility narrowed.
using System.Runtime.InteropServices;

namespace BossMod.Components;

// spread/stack mechanic that selects targets by casts
internal class CastStackSpread(BossModule module, uint stackAID, uint spreadAID, float stackRadius, float spreadRadius, int minStackSize = 2, int maxStackSize = int.MaxValue, int? arenaProjectionLayer = null, bool? restrictToArenaProjectionLayer = true)
    : UniformStackSpread(module, stackRadius, spreadRadius, minStackSize, maxStackSize)
{
    public int? ArenaProjectionLayer = arenaProjectionLayer;
    public bool? RestrictToArenaProjectionLayer = restrictToArenaProjectionLayer;
    public readonly uint StackAction = stackAID;
    public readonly uint SpreadAction = spreadAID;
    public int NumFinishedStacks;
    public int NumFinishedSpreads;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        var id = spell.Action.ID;
        if (id == StackAction && WorldState.Actors.Find(spell.TargetID) is Actor stackTarget)
        {
            AddStack(stackTarget, Module.CastFinishAt(spell), arenaProjectionLayer: ArenaProjectionLayer, restrictToArenaProjectionLayer: RestrictToArenaProjectionLayer);
        }
        else if (id == SpreadAction && WorldState.Actors.Find(spell.TargetID) is Actor spreadTarget)
        {
            AddSpread(spreadTarget, Module.CastFinishAt(spell), arenaProjectionLayer: ArenaProjectionLayer, restrictToArenaProjectionLayer: RestrictToArenaProjectionLayer);
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        var aid = spell.Action.ID;
        if (aid == StackAction)
        {
            var count = Stacks.Count;
            var id = spell.TargetID;
            var stacks = CollectionsMarshal.AsSpan(Stacks);
            for (var i = 0; i < count; ++i)
            {
                if (stacks[i].Target.InstanceID == id)
                {
                    ++NumFinishedStacks;
                    Stacks.RemoveAt(i);
                    return;
                }
            }
        }
        else if (aid == SpreadAction)
        {
            var count = Spreads.Count;
            var id = spell.TargetID;
            var spreads = CollectionsMarshal.AsSpan(Spreads);
            for (var i = 0; i < count; ++i)
            {
                if (spreads[i].Target.InstanceID == id)
                {
                    ++NumFinishedSpreads;
                    Spreads.RemoveAt(i);
                    return;
                }
            }
        }
    }
}

// generic 'stack with targets of specific cast' mechanic
internal class StackWithCastTargets(BossModule module, uint aid, float radius, int minStackSize = 2, int maxStackSize = int.MaxValue, int? arenaProjectionLayer = null, bool? restrictToArenaProjectionLayer = true) : CastStackSpread(module, aid, default, radius, default, minStackSize, maxStackSize, arenaProjectionLayer: arenaProjectionLayer, restrictToArenaProjectionLayer: restrictToArenaProjectionLayer);
