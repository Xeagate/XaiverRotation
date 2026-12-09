using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSamuraiQuickPolicyTests
{
    internal static void Run()
    {
        if (!XaiverSamuraiQuickPolicy.InTendoOpener(100, false, 1_000, 9_000, true) ||
            XaiverSamuraiQuickPolicy.InTendoOpener(99, false, 1_000, 9_000, true) ||
            XaiverSamuraiQuickPolicy.InTendoOpener(100, true, 1_000, 9_000, true) ||
            XaiverSamuraiQuickPolicy.InTendoOpener(100, false, -1, 9_000, true) ||
            XaiverSamuraiQuickPolicy.InTendoOpener(100, false, 1_000, 38_000, true) ||
            XaiverSamuraiQuickPolicy.InTendoOpener(100, false, 1_000, 9_000, false) ||
            !XaiverSamuraiQuickPolicy.HoldOpeningOgi(true, 0, false, 18, 2.14f) ||
            !XaiverSamuraiQuickPolicy.HoldOpeningOgi(true, 1, true, 14, 2.14f) ||
            XaiverSamuraiQuickPolicy.HoldOpeningOgi(true, 1, false, 12, 2.14f) ||
            XaiverSamuraiQuickPolicy.HoldOpeningOgi(true, 0, true, 2.8f, 2.14f))
            throw new Exception("Samurai opener holds Ogi behind the first Tendo pair and Higanbana without losing Ogi on expiry.");

        if (!XaiverMonkSamuraiPositionals.InReach(3.5f) || XaiverMonkSamuraiPositionals.InReach(3.501f) ||
            XaiverMonkSamuraiPositionals.InReach(float.NaN) || XaiverMonkSamuraiPositionals.InReach(float.NegativeInfinity))
            throw new Exception("An out-of-range or invalid positional observation must cancel movement.");

        if (!XaiverMonkSamuraiPositionals.WithinSamuraiGcdHandoff(true, 2250, 2150) ||
            XaiverMonkSamuraiPositionals.WithinSamuraiGcdHandoff(true, 2251, 2150) ||
            XaiverMonkSamuraiPositionals.WithinSamuraiGcdHandoff(false, 50, 2150) ||
            XaiverMonkSamuraiPositionals.WithinSamuraiGcdHandoff(true, 0, 0))
            throw new Exception("Samurai waits only through the bounded same-target native weaponskill handoff.");

        if (!XaiverMonkSamuraiPositionals.Supersedes(20, 60, "Perfect Balance") ||
            !XaiverMonkSamuraiPositionals.Supersedes(20, 96, "Riddle of Wind") ||
            XaiverMonkSamuraiPositionals.Supersedes(20, 95, "Riddle of Wind") ||
            !XaiverMonkSamuraiPositionals.Supersedes(20, 100, "Riddle of Fire") ||
            XaiverMonkSamuraiPositionals.Supersedes(20, 99, "Riddle of Fire") ||
            !XaiverMonkSamuraiPositionals.Supersedes(34, 50, "Meikyo Shisui") ||
            !XaiverMonkSamuraiPositionals.Supersedes(34, 90, "Ikishoten") ||
            XaiverMonkSamuraiPositionals.Supersedes(34, 89, "Ikishoten") ||
            !XaiverMonkSamuraiPositionals.Supersedes(34, 50, "True North") ||
            XaiverMonkSamuraiPositionals.Supersedes(34, 100, "Shoha"))
            throw new Exception("Only an accepted, relevant state-changing weave cancels the stale positional plan.");

        bool Hold(XaiverSamuraiQuickOption opt, bool enabled, bool ready, float? cooldown, bool kenki) =>
            XaiverSamuraiQuickPolicy.ShouldHoldShoha(opt, enabled, ready, cooldown, kenki);
        var baseline = XaiverSamuraiQuickOption.None;
        var extended = XaiverSamuraiQuickOption.DelayShoha;
        if (!Hold(baseline, true, true, null, true) ||
            !Hold(baseline, true, false, 4f, true) ||
            !Hold(baseline, true, false, 4f, false) ||
            Hold(baseline, true, false, 4.01f, true) ||
            !Hold(extended, true, false, 6f, true) ||
            Hold(extended, true, false, 6.01f, true) ||
            Hold(baseline, false, true, 1, true) ||
            Hold(baseline, true, true, null, false) ||
            Hold(baseline, true, false, null, true) ||
            Hold(baseline, true, false, float.NaN, true) ||
            Hold(baseline, true, false, 120, true))
            throw new Exception("Shoha reserves only the bounded measured Ikishoten window, including native ready.");

        if (!XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(100, true, false, false) ||
            XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(49, true, false, false) ||
            XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(100, false, false, false) ||
            XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(100, true, true, false) ||
            XaiverSamuraiQuickPolicy.MaySuggestMeikyoOpener(100, true, false, true))
            throw new Exception("Meikyo opener must remain a read-only, level-gated pre-pull hint.");

        string[] Order(int level, bool getsu, bool ka, bool setsu, float fugetsu, float fuka, XaiverEnemyArc arc) =>
            XaiverSamuraiQuickPolicy.MeikyoFinisherOrder(level, getsu, ka, setsu, fugetsu, fuka, arc).ToArray();

        if (!Order(100, false, false, false, 0, 0, XaiverEnemyArc.Flank).SequenceEqual(["Gekko", "Kasha", "Yukikaze"]) ||
            !Order(50, true, false, false, 0, 0, XaiverEnemyArc.Rear).SequenceEqual(["Kasha", "Yukikaze"]) ||
            !Order(100, true, true, false, 0, 0, XaiverEnemyArc.Rear).SequenceEqual(["Yukikaze"]) ||
            Order(100, true, true, true, 0, 0, XaiverEnemyArc.Rear).Length != 0 ||
            Order(49, false, false, false, 0, 0, XaiverEnemyArc.Rear).Length != 0 ||
            !Order(100, false, false, false, 25, 25, XaiverEnemyArc.Flank).SequenceEqual(["Kasha", "Gekko", "Yukikaze"]))
            throw new Exception("Meikyo follow-up ordering must prioritize missing buffs without wasting existing Sen.");

        if (!XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 1, false, 4.1f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 1, false, 4.3f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(true, false, 1, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, true, 1, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, 2, false, 0, 20, 20, 2.5f) ||
            !XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(false, false, true, 0, 8, 2.5f) ||
            XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(true, false, true, 0, 8, 2.5f) ||
            XaiverSamuraiQuickPolicy.NeedsHiganbanaSen(false, false, false, 0, 8, 2.5f))
            throw new Exception("Keep Higanbana up with an early one-Sen plan, without replacing a committed repeat.");

        if (XaiverSamuraiQuickPolicy.FollowUp("Higanbana") is not null ||
            XaiverSamuraiQuickPolicy.FollowUp("Ogi Namikiri") != "Kaeshi: Namikiri" ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(true, false, false, 5000) ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(false, true, false, 5000) ||
            !XaiverSamuraiQuickPolicy.ProtectRepeat(false, false, true, 3000) ||
            XaiverSamuraiQuickPolicy.ProtectRepeat(false, false, true, 3051) ||
            !XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo(XaiverSamuraiQuickOption.DelayRepeat, true, true, 5, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanDelayRepeatForCombo(XaiverSamuraiQuickOption.DelayRepeat, true, true, 3, 2.5f))
            throw new Exception("Preserve native repeat signals while permitting only a measured safe ordinary combo delay.");

        var prior = XaiverSamuraiQuickOption.SpendResources | XaiverSamuraiQuickOption.ImmediateRepeat;
        var delayed = XaiverSamuraiQuickPolicy.Toggle(prior, XaiverSamuraiQuickOption.DelayRepeat);
        if (delayed.Has(XaiverSamuraiQuickOption.ImmediateRepeat) ||
            !delayed.Has(XaiverSamuraiQuickOption.DelayRepeat) ||
            !delayed.Has(XaiverSamuraiQuickOption.SpendResources) ||
            XaiverSamuraiQuickPolicy.Toggle(delayed, XaiverSamuraiQuickOption.ImmediateRepeat) != prior)
            throw new Exception("Samurai repeat options must be exclusive without changing other preferences.");

        var buffer = XaiverSamuraiQuickOption.BufferCombo;
        if (!XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, true, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, true, false, true, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, false, 2, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 3, 0, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(buffer, false, false, true, 2, 1, 2.14f) ||
            XaiverSamuraiQuickPolicy.CanBuffer(XaiverSamuraiQuickOption.None, false, false, true, 2, 0, 2.14f))
            throw new Exception("Samurai combo buffer is opt-in and must protect confirmed repeat/Sen/Ogi.");
    }
}
