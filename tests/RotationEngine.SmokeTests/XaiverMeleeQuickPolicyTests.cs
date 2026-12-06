using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverMeleeQuickOption;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMeleeQuickPolicyTests
{
    internal static void Run()
    {
        var fit = new XaiverJobCombatWindowFit();
        if (!fit.ShouldFit(39) || fit.ShouldFit(39) || !fit.ShouldFit(20) || fit.ShouldFit(20))
            throw new Exception("The panel fits once per job, not on each frame.");
        fit.Reopen();
        if (!fit.ShouldFit(20))
            throw new Exception("Reopening on the same job returns to the content minimum.");
        static System.Numerics.Vector2 Measure(int buttons, float scale, float footerWidth = 0, int footers = 0) =>
            XaiverJobCombatWindowFit.Measure(buttons, 3, XaiverJobCombatWindowFit.ButtonHeightEm, 16 * scale,
                180 * scale, 64 * scale, footerWidth * scale, footers,
                new(8 * .82f * scale), new(4 * .78f * scale), new(3 * scale), 4 * scale, 12 * scale, new(32 * scale), scale) * scale;
        var shortJob = Measure(3, 1);
        var reaper = Measure(15, 1);
        var withFooter = Measure(15, 1, 500, 1);
        var compactMonk = Measure(18, 1, 175, 1);
        if (compactMonk.X is < 320 or > 340 || compactMonk.Y is < 245 or > 282)
            throw new Exception("Default 6-row overlay should fit near the compact reference size.");
        if (shortJob.Y >= reaper.Y || Measure(13, 1) != reaper || Measure(16, 1).Y <= reaper.Y ||
            withFooter.X <= reaper.X || withFooter.Y <= reaper.Y ||
            System.Numerics.Vector2.Distance(Measure(15, 2), reaper * 2) > 2)
            throw new Exception("Fit must use actual rows and footers and apply the scale exactly once.");

        var hint = new XaiverPositionalHint();
        hint.Observe(20, 42, "Demolish", 1000);
        if (hint.Read(20, 42, 1001)?.Required != XaiverPositionalNeed.Rear ||
            hint.Read(20, 43, 1001) is not null || hint.Read(22, 42, 1001) is not null ||
            hint.Read(20, 42, 5000)?.Required != XaiverPositionalNeed.Rear ||
            hint.Read(20, 42, 5501) is not null)
            throw new Exception("A positional hint must carry the skill requirement and the current target.");
        hint.Observe(20, 42, "Pouncing Coeurl", 1010);
        if (hint.Read(20, 42, 1011)?.Required != XaiverPositionalNeed.Flank)
            throw new Exception("Pouncing Coeurl needs the flank, regardless of the actor's facing.");
        hint.Observe(20, 42, "Rockbreaker", 1020);
        if (hint.Read(20, 42, 1021) is not null)
            throw new Exception("A non-positional action clears the old positional hint.");
        hint.Clear();
        hint.Forecast(20, 42, "Demolish", 7000, 7000);
        if (hint.Read(20, 42, 7000)?.Required != XaiverPositionalNeed.Rear)
            throw new Exception("The forecast must be visible during the preceding GCD.");
        hint.Observe(20, 42, "Pouncing Coeurl", 7500);
        hint.Forecast(20, 42, "Demolish", 7550, 7000);
        if (hint.Read(20, 42, 7550)?.Required != XaiverPositionalNeed.Flank)
            throw new Exception("A prior GCD forecast may not overwrite a verified plan.");
        hint.Observe(20, 42, "Rockbreaker", 7600);
        hint.Forecast(20, 42, "Demolish", 7650, 7000);
        if (hint.Read(20, 42, 7700) is not null)
            throw new Exception("A verified non-positional plan clears the forecast for that GCD.");
        var dynamicFit = new XaiverJobCombatWindowFit();
        var oneLine = new System.Numerics.Vector2(326, 308);
        var twoLines = new System.Numerics.Vector2(326, 337);
        if (!dynamicFit.ShouldFit(34, oneLine)) throw new Exception("Initial fit must include the footer.");
        dynamicFit.ObserveDrawnSize(oneLine);
        if (!dynamicFit.ShouldFit(34, twoLines)) throw new Exception("A new AI status line must expand the default window.");
        dynamicFit.ObserveDrawnSize(twoLines + new System.Numerics.Vector2(32, 30));
        if (dynamicFit.ShouldFit(34, oneLine) || !dynamicFit.ShouldFit(39, oneLine))
            throw new Exception("Preserve manual sizing unless the user changes jobs.");

        var settings = new Dictionary<uint, XaiverMeleeQuickOption>();
        var ninjaDefaults = XaiverMeleeQuickPolicy.Selected(30, settings);
        if (!ninjaDefaults.Has(Bunshin) || !ninjaDefaults.Has(NoOvercap) || ninjaDefaults.Has(No120) ||
            XaiverMeleeQuickPolicy.Selected(22, settings).Has(NoDash) ||
            !XaiverMeleeQuickPolicy.Selected(22, settings).Has(Dragonfire) ||
            !XaiverMeleeQuickPolicy.Selected(22, settings).Has(Stardiver) ||
            !XaiverMeleeQuickPolicy.Selected(39, settings).Has(Enshroud) ||
            !XaiverMeleeQuickPolicy.Selected(20, settings).Has(Blitz))
            throw new Exception("New options must preserve existing choices before the user sets an override.");
        if (XaiverMeleeQuickPolicy.Selected(20, settings).Has(FormShift) ||
            !XaiverMeleeQuickPolicy.Toggle(Blitz, FormShift).Has(FormShift) ||
            XaiverMeleeQuickPolicy.Toggle(Blitz | FormShift, FormShift) != Blitz)
            throw new Exception("Auto Form Shift is opt-in and toggles independently of Blitz.");
        if (!XaiverMonkFormShift.MayPrepare(20, 52, false, false, false, null) ||
            !XaiverMonkFormShift.MayPrepare(20, 100, false, false, false, 3001) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, false, false, 3000) ||
            XaiverMonkFormShift.MayPrepare(20, 100, true, false, false, null) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, true, false, null) ||
            XaiverMonkFormShift.MayPrepare(20, 100, false, false, true, null) ||
            XaiverMonkFormShift.MayPrepare(20, 51, false, false, false, null) ||
            XaiverMonkFormShift.MayPrepare(22, 100, false, false, false, null) ||
            XaiverPveActionIdentity.Resolve(4262, 20, 21, false, false) != "Form Shift" ||
            XaiverPveActionIdentity.Resolve(4262, 20, 21, true, false) is not null)
            throw new Exception("Monk preparation must match the exact PvE row and stay out of combat.");
        if (XaiverMeleeQuickPolicy.Selected(20, settings).Has(NoMeditation) ||
            !XaiverMeleeQuickPolicy.Toggle(Blitz, NoMeditation).Has(NoMeditation) ||
            !XaiverMonkMeditation.CanMeditate(true, true, true, 54, 4, 8f, false, false) ||
            !XaiverMonkMeditation.CanMeditate(true, true, true, 15, 0, 30f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 54, 4, 8f, false, true) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 54, 5, 9f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 54, 4, 4.8f, true, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 54, 4, 3.5f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, false, true, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, false, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(false, true, true, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 14, 4, 8f, false, false) ||
            XaiverMeleeActionRows.NativeException(20, XaiverMonkMeditation.Steeled, 41, "Steeled Meditation", false) is null ||
            XaiverMeleeActionRows.NativeException(20, XaiverMonkMeditation.Forbidden, 21, "Forbidden Meditation", true) is not null)
            throw new Exception("Monk can only charge a verified self action in a genuinely empty PvE weaponskill window, below five stacks.");

        var soulsow = new XaiverReaperSoulsowReset();
        soulsow.Observe(7, 99, true, true, true, false, false, 100);
        if (soulsow.Pending(7, 99, 100)) throw new Exception("Waiting before the first pull is not a reset.");
        soulsow.Observe(7, 99, true, true, true, true, false, 200);
        soulsow.Observe(7, 99, true, true, true, false, false, 400);
        if (!soulsow.Pending(7, 99, 400) || soulsow.Pending(7, 77, 400) || soulsow.Pending(8, 99, 400))
            throw new Exception("A normal combat reset should arm only the same actor and territory.");
        soulsow.Complete();
        if (soulsow.Pending(7, 99, 401)) throw new Exception("Soulsow must be one shot.");
        soulsow.Observe(7, 99, true, true, true, true, false, 500);
        soulsow.Observe(7, 99, true, true, false, false, false, 600);
        soulsow.Observe(7, 99, true, false, false, false, false, 700);
        soulsow.Observe(7, 99, true, false, false, false, true, 900);
        if (!soulsow.Pending(7, 99, 1000) || soulsow.Pending(7, 99, 31_000))
            throw new Exception("A verified wipe re-arms narrowly even if the controller stopped on death.");
        soulsow.Observe(7, 99, false, false, true, false, false, 1001);
        if (soulsow.Pending(7, 99, 1001)) throw new Exception("Disabling the feature cancels it immediately.");

        settings[22] = NoDash | Stardiver;
        if (XaiverMeleeQuickPolicy.Selected(22, settings) != (NoDash | Stardiver))
            throw new Exception("An explicit movement restriction must survive the default change.");
        settings[30] = None;
        if (XaiverMeleeQuickPolicy.Selected(30, settings) != None ||
            XaiverMeleeQuickPolicy.Selected(39, settings) == None)
            throw new Exception("An explicit off state must not be reset when another job changes.");
        foreach (var (left, right) in new[] { (Straight, Blossom), (Blossom, Straight), (Solar, Lunar), (Lunar, Solar) })
        {
            var flipped = XaiverMeleeQuickPolicy.Toggle(left | Spend, right);
            if (flipped.Has(left) || !flipped.Has(right) || !flipped.Has(Spend) ||
                XaiverMeleeQuickPolicy.Toggle(flipped, right) != Spend)
                throw new Exception("Mutually exclusive preferences must keep unrelated flags and permit switching off.");
        }
    }
}
