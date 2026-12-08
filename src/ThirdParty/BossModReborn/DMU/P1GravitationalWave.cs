// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
using System.Runtime.InteropServices;

namespace BossMod.Dawntrail.Ultimate.DMU;

sealed class GravitationalWave(BossModule module) : Components.GenericAOEs(module)
{
    private readonly AOEShapeRect shape = new(40.0f, 20.0f);
    public readonly List<AOEInstance> aoes = [];
    public bool Risky = false;
    public enum Sides { NONE, LEFT, RIGHT }
    public Sides side = Sides.NONE;

    public override void OnActorEAnim(Actor actor, uint state)
    {
        if (state == (uint)Animations.PulseOrbStart)
        {
            aoes.Add(new(shape, Arena.Center.Quantized(), (actor.OID == (uint)OID.YellowOrb ? 1f : -1f) * 90.Degrees()));

            if (actor.OID == (uint)OID.YellowOrb)
            {
                side = Sides.LEFT;
                return;
            }

            if (actor.OID == (uint)OID.PurpleOrb)
            {
                side = Sides.RIGHT;
            }
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        if (spell.Action.ID is (uint)AID.GravitationalWave or (uint)AID.IntemperateWill)
        {
            if (aoes.Count > 0)
            {
                NumCasts++;
                aoes.RemoveAt(0);
            }
        }
    }

    public override ReadOnlySpan<AOEInstance> ActiveAOEs(int slot, Actor actor)
    {
        var count = aoes.Count;
        if (count == 0)
        {
            return [];
        }

        var incomingAOEs = CollectionsMarshal.AsSpan(aoes);
        for (var i = 0; i < count; i++)
        {
            ref var aoe = ref incomingAOEs[i];
            aoe.Risky = Risky;
        }

        return incomingAOEs;
    }
}
