using System.Numerics;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverCasterLivePolicyTests
{
    internal static void Run()
    {
        // Only the official non-expiring BLM procs may treat an actual owned
        // zero timer as active. Never extend this to timed buffs or invalid values.
        foreach (uint status in new uint[] { 165, 3870, 167, 1211, 738, 2725, 0 })
        foreach (uint source in new uint[] { 0, 1, 2 })
        foreach (float remaining in new float[] { 0, -1, .1f, 30, float.NaN, float.PositiveInfinity })
        {
            var expected = status is 165 or 3870 && source == 1 && remaining == 0;
            if (XaiverCasterLivePolicy.IsOwnUntimedBlackProc(status, source, 1, remaining) != expected ||
                XaiverCasterLivePolicy.IsOwnUntimedBlackProc(status, source, 0, remaining))
                throw new Exception("Only observed own non-expiring BLM proc rows permit zero timers.");
        }

        if (!XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(18, false, 450, false, false, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(17, false, 450, false, false, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 449, false, false, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, true, 450, false, false, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 450, true, false, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 450, false, true, false, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 450, false, false, true, true, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 450, false, false, false, false, false) ||
            XaiverCasterLivePolicy.MayPrepareBlackSwiftcast(100, false, 450, false, false, false, true, true))
            throw new Exception("BLM Swiftcast movement fallback must honor level, movement, active instants, combat and downtime.");

        if (!XaiverCasterLivePolicy.WaitForBlackManafontMp(1000, 1250, 1500, 1500) ||
            XaiverCasterLivePolicy.WaitForBlackManafontMp(1000, 1250, 1500, 10000) ||
            XaiverCasterLivePolicy.WaitForBlackManafontMp(1000, 1600, 1500, 1500) ||
            XaiverCasterLivePolicy.WaitForBlackManafontMp(-1, 25, 0, 0) ||
            XaiverCasterLivePolicy.WaitForBlackManafontMp(1000, 999, 1500, 1500))
            throw new Exception("Black Mage must preserve Astral Fire only during the bounded Manafont MP handoff.");

        if (!XaiverCasterLivePolicy.CanRescueSummonerGem(1, 900, 0) ||
            !XaiverCasterLivePolicy.CanRescueSummonerGem(1, 2500, 2200) ||
            XaiverCasterLivePolicy.CanRescueSummonerGem(2, 900, 0) ||
            XaiverCasterLivePolicy.CanRescueSummonerGem(1, 2510, 0) ||
            XaiverCasterLivePolicy.CanRescueSummonerGem(1, 1800, 1700) ||
            XaiverCasterLivePolicy.CanRescueSummonerGem(1, 0, 0))
            throw new Exception("Summoner may rescue only the final expiring gem that has time to land.");

        if (!XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,5,20,34662,2500) ||
            !XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(100,5,3.9f,34663,3300) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,5,3f,34662,2500) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,5,float.NaN,34662,2500) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,5,31,34662,2500) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,4,20,34662,2500) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(91,5,20,34662,2500) ||
            XaiverCasterLivePolicy.MaySpendPaintBeforeRainbow(92,5,20,34688,2500))
            throw new Exception("A capped White Paint can precede only a verified, non-expiring Rainbow Bright.");
        if (!XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34679,1.5f,.25f,2500) ||
            !XaiverCasterLivePolicy.ReservePictoHammerDeadline(100,34680,1.5f,.35f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(85,34679,1.5f,.25f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34678,1.5f,.25f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34679,.3f,.25f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34679,20,.25f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34679,float.NaN,.25f,2500) ||
            XaiverCasterLivePolicy.ReservePictoHammerDeadline(86,34679,1.5f,0,2500))
            throw new Exception("Only an exact expiring Hammer continuation can reserve a legal ordinary GCD.");
        if (!XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(true, "Winged Muse") ||
            !XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(true, "Fanged Muse") ||
            XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(true, "Pom Muse") ||
            XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(true, "Clawed Muse") ||
            XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(false, "Winged Muse") ||
            XaiverCasterLivePolicy.ShouldPrioritizePictoPortrait(true, null))
            throw new Exception("Pictomancer must protect only a ready portrait at risk of being replaced.");

        if (!XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(100, 1600, 0, 5) ||
            !XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(100, 800, 1, 5) ||
            XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(100, 1599, 0, 5) ||
            XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(100, 799, 1, 5) ||
            XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(99, 1900, 0, 5) ||
            XaiverCasterLivePolicy.CanFinishBlackSoulWithFireFour(100, 1600, 0, 4))
            throw new Exception("BLM final Fire IV must require exactly one missing Soul and native-level affordable MP.");

        if (XaiverCasterLivePolicy.PreferBlackRedDualcast(45, 45, true, false) ||
            !XaiverCasterLivePolicy.PreferBlackRedDualcast(45, 45, false, true) ||
            !XaiverCasterLivePolicy.PreferBlackRedDualcast(45, 45, true, true) ||
            !XaiverCasterLivePolicy.PreferBlackRedDualcast(45, 45, false, false) ||
            !XaiverCasterLivePolicy.PreferBlackRedDualcast(60, 20, true, false) ||
            XaiverCasterLivePolicy.PreferBlackRedDualcast(20, 60, false, true) ||
            XaiverCasterLivePolicy.PreferBlackRedDualcast(-1, -1, false, false))
            throw new Exception("RDM long instant casts must balance mana, then favor the missing proc on a tie.");

        foreach(uint level in new uint[]{49,50,67,68,79,80,89,90,96,100})
        foreach(float seconds in new[]{0f,.1f,2.5f,7.5f,8f,10f,12.5f,15f,16f,20f,21f,float.NaN})
        foreach(float gcd in new[]{0f,2.5f,3f,float.NaN})
        foreach(bool committed in new[]{false,true})
        foreach(bool ready in new[]{false,true})
        {
            var slots=3+(level>=68?1:0)+(level>=80?1:0)+(level>=90?1:0);
            var expected=level>=50 && float.IsFinite(seconds) && seconds>0 && seconds<=20.5f &&
                float.IsFinite(gcd) && gcd>0 && gcd<=4 && seconds<=slots*gcd+.2f && !committed && ready;
            if(XaiverCasterLivePolicy.ShouldRescueRedAccelerationBeforeCombo(level,seconds,gcd,committed,ready)!=expected)
                throw new Exception($"RDM expiring Acceleration vs new melee: {level}/{seconds}/{gcd}/{committed}/{ready}");
        }
        foreach(uint level in new uint[]{49,50,87,88,100})
        foreach(int charges in new[]{0,1,2,3})
        foreach(int maximum in new[]{0,1,2,3})
        foreach(bool exactReady in new[]{false,true})
        foreach(bool setup in new[]{false,true})
        foreach(bool legalSpell in new[]{false,true})
        {
            var expected=level>=50 && maximum==(level>=88?2:1) && charges==maximum && exactReady && setup && legalSpell;
            if(XaiverCasterLivePolicy.PreferCappedRedAcceleration(level,charges,maximum,exactReady,setup,legalSpell)!=expected)
                throw new Exception("RDM capped Acceleration priority or contradictory charge/instant permissions");
        }
        Console.WriteLine("PASS: 1920 RDM Acceleration-expiry and 640 charge cap permutations, exact consumer/setup only.");

        if (!XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(.8f, 2.5f) ||
            XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(4, 2.5f) ||
            XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(0, 2.5f) ||
            XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(float.NaN, 2.5f) ||
            XaiverCasterLivePolicy.ShouldRescueRedGrandImpact(1, float.NaN))
            throw new Exception("RDM must only rescue Grand Impact with a valid imminent deadline.");
        if (!XaiverCasterLivePolicy.RescueBlackCappedPolyglot(80,2,1000,true,true,false,0,5000,2.9f,2500) ||
            !XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,3,1000,true,false,true,0,5000,2.9f,2500) ||
            XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,2,1000,true,true,false,0,5000,2.9f,2500) ||
            XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,3,0,true,true,false,0,5000,2.9f,2500) ||
            XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,3,2500,true,true,false,0,5000,2.9f,2500) ||
            XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,3,1000,true,true,false,0,5000,2.5f,2500) ||
            XaiverCasterLivePolicy.RescueBlackCappedPolyglot(98,3,1000,true,true,false,0,5000,float.NaN,2500))
            throw new Exception("Capped Polyglot rescue cannot trade a safe Thunder refresh for an unknown resource clock.");
        if (XaiverCasterLivePolicy.CanUseBlackAmplifier(true, 2, 3, 500, 1.4f) ||
            XaiverCasterLivePolicy.CanUseBlackAmplifier(true, 0, 1, 0, 1.4f) ||
            !XaiverCasterLivePolicy.CanUseBlackAmplifier(true, 1, 3, 500, 1.4f) ||
            !XaiverCasterLivePolicy.CanUseBlackAmplifier(true, 2, 3, 2800, 1.4f) ||
            XaiverCasterLivePolicy.CanUseBlackAmplifier(true, 3, 3, 2800, 1.4f) ||
            XaiverCasterLivePolicy.CanUseBlackAmplifier(false, 1, 3, 2800, 1.4f))
            throw new Exception("BLM Amplifier wasted the last Polyglot slot or unnecessarily delayed an available slot.");

        if (!XaiverCasterLivePolicy.CanUseRedMovementReprise(76, false, 450, 5, 5) ||
            XaiverCasterLivePolicy.CanUseRedMovementReprise(75, false, 900, 5, 5) ||
            XaiverCasterLivePolicy.CanUseRedMovementReprise(76, true, 900, 5, 5) ||
            XaiverCasterLivePolicy.CanUseRedMovementReprise(76, false, 449, 5, 5) ||
            XaiverCasterLivePolicy.CanUseRedMovementReprise(76, false, 900, 4, 10) ||
            !XaiverCasterActionBindings.MatchesMorph(35, 16528, 112, "Enchanted Reprise") ||
            XaiverCasterActionBindings.MatchesMorph(35, 16529, 112, "Enchanted Reprise"))
            throw new Exception("RDM movement fallback must respect level, movement, gauge, and verified skill identity.");

        var smn = XaiverSummonerQuickPolicy.Toggle(XaiverSummonerQuickOption.PreferGaruda |
            XaiverSummonerQuickOption.SpendResources, XaiverSummonerQuickOption.PreferIfrit);
        if (smn.HasFlag(XaiverSummonerQuickOption.PreferGaruda) ||
            !smn.HasFlag(XaiverSummonerQuickOption.SpendResources) ||
            XaiverSummonerQuickPolicy.PreferredPrimal(smn) != XaiverSummonerPrimal.Ifrit ||
            XaiverSummonerQuickPolicy.MayStartCrimsonCyclone(XaiverSummonerQuickOption.None, 1, true) ||
            !XaiverSummonerQuickPolicy.MayStartCrimsonCyclone(XaiverSummonerQuickOption.CrimsonCyclone, 3, true) ||
            XaiverSummonerQuickPolicy.MayStartCrimsonCyclone(XaiverSummonerQuickOption.CrimsonCyclone, 3.1f, true) ||
            XaiverSummonerQuickPolicy.MayStartCrimsonCyclone(
                XaiverSummonerQuickOption.CrimsonCyclone | XaiverSummonerQuickOption.NoCrimsonGapCloser, 1, true) ||
            !XaiverSummonerQuickPolicy.MaySwiftcast(true, false, false, 3000, 1, 3) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, true, false, 3000, 1, 3) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, false, false, 3000, 1, 1.19f) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, false, true, 3000, 1, 3))
            throw new Exception("Summoner preference toggles must preserve native casting, target, and movement guards.");


        foreach (var (level, single, area, trance) in new (uint, string, string?, string?)[]
        {
            (1, "Ruin", null, null),
            (6, "Ruin", null, "Aethercharge"),
            (26, "Ruin", "Outburst", "Aethercharge"),
            (30, "Ruin II", "Outburst", "Aethercharge"),
            (53, "Ruin II", "Outburst", "Aethercharge"),
            (54, "Ruin III", "Outburst", "Aethercharge"),
            (58, "Ruin III", "Outburst", "Dreadwyrm Trance"),
            (70, "Ruin III", "Outburst", "Summon Bahamut"),
            (74, "Ruin III", "Tri-disaster", "Summon Bahamut"),
            (100, "Ruin III", "Tri-disaster", "Summon Bahamut"),
        })
            if (XaiverCasterLivePolicy.SummonerSingleRoot(level) != single ||
                XaiverCasterLivePolicy.SummonerAreaRoot(level) != area ||
                XaiverCasterLivePolicy.SummonerTranceRoot(level) != trance)
                throw new Exception($"Summoner used the wrong learned roots at synced level {level}.");
        if (!XaiverCasterLivePolicy.SummonerNeedsCarbuncle(false, 0, 0, 0, false) ||
            XaiverCasterLivePolicy.SummonerNeedsCarbuncle(true, 0, 0, 0, false) ||
            XaiverCasterLivePolicy.SummonerNeedsCarbuncle(false, 1, 0, 0, false) ||
            XaiverCasterLivePolicy.SummonerNeedsCarbuncle(false, 0, 1, 0, false) ||
            XaiverCasterLivePolicy.SummonerNeedsCarbuncle(false, 0, 0, 1, false) ||
            XaiverCasterLivePolicy.SummonerNeedsCarbuncle(false, 0, 0, 0, true) ||
            XaiverCasterLivePolicy.CanRecoverCarbuncle(999, long.MaxValue) ||
            XaiverCasterLivePolicy.CanRecoverCarbuncle(1200, 5999) ||
            !XaiverCasterLivePolicy.CanRecoverCarbuncle(1000, 6000))
            throw new Exception("Summoner repeated Carbuncle or failed to recover a missing pet.");
        if (!XaiverCasterLivePolicy.CanStartSummonerTrance(true, 0, false) ||
            XaiverCasterLivePolicy.CanStartSummonerTrance(false, 0, false) ||
            XaiverCasterLivePolicy.CanStartSummonerTrance(true, 1, false) ||
            XaiverCasterLivePolicy.CanStartSummonerTrance(true, 0, true))
            throw new Exception("Start the learned Summoner phase only with the active pet and no prior summon.");
        if (!XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(3.2f, 3000) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(3.1f, 3000) ||
            !XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(.2f, 0) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(0, 0) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(float.NaN, 0))
            throw new Exception("Slipstream must finish before the real Garuda Favor expires, including instant casts.");
        if (!XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(2725, 10, 10, 0) ||
            !XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(2724, 10, 10, 0) ||
            XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(2725, 11, 10, 0) ||
            XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(2725, 0, 0, 0) ||
            XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(4403, 10, 10, 0) ||
            XaiverCasterLivePolicy.IsOwnUntimedSummonerFavor(2725, 10, 10, -1) ||
            !XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(0, 3500, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(0, -1, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(0, 10001, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(-1, 0, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerSlipstream(3.1f, 3000, true) ||
            !XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(0, 2499, true) ||
            XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(0, 2500, true) ||
            XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(0, -1, true) ||
            !XaiverSummonerQuickPolicy.MaySwiftcast(true, false, false, 3000, 1, 0, true) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, false, true, 3000, 1, 0, true) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, false, false, 0, 1, 0, true) ||
            XaiverSummonerQuickPolicy.MaySwiftcast(true, false, false, 3000, 0, 0, true))
            throw new Exception("Only observed own permanent SMN favors may bypass the finite deadline; cast and bounded hold still apply.");
        if (!XaiverCasterLivePolicy.IsExactForm("Paradox", "Paradox") ||
            XaiverCasterLivePolicy.IsExactForm("Fire", "Paradox") ||
            XaiverCasterLivePolicy.IsExactForm("Redoublement", "Enchanted Redoublement") ||
            !XaiverCasterLivePolicy.IsExactForm("Enchanted Zwerchhau", "Enchanted Zwerchhau") ||
            XaiverCasterLivePolicy.IsExactForm(null, "Starry Muse"))
            throw new Exception("Verified spell/weapon/buff morphs may not fall back to unchanged native roots.");
        if (!XaiverCasterLivePolicy.CanDrawPictoMotif(false, false, false, 0) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(false, false, false, 3000) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(true, true, false, 0) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(true, false, true, 0) ||
            !XaiverCasterLivePolicy.IsPictoCreatureMuseForm("Fanged Muse") ||
            XaiverCasterLivePolicy.IsPictoCreatureMuseForm("Living Muse"))
            throw new Exception("Allow a verified instant moving motif only outside burst and require real canvas Muse forms.");
        if (XaiverCasterLivePolicy.CanBeginCast(2500, false) || !XaiverCasterLivePolicy.CanBeginCast(0, false) ||
            !XaiverCasterLivePolicy.CanBeginCast(2500, true) || XaiverCasterLivePolicy.CanBeginCast(-1, true))
            throw new Exception("Caster moving/invalid readiness was not rejected.");
        if (!XaiverRedMageQuickPolicy.MayCloseGap(10, true, true, true, false, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(3, true, true, true, false, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(15.1f, true, true, true, false, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(10, false, true, true, false, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(10, true, false, true, false, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(10, true, true, true, true, false) ||
            XaiverRedMageQuickPolicy.MayCloseGap(10, true, true, true, false, true) ||
            !XaiverRedMageQuickPolicy.InOpener(8000, false) ||
            XaiverRedMageQuickPolicy.InOpener(8001, false) ||
            XaiverRedMageQuickPolicy.InOpener(1000, true) ||
            XaiverRedMageQuickPolicy.CanSetupInstant(false, false, true, false) ||
            !XaiverRedMageQuickPolicy.CanSetupInstant(false, false, false, false) ||
            XaiverRedMageQuickPolicy.MaySpendManafication(true, false, false, false, true) ||
            !XaiverRedMageQuickPolicy.MaySpendManafication(false, false, false, false, true))
            throw new Exception("Red Mage quick toggles must leave existing procs, targets and combo ownership intact.");

        if (!XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 3) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 3.1f) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(49, 50, 0) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, float.NaN))
            throw new Exception("Red Mage physical range or resource gates regressed.");
        if (!XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 8f, area: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 8.1f, area: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 8f, area: false))
            throw new Exception("RDM must distinguish aimed AoE melee range from single-target range.");
        if (!XaiverCasterLivePolicy.CanBeginRedMelee(0, 0, 25f, swordplay: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(0, 0, 25.1f, swordplay: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(0, 0, 25f, swordplay: true, extendedRange: false) ||
            !XaiverCasterLivePolicy.CanBeginRedMelee(50, 50, 25f, extendedRange: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(49, 50, 25f, extendedRange: true) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(0, 0, 8.1f, area: true, swordplay: true))
            throw new Exception("Swordplay removes the mana cost and extends the single-target combo only.");
        if (!XaiverCasterLivePolicy.CanSpendSubtractivePalette(25, true, false, false) ||
            !XaiverCasterLivePolicy.CanSpendSubtractivePalette(50, false, false, false) ||
            XaiverCasterLivePolicy.CanSpendSubtractivePalette(49, false, false, false) ||
            XaiverCasterLivePolicy.CanSpendSubtractivePalette(100, true, true, false) ||
            XaiverCasterLivePolicy.CanSpendSubtractivePalette(100, true, false, true))
            throw new Exception("Palette must respect the free proc and not overwrite unspent resources.");
        if (!XaiverCasterLivePolicy.ShouldPrepareManafication(true, false, false, false, false, false, true) ||
            XaiverCasterLivePolicy.ShouldPrepareManafication(true, false, true, false, false, false, true) ||
            XaiverCasterLivePolicy.ShouldPrepareManafication(true, false, false, true, false, false, true) ||
            XaiverCasterLivePolicy.ShouldPrepareManafication(true, true, false, false, true, false, true) ||
            XaiverCasterLivePolicy.ShouldPrepareManafication(true, false, false, false, false, true, true) ||
            !XaiverCasterLivePolicy.ShouldPrepareManafication(false, true, false, false, false, true, true))
            throw new Exception("Manafication must prepare or extend burst without canceling a combo or wasting a proc.");
        // A fresh party buff may pair with a genuinely selectable Manafication.
        // With low mana or an unavailable/disabled/locked native row, it must not
        // sit idle for six seconds (including after intermittent readiness).
        foreach (var age in new long[] { 0, 100, 2500, 5999, 6000, 12000 })
            if (XaiverCasterLivePolicy.ShouldHoldRedEmbolden(age, false, false, false, manaficationReady: false))
                throw new Exception("Unavailable Manafication must never hold a ready Embolden.");
        if (!XaiverCasterLivePolicy.ShouldHoldRedEmbolden(0, false, false, false, true) ||
            !XaiverCasterLivePolicy.ShouldHoldRedEmbolden(5999, false, false, false, true) ||
            XaiverCasterLivePolicy.ShouldHoldRedEmbolden(6000, false, false, false, true) ||
            XaiverCasterLivePolicy.ShouldHoldRedEmbolden(-1, false, false, false, true) ||
            XaiverCasterLivePolicy.ShouldHoldRedEmbolden(100, true, false, false, true) ||
            XaiverCasterLivePolicy.ShouldHoldRedEmbolden(100, false, true, false, true) ||
            XaiverCasterLivePolicy.ShouldHoldRedEmbolden(100, false, false, true, true) ||
            XaiverCasterLivePolicy.ShouldSpendPrefulgence(6.1f, false) ||
            !XaiverCasterLivePolicy.ShouldSpendPrefulgence(6f, false) ||
            !XaiverCasterLivePolicy.ShouldSpendPrefulgence(20f, true) ||
            XaiverCasterLivePolicy.ShouldSpendPrefulgence(0, true))
            throw new Exception("Do not hold a ready burst or finisher indefinitely.");
        if (!XaiverCasterLivePolicy.CanDrawPictoMotif(true, false, false) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(true, true, false) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(true, false, true) ||
            XaiverCasterLivePolicy.CanDrawPictoMotif(false, false, false) ||
            !XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(8, 1000) ||
            XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(8, 2500) ||
            XaiverCasterLivePolicy.ShouldHoldSummonForSlipstream(3.5f, 0))
            throw new Exception("Do not redraw during PCT burst or indefinitely protect expired Summoner favor.");
        if (XaiverCasterLivePolicy.CanRecoverCarbuncle(999, long.MaxValue) ||
            XaiverCasterLivePolicy.CanRecoverCarbuncle(1000, 5999) ||
            !XaiverCasterLivePolicy.CanRecoverCarbuncle(1000, 6000))
            throw new Exception("Only recover a persistently absent pet, with a repeat backoff.");
        if (!XaiverCasterLivePolicy.CanBridgeBlackFlareStar(1600, 0, 3) ||
            XaiverCasterLivePolicy.CanBridgeBlackFlareStar(2400, 3, 3) ||
            XaiverCasterLivePolicy.CanBridgeBlackFlareStar(1600, 0, 5) ||
            XaiverCasterLivePolicy.CanBridgeBlackFlareStar(799, 0, 3) ||
            XaiverCasterLivePolicy.CanBridgeBlackFlareStar(1600, 0, 2))
            throw new Exception("Flare should bridge to six Soul only when Fire IVs cannot afford to do so.");
        var flareTarget = new Vector2(10, 0);
        XaiverAoeEnemy[] flarePack = [new(1, flareTarget), new(2, new(11, 0)), new(3, new(12, 0))];
        if (XaiverOffensiveAoePolicy.Allows(162, Vector2.Zero, flareTarget, flarePack.AsSpan(0, 1)) ||
            XaiverOffensiveAoePolicy.Allows(162, Vector2.Zero, flareTarget, flarePack.AsSpan(0, 2)) ||
            !XaiverOffensiveAoePolicy.Allows(162, Vector2.Zero, flareTarget, flarePack))
            throw new Exception("A valid Flare Star bridge gauge never authorizes an exact Flare below three enemies.");

        if (XaiverCasterLivePolicy.CanEnterBlackAoeFire(17, 6000, 0) ||
            !XaiverCasterLivePolicy.CanEnterBlackAoeFire(18, 6000, 0) ||
            !XaiverCasterLivePolicy.CanEnterBlackSingleFire(12, 4000, 0, false) ||
            !XaiverCasterLivePolicy.CanEnterBlackSingleFire(17, 4000, 0, false) ||
            XaiverCasterLivePolicy.CanEnterBlackSingleFire(17, 3999, 0, false))
            throw new Exception("BLM uses the single Fire transition threshold only before Fire II becomes eligible.");
        if (!XaiverCasterLivePolicy.CanContinueRedAoe(2, false, 8f) ||
            !XaiverCasterLivePolicy.CanContinueRedAoe(0, true, 8f) ||
            XaiverCasterLivePolicy.CanContinueRedAoe(0, false, 8f) ||
            XaiverCasterLivePolicy.CanContinueRedAoe(3, true, 8f) ||
            XaiverCasterLivePolicy.CanContinueRedAoe(1, true, 8.1f))
            throw new Exception("RDM may continue an adjusted AoE combo at native range, not reset a finished combo.");
        if (!XaiverCasterLivePolicy.CanEnterBlackAoeFire(100, 2400, 1) ||
            XaiverCasterLivePolicy.CanEnterBlackAoeFire(100, 2399, 3) ||
            XaiverCasterLivePolicy.CanEnterBlackAoeFire(100, 10000, 0) ||
            !XaiverCasterLivePolicy.CanEnterBlackAoeFire(50, 3800, 0) ||
            XaiverCasterLivePolicy.CanEnterBlackAoeFire(50, 3799, 0) ||
            !XaiverCasterLivePolicy.CanEnterBlackAoeFire(25, 3000, 0))
            throw new Exception("BLM should not leave Ice without the available MP and level-appropriate Hearts.");
        // AE 1.4.0 follow-up uses floor(34% * current MP), measured on its CN
        // level-100 dummy. The official action tooltip says one-third reduction,
        // not its integer rounding. Preserve the conservative TW Ice exit gate
        // while the boundary is still unverified against native TW gauge traces.
        foreach (var (mp, expectedCnRemainder, conservativeTwGate) in new[]
            { (2352, 799, false), (2353, 800, false), (2382, 809, false),
              (2399, 815, false), (2400, 816, true), (2500, 850, true) })
            if (mp * 34 / 100 != expectedCnRemainder ||
                XaiverCasterLivePolicy.CanEnterBlackAoeFire(100, mp, 3) != conservativeTwGate)
                throw new Exception("BLM low-MP boundary must not silently adopt unverified rounding.");
        if (XaiverCasterLivePolicy.ReadNextMuseCharge(2, 120, 58) != 2 ||
            XaiverCasterLivePolicy.ReadNextMuseCharge(1, 120, 116) != 4 ||
            XaiverCasterLivePolicy.ReadNextMuseCharge(2, 120, 61).HasValue ||
            XaiverCasterLivePolicy.ReadNextMuseCharge(2, float.NaN, 0).HasValue ||
            !XaiverCasterLivePolicy.ShouldDrawMotifForMuse(3000, 4) ||
            XaiverCasterLivePolicy.ShouldDrawMotifForMuse(3000, 4.01f) ||
            XaiverCasterLivePolicy.ShouldDrawMotifForMuse(3000, null))
            throw new Exception("Drawing a motif requires the Muse to be ready or nearly available.");
        if (!XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(58, 60, -1, 0) ||
            !XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0.01f, 4, -1, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0, 4, -1, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0, 0, 4000, 0) ||
            !XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0.01f, 0, 4000, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0.01f, 0, 6000, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(0, 18, -1, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(40, 60, -1, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(58, 60, -1, 10) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(null, 4, -1, 0) ||
            XaiverCasterLivePolicy.ShouldPoolSummonerAetherflow(50, float.NaN, -1, 0))
            throw new Exception("Preserve aligned odd-minute stacks, then spend in buffs without delaying a distant refill.");
        if (!XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(0, 100, true, 0) ||
            !XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(0, 100, false, 5) ||
            XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(0, 5999, false, 0) ||
            !XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(0, 6000, false, 0) ||
            XaiverCasterLivePolicy.ShouldUseSummonerSearingLight(2, 7000, true, 8))
            throw new Exception("Searing Light should prioritize the live burst while bounding unaligned drift.");
        if (XaiverCasterLivePolicy.PreferBlackRedFinisher(60, 55, true, false, false) ||
            !XaiverCasterLivePolicy.PreferBlackRedFinisher(55, 60, false, true, false) ||
            !XaiverCasterLivePolicy.PreferBlackRedFinisher(70, 51, true, false, false) ||
            !XaiverCasterLivePolicy.PreferBlackRedFinisher(60, 55, true, false, true) ||
            !XaiverCasterLivePolicy.PreferBlackRedFinisher(60, 55, false, false, false) ||
            XaiverCasterLivePolicy.PreferBlackRedFinisher(-1, 55, false, true, false))
            throw new Exception("RDM must preserve a proc unless burst/mana balance has priority.");
        if (!XaiverCasterLivePolicy.CanCompleteSummonerCrimsonStrike(3, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerCrimsonStrike(3.1f, true) ||
            XaiverCasterLivePolicy.CanCompleteSummonerCrimsonStrike(2, false) ||
            XaiverCasterLivePolicy.CanCompleteSummonerCrimsonStrike(float.NaN, true) ||
            !XaiverCasterLivePolicy.IsSummonerDemiGcd("Brand of Purgatory") ||
            !XaiverCasterLivePolicy.IsSummonerDemiGcd("Umbral Impulse") ||
            XaiverCasterLivePolicy.IsSummonerDemiGcd("Tri-disaster") ||
            XaiverCasterLivePolicy.IsSummonerDemiGcd("Ruin III") ||
            XaiverCasterLivePolicy.IsSummonerDemiGcd(null))
            throw new Exception("SMN completion and demi lanes require confirmed legal actions.");
        if (!XaiverCasterLivePolicy.ShouldSpendBlackManafont(1599, 0, 5, false) ||
            XaiverCasterLivePolicy.ShouldSpendBlackManafont(1600, 0, 5, false) ||
            XaiverCasterLivePolicy.ShouldSpendBlackManafont(1500, 1, 5, false) ||
            XaiverCasterLivePolicy.ShouldSpendBlackManafont(1500, 0, 5, true) ||
            !XaiverCasterLivePolicy.ShouldSpendBlackManafont(799, 0, 2, true) ||
            XaiverCasterLivePolicy.ShouldSpendBlackManafont(0, 0, 6, false))
            throw new Exception("Manafont should bridge a dry five-Soul ST phase, without bypassing a ready Flare Star.");
        if (!XaiverCasterLivePolicy.ShouldProtectSummonerFurtherRuin(3.5f, false) ||
            !XaiverCasterLivePolicy.ShouldProtectSummonerFurtherRuin(15, true) ||
            XaiverCasterLivePolicy.ShouldProtectSummonerFurtherRuin(3.51f, false) ||
            XaiverCasterLivePolicy.ShouldProtectSummonerFurtherRuin(float.NaN, true))
            throw new Exception("Protect Further Ruin only before expiry or an observed refill overwrite.");
        if (!XaiverCasterLivePolicy.CanBeginRedMelee(20, 20, 3, level: 34) ||
            !XaiverCasterLivePolicy.CanBeginRedMelee(35, 35, 3, level: 49) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(35, 35, 3, level: 50) ||
            XaiverCasterLivePolicy.CanBeginRedMelee(100, 100, 8, area: true, level: 51))
            throw new Exception("Use level-synced RDM combo costs and do not assume AoE is learned.");
        if (XaiverCasterLivePolicy.ReadNextMuseCharge(2, 120, 108, 1) != 12 ||
            !XaiverCasterLivePolicy.ShouldHoldStrikingForStarry(6, 1, 2, 12) ||
            XaiverCasterLivePolicy.ShouldHoldStrikingForStarry(6, 1, 2, 5) ||
            XaiverCasterLivePolicy.ShouldHoldStrikingForStarry(6, 2, 2, null) ||
            XaiverCasterLivePolicy.ShouldHoldStrikingForStarry(null, 1, 2, 12))
            throw new Exception("Only hold Striking Muse for a near Starry with confirmed charge room.");
        if (!XaiverCasterActionBindings.MatchesMorph(25, 25797, 26, "Paradox") ||
            !XaiverCasterActionBindings.MatchesMorph(27, 25808, 69, "Ruby Ruin") ||
            !XaiverCasterActionBindings.MatchesMorph(27, 36994, 28, "Umbral Impulse") ||
            !XaiverCasterActionBindings.MatchesMorph(35, 7527, 112, "Enchanted Riposte") ||
            !XaiverCasterActionBindings.MatchesMorph(35, 45960, 112, "Enchanted Riposte") ||
            !XaiverCasterActionBindings.MatchesMorph(42, 34675, 197, "Starry Muse") ||
            XaiverCasterActionBindings.MatchesMorph(42, 34682, 197, "Star Prism") ||
            XaiverCasterActionBindings.MatchesMorph(35, 27055, 1, "Enchanted Riposte") ||
            XaiverCasterActionBindings.MatchesMorph(35, 45960, 1, "Enchanted Riposte") ||
            XaiverCasterActionBindings.MatchesMorph(42, 45960, 112, "Enchanted Riposte") ||
            XaiverCasterActionBindings.MatchesMorph(27, 36994, 28, "Astral Impulse"))
            throw new Exception("Caster morphs require the pinned PvE job, action ID, category and literal name.");
        if (!XaiverCasterLivePolicy.CanEnterBlackSingleFire(34, 4000, 0, false) ||
            XaiverCasterLivePolicy.CanEnterBlackSingleFire(34, 3999, 0, false) ||
            XaiverCasterLivePolicy.CanEnterBlackSingleFire(100, 7999, 3, true) ||
            XaiverCasterLivePolicy.CanEnterBlackSingleFire(100, 10000, 2, true) ||
            !XaiverCasterLivePolicy.CanEnterBlackSingleFire(100, 8000, 0, false) ||
            !XaiverCasterLivePolicy.CanEnterBlackAoeFire(100, 3800, 0, false))
            throw new Exception("Ice must recover real MP at sync and not stall when heart generation is disabled.");
        if (!XaiverCasterLivePolicy.IsSummonerDemiStart("Summon Phoenix") ||
            XaiverCasterLivePolicy.IsSummonerDemiStart("Aethercharge") ||
            XaiverCasterLivePolicy.IsSummonerDemiStart("Summon Titan II") ||
            !XaiverCasterLivePolicy.CanSpendRedInstantSetup(false, true, 0) ||
            XaiverCasterLivePolicy.CanSpendRedInstantSetup(false, true, 5000) ||
            XaiverCasterLivePolicy.CanSpendRedInstantSetup(false, false, 0))
            throw new Exception("Use actual SMN transforms and RDM adjusted cast time, not a nominal phase.");
        if (!XaiverCasterLivePolicy.IsSelfGroundBuff(25, 3573, "Ley Lines") ||
            !XaiverCasterLivePolicy.IsSelfGroundBuff(42, 34675, "Starry Muse") ||
            XaiverCasterLivePolicy.IsSelfGroundBuff(42, 34675, "Scenic Muse") ||
            XaiverCasterLivePolicy.IsSelfGroundBuff(25, 34675, "Starry Muse"))
            throw new Exception("Only verified zero-range caster ground actions can target the player's location.");
        if (!XaiverCasterLivePolicy.CanSpendBlackFireParadox(100, 9600, 3, 0) ||
            XaiverCasterLivePolicy.CanSpendBlackFireParadox(100, 9599, 3, 0) ||
            XaiverCasterLivePolicy.CanSpendBlackFireParadox(100, 6000, 0, 3) ||
            !XaiverCasterLivePolicy.CanSpendBlackFireParadox(90, 2400, 0, 0) ||
            XaiverCasterLivePolicy.CanSpendBlackFireParadox(89, 10000, 3, 0))
            throw new Exception("Spend Paradox only with a budget for the remaining Fire IVs and Despair.");
        if (!XaiverPictomancerQuickPolicy.PrepareOpener(15_100, 100) ||
            XaiverPictomancerQuickPolicy.PrepareOpener(15_101, 100) ||
            XaiverPictomancerQuickPolicy.PrepareOpener(15_100, -1) ||
            XaiverPictomancerQuickPolicy.PrepareOpener(99, 100))
            throw new Exception("Painter's opener belongs to measured pull, not late activation, recovery or an invalid clock.");

        if (!XaiverPictomancerQuickPolicy.PrepareOpener(15000) ||
            XaiverPictomancerQuickPolicy.PrepareOpener(15001) ||
            !XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, false, false, false, .8f, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, true, false, false, false, .8f, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, true, false, false, .8f, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, false, true, false, .8f, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, false, false, true, .8f, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, false, false, false, null, 1.2f) ||
            XaiverPictomancerQuickPolicy.MaySwiftcastLandscape(true, false, false, false, false, .8f, 1.19f) ||
            !XaiverPictomancerQuickPolicy.PreferHammerNow(true, true, 3, 2.5f) ||
            XaiverPictomancerQuickPolicy.PreferHammerNow(true, true, 2.7f, 2.5f) ||
            !XaiverPictomancerQuickPolicy.PrioritizeSubtractive(XaiverPictomancerQuickOption.SpendPalette, 50, false, false, false) ||
            XaiverPictomancerQuickPolicy.PrioritizeSubtractive(XaiverPictomancerQuickOption.SpendPalette |
                XaiverPictomancerQuickOption.NoSubtractive, 50, false, false, false) ||
            XaiverPictomancerQuickPolicy.PrioritizeSubtractive(XaiverPictomancerQuickOption.SpendResources, 80, false, true, false))
            throw new Exception("Picto controls must honor empty canvases, native weave timing, and pending paint statuses.");

        if (!XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(7.5f, true, 10, 1100) ||
            !XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(1, true, 0, 750) ||
            XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(1, true, 0, 1100) ||
            XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(7.6f, true, 10, 1100) ||
            XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(5, false, 10, 1100) ||
            XaiverCasterLivePolicy.ShouldProtectPictoHyperphantasia(5, true, 4, 1100))
            throw new Exception("Only protect late Hyperphantasia with Inspiration, without sacrificing a near-expiry Hammer.");
        if (!XaiverCasterLivePolicy.IsSummonerTranceActive(58, 10000, true) ||
            !XaiverCasterLivePolicy.IsSummonerTranceActive(69, 10000, true) ||
            !XaiverCasterLivePolicy.IsSummonerTranceActive(70, 10000, true) ||
            XaiverCasterLivePolicy.IsSummonerTranceActive(57, 10000, true) ||
            XaiverCasterLivePolicy.IsSummonerTranceActive(58, 0, true) ||
            XaiverCasterLivePolicy.IsSummonerTranceActive(58, 10000, false))
            throw new Exception("Dreadwyrm Trance morphs must work from 58, but only under a live native trance.");
        if (XaiverCasterLivePolicy.RedJoltRoot(61) != "Jolt" ||
            XaiverCasterLivePolicy.RedJoltRoot(62) != "Jolt II" ||
            XaiverCasterLivePolicy.RedJoltRoot(84) != "Jolt III" ||
            XaiverCasterLivePolicy.RedAreaRoot(14) != null ||
            XaiverCasterLivePolicy.RedAreaRoot(65) != "Scatter" ||
            XaiverCasterLivePolicy.RedAreaRoot(66) != "Impact")
            throw new Exception("RDM uses real learned Jolt and AoE trait breakpoints.");
        if (XaiverCasterLivePolicy.BlackThunderRoot(5, false, true) != null ||
            XaiverCasterLivePolicy.BlackThunderRoot(25, true, true) != null ||
            XaiverCasterLivePolicy.BlackThunderRoot(26, true, true) != "Thunder II" ||
            XaiverCasterLivePolicy.BlackThunderRoot(64, true, true) != "Thunder IV" ||
            XaiverCasterLivePolicy.BlackThunderRoot(92, true, true) != "High Thunder II" ||
            XaiverCasterLivePolicy.BlackThunderRoot(92, false, false) != "Thunder" ||
            XaiverCasterLivePolicy.BlackThunderRoot(92, false, true) != "High Thunder")
            throw new Exception("BLM learned Thunder ranks must respect sync and quest availability.");
    }
}
