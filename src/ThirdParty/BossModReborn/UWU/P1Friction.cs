// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Unchanged class from BossMod/Modules/Stormblood/Ultimate/UWU/P1Plumes.cs.
namespace BossMod.Stormblood.Ultimate.UWU;

// friction stacks should be taken next to the spiny shield bubble, so that party can step in afterwards
sealed class P1Friction(BossModule module) : Components.StackWithCastTargets(module, (uint)AID.Friction, 5f, 8)
{
    private readonly List<Actor> _bubbles = module.Enemies((uint)OID.SpinyShield);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (_bubbles.Count == 0)
        {
            return;
        }

        var bubble = _bubbles[0].Position;
        var target = bubble + (Arena.Center - bubble).Normalized() * 6f;

        hints.AddForbiddenZone(new SDInvertedCircle(target, 5f), DateTime.MaxValue);

        if (IsStackTarget(actor))
        {
            hints.AddForbiddenZone(new SDInvertedCircle(target, 2f), Stacks[0].Activation);
        }
        else
        {
            base.AddAIHints(slot, actor, assignment, hints);
        }
    }
}
