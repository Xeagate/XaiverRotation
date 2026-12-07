using System.Numerics;
using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

internal static class PlumesReplay
{
    public static void Run(Action<bool, string> check)
    {
        var initial = DateTime.UnixEpoch.AddMinutes(3);
        var clock = new ReplayClock { Now = initial };
        var main = new Actor(0, new(100, 98)) { InstanceID = 800, Role = Role.Tank };
        var off = new Actor(0, new(100, 101)) { InstanceID = 801, Role = Role.Tank };
        var dps = new Actor(0, new(101, 101)) { InstanceID = 802, Role = Role.Melee };
        var boss = new Actor((uint)OID.Garuda, new(100, 100)) { TargetID = main.InstanceID };
        var host = new BossModule(clock) { PrimaryActor = boss };
        host.WorldState.Actors.ByInstance[off.InstanceID] = off;
        var original = new P1Plumes(host);
        var spiny = new Actor((uint)OID.SpinyPlume, new(100, 99)) { TargetID = off.InstanceID };
        var satin = new Actor((uint)OID.SatinPlume, new(99, 100));
        var razor = new Actor((uint)OID.RazorPlume, new(101, 100));
        AIHints Hints(Actor actor, PartyRolesConfig.Assignment assignment)
        {
            var result = new AIHints();
            foreach (var plume in new[] { spiny, satin, razor })
                result.ObservedEnemies[plume] = new AIHints.Enemy();
            original.AddAIHints(0, actor, assignment, result);
            return result;
        }

        original.OnActorCreated(boss);
        original.OnActorCreated(spiny);
        original.OnActorCreated(satin);
        check(!original.Active, "Untargetable Spiny/Satin and unrelated actors don't mark the plumes active.");
        original.OnActorCreated(razor);
        original.DrawArenaForeground(0, off);
        check(original.Active && host.Arena.MarkedActors.SequenceEqual([spiny, satin, razor]),
            "Untargetable Razor activates the original tracker; only plume actors draw.");
        var mt = Hints(main, PartyRolesConfig.Assignment.MT);
        check(mt.ObservedEnemies.Values.All(e => !e.ForbidDOTs), "Garuda's current target doesn't receive add priorities.");
        var ordinary = Hints(dps, PartyRolesConfig.Assignment.Unassigned);
        var offTank = Hints(off, PartyRolesConfig.Assignment.OT);
        check(ordinary.ObservedEnemies.Values.All(e => e.ForbidDOTs && e.DesiredPosition == new Vector2(100, 103)) &&
            ordinary.ObservedEnemies[spiny].Priority == AIHints.Enemy.PriorityForbidden &&
            offTank.ObservedEnemies[spiny].Priority == 0,
            "Untethered Spiny is assigned to the off-tank and plume hints prohibit damage-over-time effects.");
        spiny.Tether = new(17);
        spiny.PendingHPRatio = .15f;
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[spiny].Priority == 0,
            "A tethered plume at exactly fifteen percent is not forbidden.");
        spiny.PendingHPRatio = .149f;
        off.StatusExtras[(uint)SID.ThermalLow] = 1;
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[spiny].Priority == AIHints.Enemy.PriorityForbidden,
            "Below fifteen percent, one Thermal Low stack is not enough.");
        off.StatusExtras[(uint)SID.ThermalLow] = 2;
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[spiny].Priority == 1,
            "Below fifteen percent with a confirmed two-stack target, the original priority changes.");
        spiny.TargetID = 9999;
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[spiny].Priority == AIHints.Enemy.PriorityForbidden,
            "An unavailable Spiny target must not be treated as eligible.");
        clock.Now = initial.AddSeconds(15.7);
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[satin].Priority == 0,
            "The Satin priority doesn't rise before the strict five-second boundary.");
        clock.Now = initial.AddSeconds(15.71);
        check(Hints(dps, PartyRolesConfig.Assignment.Unassigned).ObservedEnemies[satin].Priority == 1,
            "The Satin priority rises within the final five seconds before the estimate.");
        original.OnActorDestroyed(razor);
        original.OnActorDestroyed(spiny);
        original.OnActorDestroyed(satin);
        check(!original.Active && Hints(off, PartyRolesConfig.Assignment.OT).ObservedEnemies.Values.All(e => !e.ForbidDOTs) &&
            !new P1Plumes(host).Active, "Actor removal or a fresh component leaves no stale plume state.");
        original.OnActorCreated(satin);
        satin.IsTargetable = true;
        check(original.Active, "A targetable Satin alone marks the plume phase active.");
    }
}
