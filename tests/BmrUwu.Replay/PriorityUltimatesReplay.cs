using System.Numerics;
using BossMod;
using BossMod.Components;
using Dmu = BossMod.Dawntrail.Ultimate.DMU;
using Ucob = BossMod.Stormblood.Ultimate.UCOB;

internal static class PriorityUltimatesReplay
{
    public static void Run()
    {
        var start = DateTime.UnixEpoch.AddMinutes(2);
        var module = new BossModule(new ReplayClock { Now = start });
        Verify(module, () => new Dmu.ThunderIII(module), (uint)Dmu.AID.ThunderIII,
            new AOEShapeCircle(15), (uint)Dmu.AID.EdgeOfDeath);
        Verify(module, () => new Dmu.EdgeOfDeath(module), (uint)Dmu.AID.EdgeOfDeath,
            new AOEShapeRect(47, 1), (uint)Dmu.AID.ThunderIII);
        Console.WriteLine("PASS: BMR DMU P3 Thunder III and P4 Edge of Death observed-cast replay.");

        Verify(module, () => new Ucob.P3TwistingDive(module), (uint)Ucob.AID.TwistingDive,
            new AOEShapeRect(63.96f, 4), (uint)Ucob.AID.LunarDive);
        Verify(module, () => new Ucob.P3LunarDive(module), (uint)Ucob.AID.LunarDive,
            new AOEShapeRect(62.55f, 4), (uint)Ucob.AID.MegaflareDive);
        Verify(module, () => new Ucob.P3MegaflareDive(module), (uint)Ucob.AID.MegaflareDive,
            new AOEShapeRect(64.2f, 6), (uint)Ucob.AID.TwistingDive);
        Console.WriteLine("PASS: BMR UCoB P3 Quickmarch trio observed dive casts replay.");
    }

    private static void Verify(BossModule module, Func<SimpleAOEs> fresh, uint action, AOEShape shape, uint otherAction)
    {
        var instance = fresh();
        var a = new Actor(0, new Vector2(90, 105)) { InstanceID = 10 };
        var b = new Actor(0, new Vector2(91, 104)) { InstanceID = 11 };
        var first = new ActorCastInfo(new(action), module.WorldState.Now.AddSeconds(3), new(101, 98), 0.4f);
        var second = first with { FinishAt = first.FinishAt.AddSeconds(1), Rotation = -0.7f };
        var unrelated = first with { Action = new(otherAction) };
        instance.OnCastStarted(a, unrelated);
        Require(instance.ActiveAOEs(0, a).IsEmpty, "Ignore a different action");
        instance.OnCastStarted(a, first);
        instance.OnCastStarted(b, second);
        var active = instance.ActiveAOEs(0, a);
        Require(active.Length == 2 && active[0].Shape == shape && active[1].Shape == shape &&
            active[0].Origin == first.LocXZ && active[1].Origin == second.LocXZ &&
            active[0].Rotation == first.Rotation && active[1].Rotation == second.Rotation &&
            active[0].Activation == first.FinishAt && active[1].Activation == second.FinishAt,
            "Keep each cast's observed origin, heading, finish and original shape");
        instance.OnCastFinished(a, unrelated);
        Require(instance.ActiveAOEs(0, a).Length == 2, "An unmatched finish must not clear a live cast");
        instance.OnCastFinished(b, second);
        active = instance.ActiveAOEs(0, a);
        Require(active.Length == 1 && active[0].ActorID == a.InstanceID, "Finish the matching caster only");
        Require(fresh().ActiveAOEs(0, a).IsEmpty, "Don't carry danger zones into a new pull");
        instance.OnCastFinished(a, first);
        Require(instance.ActiveAOEs(0, a).IsEmpty, "Clear the final cast");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
