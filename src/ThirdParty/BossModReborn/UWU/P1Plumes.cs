// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Unchanged class from BossMod/Modules/Stormblood/Ultimate/UWU/P1Plumes.cs.
namespace BossMod.Stormblood.Ultimate.UWU;

// satin plumes apply raidwide sleep after about 21 seconds
sealed class P1Plumes(BossModule module) : BossComponent(module)
{
    private readonly List<(Actor plume, DateTime spawn)> _plumes = [];

    public bool Active
    {
        get
        {
            var count = _plumes.Count;
            for (var i = 0; i < count; ++i)
            {
                var p = _plumes[i].plume;
                if (p.IsTargetable || p.OID == (uint)OID.RazorPlume)
                {
                    return true;
                }
            }
            return false;
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var count = _plumes.Count;
        for (var i = 0; i < count; ++i)
        {
            Arena.Actor(_plumes[i].plume);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        // main tank just keeps garuda
        if (Module.PrimaryActor.TargetID == actor.InstanceID)
        {
            return;
        }

        var dest = Module.PrimaryActor.Position + new WDir(default, 3f);
        var count = _plumes.Count;
        for (var i = 0; i < count; ++i)
        {
            var (plume, spawn) = _plumes[i];
            if (hints.FindEnemy(plume) is not { } enemy)
            {
                continue;
            }

            enemy.ForbidDOTs = true;
            enemy.DesiredPosition = dest;

            switch (plume.OID)
            {
                case (uint)OID.SpinyPlume:
                    // spiny plume should only be killed by someone who can take the thermal low cleanse; untethered plume is OT's job
                    if (plume.Tether.ID == 0u)
                    {
                        if (assignment != PartyRolesConfig.Assignment.OT)
                        {
                            enemy.Priority = AIHints.Enemy.PriorityForbidden;
                        }
                    }
                    else
                    {
                        enemy.Priority = 0;
                    }

                    if (plume.PendingHPRatio < 0.15f)
                    {
                        var stacks = WorldState.Actors.Find(plume.TargetID)?.FindStatus((uint)SID.ThermalLow, DateTime.MaxValue)?.Extra ?? 0;
                        enemy.Priority = stacks == 2 ? 1 : AIHints.Enemy.PriorityForbidden;
                    }
                    break;
                case (uint)OID.SatinPlume:
                    // prioritize when it is about to cast sleep
                    enemy.Priority = spawn.AddSeconds(20.7d) < WorldState.FutureTime(5d) ? 1 : 0;
                    break;
            }
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID is (uint)OID.SpinyPlume or (uint)OID.SatinPlume or (uint)OID.RazorPlume)
        {
            _plumes.Add((actor, WorldState.CurrentTime));
        }
    }

    public override void OnActorDestroyed(Actor actor)
    {
        var count = _plumes.Count;
        for (var i = 0; i < count; ++i)
        {
            if (_plumes[i].plume == actor)
            {
                _plumes.RemoveAt(i);
                return;
            }
        }
    }
}
