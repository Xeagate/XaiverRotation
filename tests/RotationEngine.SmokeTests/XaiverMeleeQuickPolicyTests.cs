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
                new(8 * .74f * scale), new(4 * .7f * scale), new(3 * .85f * scale), 4 * .8f * scale, 12 * scale, new(32 * scale), scale) * scale;
        var shortJob = Measure(3, 1);
        var reaper = Measure(15, 1);
        var withFooter = Measure(15, 1, 500, 1);
        var compactMonk = Measure(18, 1, 175, 1);
        if (compactMonk.X is < 305 or > 325 || compactMonk.Y is < 230 or > 270)
            throw new Exception("Default 6-row overlay should fit near the compact reference size.");
        if (shortJob.Y >= reaper.Y || Measure(13, 1) != reaper || Measure(16, 1).Y <= reaper.Y ||
            withFooter.X <= reaper.X || withFooter.Y <= reaper.Y ||
            System.Numerics.Vector2.Distance(Measure(15, 2), reaper * 2) > 2)
            throw new Exception("Fit must use actual rows and footers and apply the scale exactly once.");

        // All labels use one measured common scale; preserve native geometry,
        // shorten only the whole grid on narrow cells, and never vary by caption.
        foreach (var em in new[]{13f, 16f, 20f, 24f, 28f})
        {
            var button = new System.Numerics.Vector2(6.25f * em, XaiverJobCombatWindowFit.ButtonHeightEm * em);
            var labels = new[] { (new System.Numerics.Vector2(2*em,em),button),
                (new System.Numerics.Vector2(4*em,em),button), (new System.Numerics.Vector2(7*em,em),button) };
            var scale = XaiverJobCombatWindowFit.UniformLabelScale(labels, em);
            if (scale <= 0 || scale >= 1 || scale * 7 * em > button.X - 2 * MathF.Max(2, .12f * em) + .01f ||
                scale != XaiverJobCombatWindowFit.UniformLabelScale(labels.Reverse(), em))
                throw new Exception("Common combat label scale must fit the whole grid and never depend on caption order.");
            var shortJobLabels=labels.Select(x=>(new System.Numerics.Vector2(2*em,em),x.Item2));
            if (XaiverJobCombatWindowFit.UniformLabelScale(shortJobLabels,em,7*em)!=scale ||
                XaiverJobCombatWindowFit.UniformLabelScale(labels,em,7*em)!=scale)
                throw new Exception("Different job captions at equal dimensions must use the same common reference.");
            var wide = labels.Select(x => (x.Item1, new System.Numerics.Vector2(12*em,button.Y)));
            if (MathF.Abs(XaiverJobCombatWindowFit.UniformLabelScale(wide,em)-XaiverJobCombatWindowFit.TankLabelScale)>.001f)
                throw new Exception("Common scale should expand together on a wide grid, bounded by readability.");
        }
        if (XaiverJobCombatWindowFit.UniformLabelScale([(new(float.NaN,16),new(100,27))],16)!=0 ||
            XaiverJobCombatWindowFit.UniformLabelScale([(new(32,16),new(0,27))],16)!=0 ||
            XaiverJobCombatWindowFit.UniformLabelScale([],16)!=0)
            throw new Exception("Invalid button/glyph measurements must not emit text geometry.");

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
        foreach (uint job in new uint[] { 20, 22, 30 })
        {
            var original = XaiverMeleeQuickPolicy.Default(job);
            if (original.Has(No60)) throw new Exception("60 burst is on by default for the three existing independent melee switches.");
            var disabled = XaiverMeleeQuickPolicy.Toggle(original, No60);
            if (!disabled.Has(No60) || XaiverMeleeQuickPolicy.Toggle(disabled, No60) != original)
                throw new Exception("Positive presentation must retain the existing saved No60 bit and all other options.");
            var saved = new Dictionary<uint, XaiverMeleeQuickOption> { [job] = disabled };
            if (!XaiverMeleeQuickPolicy.Selected(job, saved).Has(No60))
                throw new Exception("Existing manually disabled 60 burst must remain disabled.");
        }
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
            XaiverMonkMeditation.CanMeditate(true, true, true, 54, 4, 3f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, false, true, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, false, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(false, true, true, 54, 4, 8f, false, false) ||
            XaiverMonkMeditation.CanMeditate(true, true, true, 14, 4, 8f, false, false) ||
            XaiverMeleeActionRows.NativeException(20, XaiverMonkMeditation.Steeled, 41, "Steeled Meditation", false) is null ||
            XaiverMeleeActionRows.NativeException(20, XaiverMonkMeditation.Forbidden, 21, "Forbidden Meditation", true) is not null)
            throw new Exception("Monk can only charge a verified self action in a genuinely empty PvE weaponskill window, below five stacks.");

        foreach (int chakra in Enumerable.Range(0, 5))
            if (!XaiverMonkMeditation.CanPrepare(true, 20, false, 100, chakra, null))
                throw new Exception("An enabled out-of-combat Monk must be able to fill missing Chakra without a hostile.");
        if (XaiverMonkMeditation.CanPrepare(true, 20, false, 100, 5, null) ||
            XaiverMonkMeditation.CanPrepare(true, 20, true, 100, 0, null) ||
            XaiverMonkMeditation.CanPrepare(false, 20, false, 100, 0, null) ||
            XaiverMonkMeditation.CanPrepare(true, 22, false, 100, 0, null) ||
            XaiverMonkMeditation.CanPrepare(true, 20, false, 14, 0, null) ||
            XaiverMonkMeditation.CanPrepare(true, 20, false, 100, 0, 3000) ||
            !XaiverMonkMeditation.CanPrepare(true, 20, false, 100, 0, 3001))
            throw new Exception("Out-of-combat preparation must respect the cap, job, level, opt-out and countdown.");

        var soulsow = new XaiverReaperSoulsowReset();
        bool Prepare(long now, bool buff = false, int level = 82, bool combat = false, bool alive = true,
            ulong actor = 7, uint territory = 99) => soulsow.CanPrepare(actor, territory, level, alive, combat, buff, now);
        soulsow.Observe(7, 99, true, false, 100);
        if (!Prepare(100) || Prepare(100, buff: true) || Prepare(100, level: 81) || Prepare(100, combat: true) ||
            Prepare(100, alive: false) || Prepare(100, actor: 8) || Prepare(100, territory: 77))
            throw new Exception("An enabled missing-buff Soulsow can prepare before the first pull, only for a verified living Reaper.");
        soulsow.Accepted(110);
        if (Prepare(500) || Prepare(1609) || !Prepare(1610) || Prepare(1700, buff: true))
            throw new Exception("Do not spam casts while waiting for the self status or while it is active.");
        soulsow.Observe(7, 99, true, true, 2000);
        if (Prepare(2100) || !Prepare(2350))
            throw new Exception("Wipe preparation waits briefly and can recover once confirmed out of combat.");
        soulsow.Observe(7, 99, false, false, 2450);
        if (Prepare(2500))
            throw new Exception("Disabling the feature cancels it immediately.");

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
