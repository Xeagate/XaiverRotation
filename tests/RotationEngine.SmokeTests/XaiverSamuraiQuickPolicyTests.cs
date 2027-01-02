using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverSamuraiQuickPolicyTests
{
    internal static void Run()
    {
        foreach (var (row, exact, other) in new (uint, string, string)[]
        {
            (3852, "Kaeshi: Goken", "Kaeshi: Setsugekka"),
            (4216, "Kaeshi: Setsugekka", "Kaeshi: Goken"),
            (4217, "Tendo Kaeshi Goken", "Tendo Kaeshi Setsugekka"),
            (4218, "Tendo Kaeshi Setsugekka", "Tendo Kaeshi Goken"),
        })
        {
            var windows = XaiverSamuraiQuickPolicy.ReadEnabledRepeatWindows(id => id == row ? 9 : 0, name => name == exact);
            var mismatched = XaiverSamuraiQuickPolicy.ReadEnabledRepeatWindows(id => id == row ? 9 : 0, name => name == other);
            if (!windows.Any || windows.ForAction(exact) != 9 || windows.ForAction(other) != 0 ||
                mismatched.Any || XaiverSamuraiQuickPolicy.ProtectRepeat(false, mismatched.Any, false, 0) ||
                !XaiverSamuraiQuickPolicy.ProtectRepeat(false, windows.Any, false, 0))
                throw new Exception($"Samurai repeat status {row} may only protect the corresponding enabled morph: {exact}.");
        }
        if (XaiverSamuraiQuickPolicy.ReadEnabledRepeatWindows(_ => float.NaN, _ => true).Any ||
            XaiverSamuraiQuickPolicy.ReadEnabledRepeatWindows(_ => -1, _ => true).Any)
            throw new Exception("Samurai repeat windows must ignore invalid and expired status timers.");

        FullOpener();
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

        if (!XaiverMonkSamuraiPositionals.InReach(3f) || XaiverMonkSamuraiPositionals.InReach(3.001f) ||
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

        if (!XaiverSamuraiQuickPolicy.NativeComboInProgress(29f, true) ||
            XaiverSamuraiQuickPolicy.NativeComboInProgress(0f, true) ||
            XaiverSamuraiQuickPolicy.NativeComboInProgress(60f, true) ||
            XaiverSamuraiQuickPolicy.NativeComboInProgress(5f, false) ||
            !XaiverSamuraiQuickPolicy.BasicComboNeedsCurrentGcd(2.3f, 2.4f, true) ||
            XaiverSamuraiQuickPolicy.BasicComboNeedsCurrentGcd(3f, 2.4f, true))
            throw new Exception("Samurai must use the live basic combo deadline and not a 60-second clock.");

        var openerGcds = new XaiverSamuraiQuickPolicy.OpeningGcdGate();
        openerGcds.Reset();
        if (openerGcds.Allows(true) || !openerGcds.Allows(false))
            throw new Exception("Zanshin gating applies to a known pull, not a mid-fight resume.");
        openerGcds.Submit(8, 8, 20);
        openerGcds.Observe(8, 30);
        openerGcds.Submit(8, 9, 40);
        openerGcds.Observe(8, 50);
        if (openerGcds.Allows(true)) throw new Exception("Rejected and unresolved presses do not count.");
        openerGcds.Observe(9, 60);
        openerGcds.Observe(9, 70);
        if (openerGcds.Allows(true)) throw new Exception("One handled GCD may not count twice.");
        openerGcds.Submit(9, 10, 80);
        openerGcds.Observe(10, 90);
        if (!openerGcds.Allows(true)) throw new Exception("Zanshin is available after the second handled GCD.");
        openerGcds.Reset();
        if (openerGcds.Allows(true)) throw new Exception("A fresh pull must not inherit old GCDs.");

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

        foreach (var level in new[]{49, 50, 52, 70, 74, 76, 90, 94, 100})
        for (var mask = 0; mask < 8; ++mask)
        {
            var order = Order(level, (mask & 1) != 0, (mask & 2) != 0, (mask & 4) != 0, 25, 25, XaiverEnemyArc.Rear);
            if (level < 50 ? order.Length != 0 :
                order.Distinct().Count() != order.Length ||
                order.Contains("Gekko") != ((mask & 1) == 0) || order.Contains("Kasha") != ((mask & 2) == 0) ||
                order.Contains("Yukikaze") != ((mask & 4) == 0) ||
                (order.Contains("Yukikaze") && order[^1] != "Yukikaze"))
                throw new Exception($"Meikyo preference/unique Sen invalid at Lv{level}, mask {mask}.");
        }

        for (var mask = 0; mask < 8; ++mask)
        {
            var singleSen = XaiverSamuraiQuickPolicy.HasSingleSen(
                (mask & 4) != 0, (mask & 1) != 0, (mask & 2) != 0);
            if (singleSen != (mask is 1 or 2 or 4) ||
                XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, singleSen, false, 0, 20, 20, 2.5f) != (mask is 1 or 2 or 4))
                throw new Exception("Higanbana consumes exactly one of Moon, Flower, or Snow; reject zero, two and three Sen.");
        }
        if (!XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, true, false, 4.1f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, true, false, 4.3f, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(true, false, true, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, true, true, false, 0, 20, 20, 2.5f) ||
            XaiverSamuraiQuickPolicy.CanRefreshHiganbana(false, false, false, false, 0, 20, 20, 2.5f) ||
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

        foreach (var gcd in new[]{1.8f, 2.14f, 2.5f, 3f})
        {
            if (!XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 2, true, 2 * gcd + .8f, gcd) ||
                XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 2, true, 2 * gcd + .7f, gcd) ||
                XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(false, 2, false, 0, gcd) ||
                XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 1, false, 0, gcd) ||
                XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 3, false, 0, gcd) ||
                !XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 2, false, 0, gcd) ||
                XaiverSamuraiQuickPolicy.PreferGroupIaijutsu(true, 2, true, float.NaN, gcd))
                throw new Exception("Group Iaijutsu must protect an observed Ogi proc across Tenka and Kaeshi.");
        }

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

    private static void FullOpener()
    {
        (string Name, bool Weave)[] expected =
        [
            ("Meikyo Shisui", true), ("Gekko", false), ("Ikishoten", true),
            ("Kasha", false), ("Yukikaze", false), ("Tendo Setsugekka", false),
            ("Hissatsu: Senei", true), ("Tendo Kaeshi Setsugekka", false),
            ("Meikyo Shisui", true), ("Gekko", false), ("Zanshin", true),
            ("Higanbana", false), ("Ogi Namikiri", false), ("Shoha", true),
            ("Kaeshi: Namikiri", false), ("Gekko", false), ("Hissatsu: Shinten", true),
            ("Kasha", false), ("Hissatsu: Gyoten", true), ("Gyofu", false),
            ("Yukikaze", false), ("Tendo Setsugekka", false), ("Tendo Kaeshi Setsugekka", false),
        ];
        var opener = new XaiverSamuraiOpeningSequence();
        const ulong enemy = 123;
        const int firstServerSequence = 200;
        var now = 1000L;
        var fixture = new OpenerNativeFixture();
        void Check(bool result, string message)
        {
            if (!result) throw new Exception($"Samurai opener: {message}");
        }

        Check(opener.Observe(true, false, true, enemy, firstServerSequence, now, _ => true),
            "clean pull accepts the initial self-buff step.");
        Check(opener.OpeningSetup &&
            opener.Select(true, true) == XaiverSamuraiOpeningSequence.Decision.Select,
            "initial setup is allowed before the first weaponskill.");
        for (int i = 0; i < expected.Length; i++)
        {
            var (expectedName, weave) = expected[i];
            var previous = firstServerSequence + i;
            var next = previous + 1;
            Check(opener.Next is { } step && step.Action == expectedName && step.Weave == weave,
                $"step {i + 1} should be {expectedName} on the correct lane.");
            if (!weave)
                Check(opener.Select(false, true) == XaiverSamuraiOpeningSequence.Decision.Suppress,
                    "do not insert filler weaves ahead of a planned weaponskill.");
            else if (i > 0)
                Check(opener.Select(false, false) == XaiverSamuraiOpeningSequence.Decision.Suppress,
                    "do not substitute a filler for a planned weave.");
            var nextStep = opener.Next.GetValueOrDefault();
            Check(opener.Select(!weave, fixture.Ready(nextStep)) == XaiverSamuraiOpeningSequence.Decision.Select,
                $"the modeled native slot, Sen and gauge must allow {expectedName}.");
            fixture.Use(expectedName);
            opener.Submit(expectedName, !weave, previous, next, now);
            Check(opener.Observe(true, false, false, enemy, previous, now + 40, _ => true) &&
                opener.Next?.Action == expectedName &&
                opener.Select(!weave, true) == XaiverSamuraiOpeningSequence.Decision.Suppress,
                "a submitted action must wait for the exact matching native acknowledgement.");
            var active = opener.Observe(true, false, false, enemy, next, now + 75, _ => true);
            Check(active == (i < expected.Length - 1), "advance once per confirmation and finish after the second repeat.");
            now += weave ? 700 : 2100;
        }
        Check(fixture.TendoPairs == 2 && fixture.DotApplied && fixture.OgiRecast,
            "two complete Tendo pairs with Higanbana already applied when Ogi is used.");
        Check(opener.Next is null && opener.Select(true, true) == XaiverSamuraiOpeningSequence.Decision.Fallback,
            "return to the normal solver after the sequence.");

        opener.Reset();
        Check(opener.Observe(true, true, true, enemy, 1, now, _ => true) && opener.Next?.Action == "Gekko",
            "honor existing pre-pull Meikyo without consuming a second charge.");
        Check(!opener.Observe(true, true, false, enemy + 1, 1, now, _ => true), "abort on target switch.");
        Check(!opener.Observe(true, true, true, enemy, 1, now, _ => true), "do not restart a half-completed route.");

        opener.Reset();
        Check(!opener.Observe(true, true, true, enemy, 1, now, s => s.Action != "Hissatsu: Gyoten"),
            "respect the movement ability switch before opting into the exact route.");
        opener.Reset();
        Check(!opener.Observe(false, true, true, enemy, 1, now, _ => true),
            "do not start in rejoin, level sync, AoE, or burst-hold mode.");

        opener.Reset();
        Check(opener.Observe(true, true, true, enemy, 1, now, _ => true), "begin pre-pull setup.");
        Check(opener.Select(true, false) == XaiverSamuraiOpeningSequence.Decision.Fallback,
            "an unavailable required native GCD falls back immediately, without GCD clipping.");
        opener.Reset();
        Check(opener.Observe(true, true, true, enemy, 1, now, _ => true), "begin pre-pull setup.");
        opener.Submit("Gekko", true, 1, 2, now);
        Check(opener.Observe(true, false, false, enemy, 2, now + 75, _ => true),
            "first weaponskill confirms.");
        Check(opener.Select(true, true) == XaiverSamuraiOpeningSequence.Decision.Fallback,
            "a missed Ikishoten weave must not hold the next GCD.");
        opener.Reset();
        Check(opener.Observe(true, true, true, enemy, 1, now, _ => true), "begin pre-pull setup.");
        opener.Submit("Gekko", true, 1, 2, now);
        Check(!opener.Observe(true, false, false, enemy, 1, now + 300, _ => true),
            "a missing native confirmation cannot advance or hold the opener indefinitely.");
    }

    // Models only the native prerequisites consumed by this route. This is not a client or latency replay.
    private sealed class OpenerNativeFixture
    {
        private int kenki, meikyo, sen, meditation, setupCharges = 2;
        private bool tendo, zanshin, ikishoten, combo;
        private string repeat = "";
        public int TendoPairs { get; private set; }
        public bool DotApplied { get; private set; }
        public bool OgiRecast { get; private set; }

        public bool Ready(XaiverSamuraiOpeningSequence.Step step) => step.Action switch
        {
            "Meikyo Shisui" => step.Self && setupCharges > 0 && meikyo == 0,
            "Gekko" or "Kasha" => meikyo > 0,
            "Ikishoten" => step.Self && !ikishoten && kenki <= 50,
            "Yukikaze" => meikyo > 0 || combo,
            "Tendo Setsugekka" => step.Slot == "Iaijutsu" && tendo && sen == 7 && repeat.Length == 0,
            "Hissatsu: Senei" or "Hissatsu: Shinten" => kenki >= 25,
            "Tendo Kaeshi Setsugekka" => step.Slot == "Tsubame-gaeshi" && repeat == "Tendo",
            "Zanshin" => zanshin && kenki >= 50,
            "Higanbana" => step.Slot == "Iaijutsu" && sen is (1 or 2 or 4) && repeat.Length == 0,
            "Ogi Namikiri" => DotApplied && ikishoten && !OgiRecast && repeat.Length == 0,
            "Shoha" => meditation == 3,
            "Kaeshi: Namikiri" => step.Slot == "Ogi Namikiri" && repeat == "Ogi",
            "Hissatsu: Gyoten" => kenki >= 10,
            "Gyofu" => step.Slot == "Hakaze",
            _ => false,
        };

        public void Use(string action)
        {
            switch (action)
            {
                case "Meikyo Shisui": setupCharges--; meikyo = 3; tendo = true; break;
                case "Gekko": meikyo--; sen |= 1; kenki += 10; break;
                case "Kasha": meikyo--; sen |= 2; kenki += 10; break;
                case "Yukikaze": if (meikyo > 0) meikyo--; combo = false; sen |= 4; kenki += 15; break;
                case "Ikishoten": ikishoten = zanshin = true; kenki += 50; break;
                case "Tendo Setsugekka": tendo = false; sen = 0; repeat = "Tendo"; meditation++; break;
                case "Tendo Kaeshi Setsugekka": repeat = ""; TendoPairs++; break;
                case "Hissatsu: Senei": case "Hissatsu: Shinten": kenki -= 25; break;
                case "Zanshin": zanshin = false; kenki -= 50; break;
                case "Higanbana": DotApplied = true; sen = 0; meditation++; break;
                case "Ogi Namikiri": OgiRecast = true; repeat = "Ogi"; meditation++; break;
                case "Shoha": meditation = 0; break;
                case "Kaeshi: Namikiri": repeat = ""; break;
                case "Hissatsu: Gyoten": kenki -= 10; break;
                case "Gyofu": combo = true; kenki += 5; break;
            }
        }
    }
}
