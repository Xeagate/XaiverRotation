using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverUwuPhaseReplayTests
{
    public static void Run()
    {
        var catalog = XaiverUltimateCatalog.Ordered.ToArray();
        if (!catalog.Select(c => c.Duty).SequenceEqual(new uint[] { 539, 694, 280, 1006, 788, 908, 1094 }) ||
            catalog.Count(c => c.HasPhaseReplayPrototype) != 1 || catalog[^1].Maturity != "Contributed")
            throw new Exception("Ultimate priority, native duty bindings or port coverage changed unintentionally.");

        var uwu = new XaiverUwuPhaseReplay();
        var scope = new XaiverEncounterScope(5, 539, 44, 51);
        var garuda = new XaiverEncounterActor(51, 0x2212, 99, true);
        var ifrit = new XaiverEncounterActor(56, 0x221A, 88, true);
        var titan = new XaiverEncounterActor(57, 0x2217, 77, true);
        var ultima = new XaiverEncounterActor(58, 0x221E, 66, true, 11597);
        var tick = 0;
        void Step(XaiverUwuPhase expected, params XaiverEncounterActor[] actors)
        {
            var actual = uwu.Observe(scope, tick += 100, inCombat: true, wipe: false, actors);
            if (actual != expected) throw new Exception($"UWU stage: expected {expected} got {actual}.");
        }
        Step(XaiverUwuPhase.Unknown, ultima); // late entry cannot pretend to know the earlier fight
        Step(XaiverUwuPhase.Garuda, garuda);
        Step(XaiverUwuPhase.Garuda, garuda with { Targetable = false }); // ordinary downtime
        Step(XaiverUwuPhase.Garuda); // missing is not death
        Step(XaiverUwuPhase.Ifrit, garuda with { Hp = 1, Targetable = false });
        Step(XaiverUwuPhase.Ifrit, ifrit, ifrit with { Instance = 66 }); // ambiguous
        Step(XaiverUwuPhase.Ifrit, ifrit);
        tick += 901; // Step advances another 100 ms: a 1,001 ms gap in the same pull.
        Step(XaiverUwuPhase.Unknown, ifrit with { Instance = 66 }, titan);
        Step(XaiverUwuPhase.Unknown, ifrit with { Targetable = false });
        Step(XaiverUwuPhase.Ifrit, ifrit);
        Step(XaiverUwuPhase.Ifrit, ifrit with { Instance = 66, Hp = 1, Targetable = false });
        Step(XaiverUwuPhase.Titan, ifrit with { Hp = 1, Targetable = false });
        Step(XaiverUwuPhase.Titan, titan);
        Step(XaiverUwuPhase.LahabreaAndUltima, titan with { Hp = 1, Targetable = false });
        Step(XaiverUwuPhase.LahabreaAndUltima, ultima with { Instance = 444, Base = 0x233C });
        Step(XaiverUwuPhase.UltimaSuppression, ultima);
        Step(XaiverUwuPhase.Finished, ultima with { Hp = 0 });
        if (uwu.Observe(scope, tick += 100, inCombat: true, wipe: true, [garuda]) != XaiverUwuPhase.Unknown)
            throw new Exception("Wipe must clear the phase and actor handles.");
        Step(XaiverUwuPhase.Garuda, garuda);
        if (uwu.Observe(scope with { Player = 99 }, tick + 100, inCombat: true, wipe: false, [ultima]) != XaiverUwuPhase.Unknown)
            throw new Exception("Scope change must not leak phase state.");
        Step(XaiverUwuPhase.Garuda, garuda);
        tick += 901;
        Step(XaiverUwuPhase.Unknown);
        if (uwu.Observe(scope, tick - 1, inCombat: true, wipe: false, [garuda with { Targetable = false }])
            != XaiverUwuPhase.Unknown)
            throw new Exception("A seek must not reuse the old pull's phase evidence.");
        Step(XaiverUwuPhase.Unknown, garuda with { Targetable = false });
    }
}
