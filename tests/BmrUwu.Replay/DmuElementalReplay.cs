using System.Numerics;
using BossMod;
using BossMod.Components;
using BossMod.Dawntrail.Ultimate.DMU;

namespace BossMod
{
    internal sealed record AOEShapeCone(float Radius, SuppressionGeometry.ConeAngle HalfAngle) : AOEShape;

    // Only activation ordering is needed here; the fixture does not call upstream's RefSort.
    internal static class SortHelpers
    {
        public static void SortAOEByActivation(List<AOEInstance> list) =>
            list.Sort((a, b) => a.Activation.CompareTo(b.Activation));
    }
}

internal static class DmuElementalReplay
{
    public static void Run()
    {
        var clock = new ReplayClock { Now = DateTime.UnixEpoch.AddMinutes(4) };
        var module = new BossModule(clock);
        Verify(module, () => new BlizzardIIIBlowout(module), (uint)AID.BlizzardIIIBlowout, (uint)AID.BlizzardIIIBlowout1,
            (uint)AID.ThrummingThunderIII, new AOEShapeCone(40, 45f.Degrees()));
        Verify(module, () => new LightningSafeSpots(module), (uint)AID.ThrummingThunderIII, (uint)AID.ThrummingThunderIII1,
            (uint)AID.BlizzardIIIBlowout, new AOEShapeRect(40, 5));

        var sort = new SimpleAOEGroups(module, [(uint)AID.ThrummingThunderIII], 5, expectedNumCasters: 2);
        var a = new Actor(0, Vector2.Zero) { InstanceID = 12 };
        var b = new Actor(0, Vector2.Zero) { InstanceID = 13 };
        sort.OnCastStarted(a, new(new((uint)AID.ThrummingThunderIII), clock.Now.AddSeconds(5)));
        sort.OnCastStarted(b, new(new((uint)AID.ThrummingThunderIII), clock.Now.AddSeconds(4)));
        var ordered = sort.ActiveAOEs(0, a);
        Check(ordered.Length == 2 && ordered[0].ActorID == b.InstanceID && ordered[1].ActorID == a.InstanceID,
            "Shared production component asks to sort by activation at expected count");
        Console.WriteLine("PASS: original BMR DMU Blizzard III and Lightning groups, both cast variants, risk and resolve.");
    }

    private static void Verify(BossModule m, Func<SimpleAOEGroups> create, uint first, uint second, uint unrelated, AOEShape shape)
    {
        var one = new Actor(0, Vector2.Zero) { InstanceID = 101 };
        var two = new Actor(0, Vector2.Zero) { InstanceID = 102 };
        var comp = create();
        var firstCast = new ActorCastInfo(new(first), m.WorldState.Now.AddSeconds(4), new(99, 103), .6f);
        var secondCast = new ActorCastInfo(new(second), m.WorldState.Now.AddSeconds(5), new(105, 98), -1.2f);
        comp.OnCastStarted(one, firstCast with { Action = new(unrelated) });
        Check(comp.ActiveAOEs(0, one).IsEmpty, "A different family must not be registered");
        comp.OnCastStarted(one, firstCast);
        comp.OnCastStarted(two, secondCast);
        var active = comp.ActiveAOEs(0, one);
        Check(active.Length == 2 && active[0].Shape == shape && active[1].Shape == shape &&
            active[0].Origin == firstCast.LocXZ && active[1].Origin == secondCast.LocXZ &&
            active[0].Rotation == firstCast.Rotation && active[1].Rotation == secondCast.Rotation &&
            active[0].Activation == firstCast.FinishAt && active[1].Activation == secondCast.FinishAt &&
            !active[0].Risky && !active[1].Risky, "Both valid variants retain observed locations, heading, timing and non-risky preview");

        comp.Risky = true; // Drive the state machine's input, not its actual schedule.
        active = comp.ActiveAOEs(0, one);
        Check(active[0].Risky && active[1].Risky, "Preview changes only after the encounter marks it risky");
        comp.OnEventCast(two, new(new(unrelated)));
        Check(comp.NumCasts == 0, "Unrelated event does not increment the phase counter");
        comp.OnEventCast(two, new(new(second)));
        comp.OnCastFinished(two, secondCast);
        active = comp.ActiveAOEs(0, one);
        Check(comp.NumCasts == 1 && active.Length == 1 && active[0].ActorID == one.InstanceID,
            "Second caster resolves independently before the first");
        comp.OnEventCast(one, new(new(first)));
        comp.OnCastFinished(one, firstCast);
        var next = create();
        Check(comp.NumCasts == 2 && comp.ActiveAOEs(0, one).IsEmpty &&
            next.NumCasts == 0 && next.ActiveAOEs(0, one).IsEmpty && !next.Risky, "All casts clear and new pull is fresh");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
    }
}
