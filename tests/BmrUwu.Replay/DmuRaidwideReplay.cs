using System.Numerics;
using BossMod;
using BossMod.Dawntrail.Ultimate.DMU;

internal static class DmuRaidwideReplay
{
    public static void Run()
    {
        var clock = new ReplayClock { Now = DateTime.UnixEpoch.AddMinutes(5) };
        var module = new BossModule(clock);
        var boss = new Actor(0, Vector2.Zero);
        var one = new Actor(0, Vector2.Zero);
        var two = new Actor(0, Vector2.Zero);
        var component = new LightOfJudgment(module);
        var cast = new ActorCastInfo(new((uint)AID.P1LightOfJudgment), clock.Now.AddSeconds(5));
        var unrelated = cast with { Action = new((uint)AID.P1LightOfJudgmentEnrage) };
        module.Raid.Slots = [(0, one), (5, two)];
        Check(!component.Active && Render(component, one).Items.Count == 0, "no pre-cast warning");
        component.OnCastStarted(boss, unrelated);
        component.OnEventCast(boss, new(unrelated.Action));
        Check(!component.Active && component.NumCasts == 0, "the similarly named enrage is not the P1 mechanic");

        boss.CastInfo = cast;
        component.OnCastStarted(boss, cast);
        var hints = new AIHints();
        component.AddAIHints(0, one, PartyRolesConfig.Assignment.Unassigned, hints);
        Check(Render(component, one).Items.SequenceEqual(["Raidwide"]), "only observed P1 cast emits the global hint");
        Check(hints.Damage.SequenceEqual([(0x21u, cast.FinishAt, AIHints.PredictedDamageType.Raidwide)]),
            "prediction includes only observed party slots and uses the real cast finish timestamp");
        module.Raid.Slots = [];
        var empty = new AIHints();
        component.AddAIHints(0, one, PartyRolesConfig.Assignment.Unassigned, empty);
        Check(empty.Damage.Count == 0, "empty party produces no damage forecast");
        component.OnCastFinished(boss, unrelated);
        Check(component.Active, "unrelated finish cannot clear the active P1 cast");
        component.OnEventCast(boss, new(cast.Action));
        component.OnCastFinished(boss, cast);
        Check(component.NumCasts == 1 && !component.Active && Render(component, one).Items.Count == 0,
            "matching event counts once and finish clears the hint");
        Check(new LightOfJudgment(module) is { Active: false, NumCasts: 0 }, "new pull starts clear");
        Console.WriteLine("PASS: original BMR DMU P1 Light of Judgment cast, global hint, party forecast and cleanup.");
    }

    private static GlobalHints Render(LightOfJudgment component, Actor actor)
    {
        var result = new GlobalHints();
        component.AddGlobalHints(actor, result);
        return result;
    }

    private static void Check(bool ok, string expectation)
    {
        if (!ok) throw new InvalidOperationException(expectation);
    }
}
