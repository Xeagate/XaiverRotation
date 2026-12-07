using BossMod;
using BossMod.Components;
using BossMod.Stormblood.Ultimate.UWU;

internal static class GreatWhirlwindReplay
{
    internal static void Run(ReplayClock clock, Action<bool, string> check)
    {
        var host = new BossModule(clock);
        var component = new P1GreatWhirlwind(host);
        var helperA = new Actor(0, new(95, 96)) { InstanceID = 601 };
        var helperB = new Actor(0, new(97, 98)) { InstanceID = 602 };
        var unrelated = new Actor(0, new(95, 96)) { InstanceID = 603 };
        var action = new ActionID((uint)AID.GreatWhirlwind);
        var first = new ActorCastInfo(action, clock.Now.AddSeconds(3), new(103, 104), Rotation: 1.1f);
        var second = new ActorCastInfo(action, clock.Now.AddSeconds(3.5), new(103, 104), Rotation: 2.2f);
        var wrong = first with { Action = new((uint)AID.MistralSongBoss) };
        component.OnCastStarted(helperA, wrong);
        check(component.ActiveAOEs(0, helperA).IsEmpty, "No Great Whirlwind marker for a different cast.");
        component.OnCastStarted(helperA, first);
        component.OnCastStarted(helperB, second);
        var active = component.ActiveAOEs(0, helperA).ToArray();
        check(action.ID == 11073 && active.Length == 2 &&
            active[0].Shape is AOEShapeCircle { Radius: 8f } &&
            active[0].Origin == first.LocXZ && active[0].Origin != helperA.Position &&
            active[0].Rotation == first.Rotation && active[0].Activation == first.FinishAt &&
            active[0].ActorID == helperA.InstanceID && active[0].Risky &&
            active[0].ShapeDistance == new ReplayShapeDistance(active[0].Shape, first.LocXZ, first.Rotation),
            "A radius-eight marker follows the cast location and finish time, not the casting helper.");
        component.OnCastFinished(unrelated, first);
        component.OnCastFinished(helperA, wrong);
        check(component.ActiveAOEs(0, helperA).Length == 2, "Unrelated finish must preserve both pending markers.");
        component.OnCastFinished(helperB, second);
        check(component.ActiveAOEs(0, helperA).ToArray().SequenceEqual([active[0]]),
            "Finishing the second caster first removes only that caster, even at the identical cast location.");
        component.OnCastFinished(helperA, first);
        check(component.ActiveAOEs(0, helperA).IsEmpty &&
              new P1GreatWhirlwind(host).ActiveAOEs(0, helperA).IsEmpty,
            "After the cast ends and when a fresh component is created, no stale markers remain.");

        // Check the vendored base's options separately; P1 uses the unmodified defaults.
        var timed = new SimpleAOEs(host, action.ID, 8f, maxCasts: 1, riskyWithSecondsLeft: 1.25,
            arenaProjectionLayers: [0f, 10f]) { Color = 42, MaxDangerColor = 1, MaxRisky = 1 };
        timed.OnCastStarted(helperA, first with { Location = new(103, 9, 104) });
        timed.OnCastStarted(helperB, second);
        var before = timed.ActiveAOEs(0, helperA).ToArray();
        check(before.Length == 1 && before[0].Color == Colors.Danger && !before[0].Risky &&
              before[0].ArenaProjectionLayer == 1 && before[0].RestrictToArenaProjectionLayer == true,
            "The base filters casts, resolves the closest projected floor and delays risk to the configured time.");
        var saved = clock.Now;
        clock.Now = first.FinishAt.AddSeconds(-1.25);
        try
        {
            check(timed.ActiveAOEs(0, helperA)[0].Risky, "The delay boundary enters the risky window.");
        }
        finally
        {
            clock.Now = saved;
        }
    }
}
