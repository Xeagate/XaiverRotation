using System.Numerics;
using BossMod;
using BossMod.Dawntrail.Ultimate.DMU;

internal static class DmuGravenImageReplay
{
    public static void Run()
    {
        var clock = new ReplayClock { Now = DateTime.UnixEpoch.AddMinutes(6) };
        var module = new BossModule(clock);
        var players = new[] { Player(1, Role.Tank), Player(2, Role.Healer), Player(3, Role.Melee), Player(4, Role.Ranged) };
        var passerby = Player(5, Role.Melee);
        module.Raid.Slots = players.Select((p, i) => (i, p)).ToArray();
        var boss = new Actor(0, new(100, 107)) { InstanceID = 100 };

        var pulse = new PulseWave(module);
        var match = (uint)TetherID.GravenImageTether;
        pulse.OnTethered(boss, new(match + 1, players[0].InstanceID));
        pulse.OnTethered(boss, new(match, passerby.InstanceID));
        Check(!pulse.active && pulse.ActiveKnockbacks(0, players[0]).IsEmpty && Hints(pulse, 0, players[0]).GoalZones.Count == 0,
            "unrelated links and non-party targets produce no mechanic");
        pulse.OnTethered(boss, new(match, players[0].InstanceID));
        var expectedTime = clock.FutureTime(5.1f);
        var kb = pulse.ActiveKnockbacks(0, players[0]);
        Check(kb.Length == 1 && kb[0].origin == boss.Position && kb[0].distance == 13f &&
            kb[0].activation == expectedTime && kb[0].ignoreImmunes, "the linked actor gets the original knockback descriptor");
        Check(pulse.ActiveKnockbacks(1, players[1]).IsEmpty, "no knockback for the unlinked slot");
        Check(Hints(pulse, 0, players[0]).GoalZones.Single() == new ReplayProximityGoal(new(96, 93), 1, 5) &&
            Hints(pulse, 1, players[1]).GoalZones.Single() == new ReplayProximityGoal(new(94, 100), 1, 5) &&
            Hints(pulse, 2, players[2]).GoalZones.Single() == new ReplayProximityGoal(new(104, 100), 1, 5) &&
            Hints(pulse, 3, players[3]).GoalZones.Single() == new ReplayProximityGoal(new(106, 100), 1, 5),
            "all roles keep their original tethered or unlinked staging goals");
        pulse.OnUntethered(boss, new(match + 1, players[0].InstanceID));
        Check(pulse.NumCasts == 0 && !pulse.ActiveKnockbacks(0, players[0]).IsEmpty, "only the matching release advances");
        foreach (var player in players.Skip(1))
            pulse.OnTethered(boss, new(match, player.InstanceID));
        for (var slot = 0; slot < players.Length; ++slot)
        {
            pulse.OnUntethered(boss, new(match, players[slot].InstanceID));
            Check(pulse.NumCasts == slot + 1 && pulse.ActiveKnockbacks(slot, players[slot]).IsEmpty &&
                pulse.active == (slot < 3), "each slot clears, and the fourth release closes the mechanic");
        }
        Check(Hints(pulse, 0, players[0]).GoalZones.Count == 0 && new PulseWave(module) is {active:false, NumCasts:0},
            "completed component and fresh pull have no goals");

        var blizzard = new BlizzardIIIBlowoutGravenImage1(module);
        var first = new ActorCastInfo(new((uint)AID.BlizzardIIIBlowout), clock.Now.AddSeconds(10), new(100, 100), -MathF.PI * .75f);
        blizzard.OnCastStarted(boss, first with { Action = new((uint)AID.ThrummingThunderIII) });
        Check(blizzard.supportNorth == null && blizzard.dpsNorth == null, "unrelated read does not assign sides");
        blizzard.OnCastStarted(boss, first);
        Check(blizzard.supportNorth == false && blizzard.dpsNorth == true, "northwest cone rules out only the north support spot");
        Check(Hints(blizzard, 0, players[0]).ShapeDescriptors.Count == 0, "role restriction is absent in preview");
        var other = new Actor(0, new(100, 100)) { InstanceID = 101 };
        var second = first with { Action = new((uint)AID.BlizzardIIIBlowout1), Rotation = MathF.PI * .75f,
            FinishAt = first.FinishAt.AddSeconds(1) };
        blizzard.OnCastStarted(other, second);
        Check(blizzard.dpsNorth == false, "both pinned cast variants participate in safe-side checks");
        blizzard.Risky = true; // The encounter state machine owns this transition.
        foreach (var (slot, role, heading) in new[] { (0, Role.Tank, 90), (1, Role.Healer, 90),
            (2, Role.Melee, -90), (3, Role.Ranged, -90) })
        {
            var hints = Hints(blizzard, slot, players[slot]);
            var restriction = hints.ShapeDescriptors.Single(z => z.Zone is SDCone);
            var cone = (SDCone)restriction.Zone;
            Check(players[slot].Role == role && cone.Center == new Vector2(100, 100) && cone.Radius == 100 &&
                MathF.Abs(cone.Heading.Deg - heading) < .01f && cone.HalfAngle == 90f.Degrees() &&
                restriction.Activation == second.FinishAt && hints.ShapeDescriptors.Count == 3,
                $"original half-plane for {role}, alongside the two hazards and observed finish");
        }
        blizzard.OnCastFinished(other, second);
        Check(blizzard.ActiveAOEs(0, players[0]).Length == 1, "finishing one cast only removes its own cone");
        Check(new BlizzardIIIBlowoutGravenImage1(module) is { Risky:false, supportNorth:null, dpsNorth:null },
            "the state machine can reenter with a clean component");
        Console.WriteLine("PASS: original BMR DMU Graven Image 1 Pulse Wave and Blizzard role-specific descriptors.");
    }

    private static Actor Player(ulong id, Role role) => new(0, new(100, 100)) {InstanceID = id, Role = role};
    private static AIHints Hints(BossMod.Components.CastCounter c, int slot, Actor actor)
    {
        var hints = new AIHints();
        c.AddAIHints(slot, actor, PartyRolesConfig.Assignment.Unassigned, hints);
        return hints;
    }
    private static AIHints Hints(BlizzardIIIBlowoutGravenImage1 c, int slot, Actor actor)
    {
        var hints = new AIHints();
        c.AddAIHints(slot, actor, PartyRolesConfig.Assignment.Unassigned, hints);
        return hints;
    }
    private static void Check(bool value, string what)
    {
        if (!value) throw new InvalidOperationException(what);
    }
}
