// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Original excerpt from BossMod/Modules/Stormblood/Ultimate/UWU/P1MistralSong.cs.
namespace BossMod.Stormblood.Ultimate.UWU;

// P5 suppression: each sister charges the closest player that is on the same side as one of the icon targets
sealed class P4MistralSong(BossModule module) : Components.CastCounter(module, (uint)AID.MistralSongAdds)
{
    private BitMask _targets;
    private readonly List<Actor> _sisters = module.Enemies((uint)OID.GarudaSister);
    private readonly List<(Actor source, Actor? target)> _pairs = [];

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.MistralSong)
        {
            var slot = Raid.FindSlot(targetID);
            if (slot >= 0)
            {
                _targets.Set(slot);
            }
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        var count = _pairs.Count;
        for (var i = 0; i < count; ++i)
        {
            var target = _pairs[i].target;
            if (actor.Role == Role.Tank && target != null && target.Role != Role.Tank)
            {
                hints.Add("Intercept add!");
                return;
            }
        }
        for (var i = 0; i < count; ++i)
        {
            if (_pairs[i].target == actor)
            {
                hints.Add("GTFO from add!");
                return;
            }
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var count = _pairs.Count;
        for (var i = 0; i < count; ++i)
        {
            var (p, t) = _pairs[i];
            Arena.Actor(p, Colors.Object, true);
            if (t != null)
            {
                Arena.AddLine(p.Position, t.Position, Colors.Danger);
            }
        }
    }

    public override void Update()
    {
        _pairs.Clear();
        if (_targets == default)
        {
            return;
        }

        var party = Raid.WithSlot();
        var len = party.Length;
        var halfAngle = 90f.Degrees();
        var count = _sisters.Count;
        for (var i = 0; i < count; ++i)
        {
            var sister = _sisters[i];
            var origin = sister.Position;
            Actor? closest = null;
            var minDistSq = float.MaxValue;
            for (var j = 0; j < len; ++j)
            {
                var candidate = party[j].Item2;
                var off = candidate.Position - origin;
                var distSq = off.LengthSq();
                if (distSq > 1600f || distSq >= minDistSq)
                {
                    continue;
                }
                // candidate has to be within 90 degrees of the direction towards one of the icon targets
                for (var k = 0; k < len; ++k)
                {
                    if (_targets[party[k].Item1] && candidate.Position.InCone(origin, sister.DirectionTo(party[k].Item2), halfAngle))
                    {
                        closest = candidate;
                        minDistSq = distSq;
                        break;
                    }
                }
            }
            _pairs.Add((sister, closest));
        }
    }
}
