using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTankRotationTests
{
    public static void Run()
    {
        // Four independent explicit preferences; native ON row and actual stance status.
        var selectedStances = new HashSet<uint>();
        (uint Job, uint Action, uint Status, uint Release)[] stances =
        [
            (19, 28, 79, 32065), (21, 48, 91, 32066),
            (32, 3629, 743, 32067), (37, 16142, 1833, 32068)
        ];
        foreach (var (job, action, status, release) in stances)
        {
            if (XaiverTankStancePolicy.For(job) is not { } stance || stance.Action != action || stance.Status != status ||
                XaiverTankStancePolicy.Enabled(job, null) || XaiverTankStancePolicy.Enabled(job, selectedStances))
                throw new Exception("Tank stance row identity and per-job default-off preferences must be exact.");
            selectedStances.Add(job);
            if (!XaiverTankStancePolicy.Enabled(job, selectedStances) ||
                XaiverTankStancePolicy.CanActivate(job, 9, true, false, action, true, false) ||
                XaiverTankStancePolicy.CanActivate(job, 10, false, false, action, true, false) ||
                XaiverTankStancePolicy.CanActivate(job, 10, true, true, action, true, false) ||
                XaiverTankStancePolicy.CanActivate(job, 10, true, false, release, true, false) ||
                XaiverTankStancePolicy.CanActivate(job, 10, true, false, action, false, false) ||
                XaiverTankStancePolicy.CanActivate(job, 10, true, false, action, true, true) ||
                !XaiverTankStancePolicy.CanActivate(job, 10, true, false, action, true, false))
                throw new Exception("Only learned, enabled, native-ready, absent stance ON action may activate.");
        }
        if (XaiverTankStancePolicy.For(20) is not null || XaiverTankStancePolicy.Enabled(20, new HashSet<uint>{20}) ||
            XaiverTankStancePolicy.CanActivate(20, 100, true, false, 28, true, false))
            throw new Exception("Non-tanks must never get stance activation.");
        if (XaiverTankStancePolicy.StandaloneGcdRow(19) != 9 ||
            XaiverTankStancePolicy.StandaloneGcdRow(21) != 31 ||
            XaiverTankStancePolicy.StandaloneGcdRow(32) != 3617 ||
            XaiverTankStancePolicy.StandaloneGcdRow(37) != 16137 ||
            XaiverTankStancePolicy.StandaloneGcdRow(20) != 0 ||
            !XaiverTankStancePolicy.MayRunStandalone(false, false) ||
            XaiverTankStancePolicy.MayRunStandalone(true, false) ||
            XaiverTankStancePolicy.MayRunStandalone(false, true))
            throw new Exception("Standalone stance must have an independent rotation-off path and verified native GCD row.");
        var stanceReceipt = new XaiverTankStanceReceipt();
        stanceReceipt.Observe(123, 19, false);
        stanceReceipt.Accepted(123, 19);
        stanceReceipt.Observe(123, 19, false); // Stale status after reentry: never repeat accepted toggle.
        stanceReceipt.Observe(123, 21, false);
        if (!stanceReceipt.Pending(123, 19) || stanceReceipt.Pending(123, 21))
            throw new Exception("Receipt must survive reentry and isolate jobs.");
        stanceReceipt.Observe(123, 19, true);
        if (stanceReceipt.Pending(123, 19)) throw new Exception("Native stance status should settle receipt.");
        stanceReceipt.Observe(123, 19, false);
        stanceReceipt.Accepted(123, 19);
        stanceReceipt.Observe(456, 19, false);
        if (stanceReceipt.Pending(456, 19)) throw new Exception("Do not reuse old actor receipt.");

        Dictionary<uint, bool> align = new() { [19] = false, [21] = true, [37] = true, [34] = true };
        if (new uint[] { 19, 21, 32, 37 }.Any(job => !XaiverTankBurstPreparation.SixtySecondAlignment(job, null)) ||
            XaiverTankBurstPreparation.SixtySecondAlignment(19, align) ||
            !XaiverTankBurstPreparation.SixtySecondAlignment(21, align) ||
            !XaiverTankBurstPreparation.SixtySecondAlignment(37, align) ||
            !XaiverTankBurstPreparation.SupportsSixtySecondAlignment(32) ||
            !XaiverTankBurstPreparation.SixtySecondAlignment(32, align) ||
            XaiverTankBurstPreparation.SixtySecondAlignment(34, align))
            throw new Exception("60s burst defaults on for all four tanks, preserving explicit per-job overrides.");
        if (!XaiverTankBurstPreparation.HoldForSixtySecondBurst(true, false, 2.9f) ||
            XaiverTankBurstPreparation.HoldForSixtySecondBurst(false, false, 2.9f) ||
            XaiverTankBurstPreparation.HoldForSixtySecondBurst(true, true, 2.9f) ||
            XaiverTankBurstPreparation.HoldForSixtySecondBurst(true, false, 0) ||
            XaiverTankBurstPreparation.HoldForSixtySecondBurst(true, false, 3.1f) ||
            XaiverTankBurstPreparation.HoldForSixtySecondBurst(true, false, float.PositiveInfinity))
            throw new Exception("Only a known upcoming burst within three seconds holds damage weaves.");

        var holy = XaiverPaladinRangedOptions.HolySpirit;
        var shield = XaiverPaladinRangedOptions.ShieldLob;
        var none = XaiverPaladinRangedOptions.None;
        if (XaiverPaladinRangedOptions.Defaults != holy ||
            XaiverPaladinRangedPolicy.Normalize(holy | shield) != holy ||
            XaiverPaladinRangedPolicy.Normalize(shield) != shield ||
            XaiverPaladinRangedPolicy.Normalize(none) != none ||
            XaiverPaladinRangedPolicy.Toggle(holy, shield) != shield ||
            XaiverPaladinRangedPolicy.Toggle(shield, holy) != holy ||
            XaiverPaladinRangedPolicy.Toggle(shield, shield) != none ||
            XaiverPaladinRangedPolicy.Toggle(holy, holy) != none ||
            XaiverPaladinRangedPolicy.Toggle(none, holy) != holy ||
            XaiverPaladinRangedPolicy.Toggle(none, shield) != shield)
            throw new Exception("Paladin ranged backup must preserve exclusive choices and stable old-save defaults.");

        if (XaiverPaladinRangedPolicy.FloatingClick(holy, holy, false) != (none, holy) ||
            XaiverPaladinRangedPolicy.FloatingClick(none, holy, true) != (none, shield) ||
            XaiverPaladinRangedPolicy.FloatingClick(none, shield, false) != (shield, shield) ||
            XaiverPaladinRangedPolicy.FloatingClick(shield, shield, true) != (holy, holy) ||
            XaiverPaladinRangedPolicy.FloatingClick(shield, holy, false) != (none, shield) ||
            XaiverPaladinRangedPolicy.FloatingClick(none, none, false) != (holy, holy))
            throw new Exception("Paladin floating left toggles active, right switches selection without enabling off.");
        // Observed PLD moving at 14.3y: Holy mode must use Shield Lob only
        // if the preferred cast is unavailable and the existing native gates permit it.
        foreach (var mode in new[] { holy, shield, none })
        foreach (var level in new[] { 15, 63, 64, 70, 100 })
        foreach (var moving in new[] { false, true })
        foreach (var castMs in new[] { 0, 1500 })
        foreach (var nativeReady in new[] { false, true })
        {
            var holyLegal = mode == holy && nativeReady && XaiverTankBurstPreparation.MayCastRangedHolySpirit(level,true,14.3f,castMs,!moving);
            var fallback = XaiverPaladinRangedPolicy.MayFallbackToShieldLob(mode,holyLegal);
            if(fallback != (mode != none && !holyLegal)) throw new Exception("PLD ranged motion fallback route mismatch");
            if(mode == holy && moving && castMs>0 && !fallback) throw new Exception("PLD ranged motion gap");
        }
        if (!XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(2.6f, 2.5f) ||
            XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(3.1f, 2.5f) ||
            XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(0, 2.5f) ||
            XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(2, float.NaN))
            throw new Exception("Expiring proc must be observed and bounded by the live GCD.");
        if (!XaiverTankBurstPreparation.MaySpendInfuriate(50, 1, 2, false, true, false, true) ||
            XaiverTankBurstPreparation.MaySpendInfuriate(51, 1, 2, false, true, false, true) ||
            XaiverTankBurstPreparation.MaySpendInfuriate(50, 2, 2, true, false, false, true) ||
            XaiverTankBurstPreparation.MaySpendInfuriate(20, 1, 2, false, false, false, true))
            throw new Exception("Infuriate burst charge or gauge guard regressed.");
        if (!XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 50, 1, 2, 120, 113, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 51, 1, 2, 120, 113, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 20, 0, 2, 120, 113, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 20, 1, 2, 120, 110, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 20, 1, 2, 120, float.NaN, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 20, 1, 2, 120, 113, 2.5f, true, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(70, 20, 1, 2, 120, 113, 2.5f, false, false) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(65, 20, 1, 2, 120, 113, 2.5f, false, true) ||
            XaiverTankBurstPreparation.SyncedWarriorInfuriateChargeAtRisk(72, 20, 1, 2, 120, 113, 2.5f, false, true))
            throw new Exception("Synced WAR charge protection must predict real cap without overflowing gauge or using later-level procs.");
        if (!XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 3, 2.5f, true, false, 50, 10) ||
            !XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 0, 2.5f, true, false, 90, 10) ||
            !XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 0, 2.5f, true, false, 100, 0) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 3, 2.5f, true, true, 50, 10) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 3, 2.5f, true, false, 100, 10) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 3, 2.5f, false, false, 50, 10) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, 8, 2.5f, true, false, 50, 10) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(70, float.NaN, 2.5f, true, false, 50, 10) ||
            XaiverTankBurstPreparation.PreferSyncedWarriorTempestRefresh(71, 3, 2.5f, true, false, 50, 10))
            throw new Exception("Level-70 WAR should refresh Tempest before a paid spender but preserve free stacks and avoid gauge overcap.");
        if (XaiverTankBurstPreparation.NormalCartridgeCapacity(29) != 0 ||
            XaiverTankBurstPreparation.LiveCartridgeCapacity(76, 2, true) != 4 ||
            XaiverTankBurstPreparation.LiveCartridgeCapacity(88, 3, true) != 6 ||
            XaiverTankBurstPreparation.LiveCartridgeCapacity(100, 6, false) != 6 ||
            XaiverTankBurstPreparation.LiveCartridgeCapacity(100, 2, false) != 3 ||
            !XaiverTankBurstPreparation.MayUseBloodfest(100, 3, false) ||
            !XaiverTankBurstPreparation.MayUseBloodfest(76, 2, false) ||
            XaiverTankBurstPreparation.MayUseBloodfest(100, 4, false) ||
            XaiverTankBurstPreparation.MayUseBloodfest(100, 1, true) ||
            XaiverTankBurstPreparation.MayUseBloodfest(75, 1, false))
            throw new Exception("Bloodfest must accept a full normal gauge and stay live through four to six temporary cartridges.");
        if (XaiverTankBurstPreparation.MayStartWarriorBurst(true, false) ||
            !XaiverTankBurstPreparation.MayStartWarriorBurst(true, true) ||
            !XaiverTankBurstPreparation.MayStartWarriorBurst(false, false))
            throw new Exception("WAR should only wait for a buff it can actually apply at this level/configuration.");
        if (XaiverTankBurstPreparation.MayStartSyncedPaladinFightOrFlight(70, 4, true) ||
            !XaiverTankBurstPreparation.MayStartSyncedPaladinFightOrFlight(70, 3, true) ||
            !XaiverTankBurstPreparation.MayStartSyncedPaladinFightOrFlight(70, 4, false) ||
            !XaiverTankBurstPreparation.MayStartSyncedPaladinFightOrFlight(96, 4, true) ||
            !XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, true, false, 40) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, true, false, 29.99f) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, true, false, 54f) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, true, false, float.PositiveInfinity) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(72, true, false, 40) ||
            !XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, true, true, 12) ||
            !XaiverTankBurstPreparation.MayUseSyncedPaladinRequiescat(70, false, false, 0))
            throw new Exception("Level-70 Paladin must preserve the available magic burst without assuming later ranks.");
        if (!XaiverTankBurstPreparation.MayUseSyncedPaladinGoringBlade(70, 3) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinGoringBlade(70, 2) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinGoringBlade(70, 4) ||
            XaiverTankBurstPreparation.MayUseSyncedPaladinGoringBlade(72, 3))
            throw new Exception("Only the proved level-sync three-target Goring lane may override the normal AoE lane.");
        if (!XaiverTankBurstPreparation.MayUseGoringBlade(false, 10, true, 2.5f) ||
            !XaiverTankBurstPreparation.MayUseGoringBlade(false, 2, false, 2.5f) ||
            XaiverTankBurstPreparation.MayUseGoringBlade(false, 10, false, 2.5f) ||
            XaiverTankBurstPreparation.MayUseGoringBlade(false, 0, true, 2.5f) ||
            XaiverTankBurstPreparation.MayUseGoringBlade(true, 2, true, 2.5f))
            throw new Exception("Goring Blade needs a real proc and should not consume the group-mode GCD.");
        if (!XaiverTankBurstPreparation.ShouldApplyDarkside(false, 6000, false, 3000) ||
            !XaiverTankBurstPreparation.ShouldApplyDarkside(false, 0, true, 3000) ||
            XaiverTankBurstPreparation.ShouldApplyDarkside(true, 10000, false, 3000) ||
            XaiverTankBurstPreparation.ShouldApplyDarkside(false, 5999, false, 3000))
            throw new Exception("Initial Darkside must preserve the MP reserve and accept free Dark Arts.");
        if (XaiverTankBurstPreparation.GunbreakerNativeCombo(1) != ("Gnashing Fang", "Savage Claw") ||
            XaiverTankBurstPreparation.GunbreakerNativeCombo(2) != ("Gnashing Fang", "Wicked Talon") ||
            XaiverTankBurstPreparation.GunbreakerNativeCombo(3) != ("Reign of Beasts", "Noble Blood") ||
            XaiverTankBurstPreparation.GunbreakerNativeCombo(4) != ("Reign of Beasts", "Lion Heart") ||
            XaiverTankBurstPreparation.GunbreakerNativeCombo(0) != null ||
            XaiverTankBurstPreparation.GunbreakerNativeCombo(5) != null)
            throw new Exception("Do not conflate the four committed ammo steps or guess a missing chain.");
        if (XaiverTankBurstPreparation.LiveCartridgeCapacity(70, 2, false) != 2 ||
            XaiverTankBurstPreparation.LiveCartridgeCapacity(70, 2, true) != 2 ||
            XaiverTankBurstPreparation.MayUseBloodfest(70, 0, false) ||
            !XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(70, 3, false) ||
            XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(70, 3.01f, false) ||
            XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(70, float.NaN, false) ||
            !XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(70, 4, true) ||
            !XaiverTankBurstPreparation.MayStartSyncedGunbreakerNoMercy(72, 4, false))
            throw new Exception("Lv70 Gunbreaker must not inherit Bloodfest capacity or start a single-target No Mercy from beyond melee.");
        if (!XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(30, 0, false, true) ||
            XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(90, 1, false, true) ||
            XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(90, 0, true, true) ||
            XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(90, 0, false, false) ||
            XaiverTankBurstPreparation.ShouldDelayNoMercyForCartridge(29, 0, false, true))
            throw new Exception("Only wait for the next observed cartridge-generating GCD, never for an assumed chain.");
        if (!XaiverTankBurstPreparation.MayUseRangedAnchor(20, 20, true) ||
            XaiverTankBurstPreparation.MayUseRangedAnchor(20.05f, 20, true) ||
            XaiverTankBurstPreparation.MayUseRangedAnchor(10, 20, false) ||
            XaiverTankBurstPreparation.MayUseRangedAnchor(float.NaN, 20, true))
            throw new Exception("The ranged fallback must not pull an unattacked target or extend native range.");
        if (!XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(2, 3, false, 3, 5) ||
            XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(2, 3, false, 3, float.PositiveInfinity) ||
            XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(2, 3, false, 3, 6) ||
            XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(1, 3, false, 3, 5) ||
            XaiverTankBurstPreparation.ShouldCreateCartridgeSpace(2, 3, true, 3, 5))
            throw new Exception("Bloodfest preparation requires real cooldowns, space to create and no active No Mercy.");

        if (XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(true, true, false, 0) ||
            XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(true, true, false, 12) ||
            !XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(true, true, false, 22) ||
            !XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(true, true, true, 0) ||
            !XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(true, false, false, 0) ||
            XaiverTankBurstPreparation.UseWarriorAreaWhilePreparingTempest(false, true, true, 22))
            throw new Exception("Warrior restores Tempest with an available lane while respecting area mode.");

        if (XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(100, 18f, 2.5f, false, false) ||
            !XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(100, 18f, 2.5f, true, false) ||
            !XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(72, 18f, 2.5f, false, true) ||
            XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(70, 18f, 2.5f, false, true) ||
            !XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(70, 2.6f, 2.5f, false, false) ||
            XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(70, 3f, 2.5f, false, false) ||
            XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(100, 0, 2.5f, true, false) ||
            XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(100, float.NaN, 2.5f, true, true) ||
            XaiverTankBurstPreparation.ShouldSpendPaladinDivineMight(63, 1, 2.5f, true, false))
            throw new Exception("Paladin Holy Spirit should bank Divine Might until a confirmed refresh or the final usable GCD.");
        if (XaiverTankBurstPreparation.ShouldUsePaladinHonorBeforeFightOrFlight(true, false, 14f, 2.5f) ||
            !XaiverTankBurstPreparation.ShouldUsePaladinHonorBeforeFightOrFlight(true, false, 2f, 2.5f) ||
            !XaiverTankBurstPreparation.ShouldUsePaladinHonorBeforeFightOrFlight(true, true, 14f, 2.5f) ||
            !XaiverTankBurstPreparation.ShouldUsePaladinHonorBeforeFightOrFlight(false, false, 14f, 2.5f))
            throw new Exception("Paladin should weave Fight or Flight before honor outside burst unless honor is about to expire.");

        if (!XaiverTankBurstPreparation.MayCastRangedHolySpirit(64, true, 25, 1500, true) ||
            !XaiverTankBurstPreparation.MayCastRangedHolySpirit(100, true, 20, 0, false) ||
            XaiverTankBurstPreparation.MayCastRangedHolySpirit(63, true, 20, 1500, true) ||
            XaiverTankBurstPreparation.MayCastRangedHolySpirit(100, false, 20, 0, true) ||
            XaiverTankBurstPreparation.MayCastRangedHolySpirit(100, true, 20, 1500, false) ||
            XaiverTankBurstPreparation.MayCastRangedHolySpirit(100, true, 25.01f, 0, true))
            throw new Exception("Only a valid in-range, already engaged target may get ranged Holy Spirit; a real cast needs stationary movement.");
        if (XaiverTankBurstPreparation.PreferOrogeny(true, 2) ||
            !XaiverTankBurstPreparation.PreferOrogeny(true, 3) ||
            XaiverTankBurstPreparation.PreferOrogeny(false, 5) ||
            XaiverTankBurstPreparation.MayActivateWarriorBurst(true, .34f) ||
            !XaiverTankBurstPreparation.MayActivateWarriorBurst(true, .36f) ||
            !XaiverTankBurstPreparation.MayActivateWarriorBurst(false, 0))
            throw new Exception("WAR must respect Upheaval's shared cooldown and retain the Inner Release extension only for an observed Tempest.");
        if (XaiverDarkKnightPolicy.PreferAbyssalDrain(true, 2, true) ||
            !XaiverDarkKnightPolicy.PreferAbyssalDrain(true, 3, true) ||
            XaiverDarkKnightPolicy.PreferAbyssalDrain(false, 3, true) ||
            !XaiverDarkKnightPolicy.PreferAbyssalDrain(false, 0, false))
            throw new Exception("DRK must prefer Carve for one/two engaged targets while retaining the legal wider range/sync fallback.");
        if (XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(3, 3, false, 0, 2.5f) ||
            !XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(3, 3, true, 0, 2.5f) ||
            XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(2, 3, true, 0, 2.5f) ||
            !XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(5, 6, false, 5.1f, 2.5f) ||
            XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(5, 6, false, 5.5f, 2.5f) ||
            XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(5, 6, false, 0, 2.5f) ||
            !XaiverTankBurstPreparation.MaySpendGunbreakerOutsideBurst(3, 4, false, 2.2f, 2.5f))
            throw new Exception("GNB must distinguish an actual overflow, an expiring temporary cartridge, and merely being capped.");

        var state = new XaiverTankCombatState(XaiverTankJob.Paladin, true, true, true, true, true,
            true, 50, 100, 1000, 0, false, false, true, false);
        var ready = new HashSet<XaiverTankIntent>(Enum.GetValues<XaiverTankIntent>());
        AssertPlan(state, XaiverTankIntent.HolyCircle, XaiverTankIntent.Sheltron);
        AssertPlan(state with { Gauge = 49, Mp = 999 }, XaiverTankIntent.AreaCombo, XaiverTankIntent.None);
        AssertPlan(state with { HasTarget = false }, XaiverTankIntent.None, XaiverTankIntent.Sheltron);

        var warrior = state with { Job = XaiverTankJob.Warrior, BurstWindow = false, InfuriateAtCap = true };
        AssertPlan(warrior, XaiverTankIntent.BeastAreaSpender, XaiverTankIntent.Infuriate);
        AssertPlan(warrior with { Gauge = 51 }, XaiverTankIntent.BeastAreaSpender, XaiverTankIntent.None);
        AssertPlan(warrior with { Gauge = 0, FreeGaugeSpender = true }, XaiverTankIntent.BeastAreaSpender, XaiverTankIntent.None);

        if (!XaiverDarkKnightPolicy.HasFreeDelirium(true, false, false) ||
            !XaiverDarkKnightPolicy.HasFreeDelirium(false, true, false) ||
            !XaiverDarkKnightPolicy.HasFreeDelirium(false, false, true) ||
            XaiverDarkKnightPolicy.HasFreeDelirium(false, false, false) ||
            !XaiverDarkKnightPolicy.MaySpendBlood(0, true, false, 4, 0) ||
            XaiverDarkKnightPolicy.MaySpendBlood(50, false, false, 4, 30) ||
            !XaiverDarkKnightPolicy.MaySpendBlood(90, false, false, 4, 20) ||
            !XaiverDarkKnightPolicy.MaySpendBlood(50, false, true, 4, 0))
            throw new Exception("Free Delirium starts at zero Blood, while paid spend is reserved only when safe.");
        // Already activated free spender takes priority across 0–3 observed stacks.
        // The level 68–95 ordinary parent keeps its old free behavior; Lv96+
        // requires the actual native morph, not a stale status on a 50-Blood row.
        for (int level=68;level<=100;level++)
        {
            if (!XaiverDarkKnightPolicy.AllowsObservedSpender(level,7392,false,false) ||
                !XaiverDarkKnightPolicy.AllowsObservedSpender(level,7391,false,false) ||
                XaiverDarkKnightPolicy.AllowsObservedSpender(level,7392,true,false)!=(level<96) ||
                XaiverDarkKnightPolicy.AllowsObservedSpender(level,7391,false,true)!=(level<96))
                throw new Exception("Do not pretend an untransformed high-level paid action is free.");
            foreach(var morph in new uint[]{36928,36929,36930,36931})
                if (!XaiverDarkKnightPolicy.AllowsObservedSpender(level,morph,true,true))
                    throw new Exception("Exact native free morph remains available.");
        }
        for (int stacks=0;stacks<=3;stacks++)
        {
            if (XaiverDarkKnightPolicy.MayPrioritizeScorn(true,1f,stacks,20f,2.5f) ||
                XaiverDarkKnightPolicy.MayPrioritizeScorn(true,15f,stacks,20f,2.5f) ||
                !XaiverDarkKnightPolicy.MayPrioritizeScorn(true,15f,stacks,.5f,2.5f) ||
                !XaiverDarkKnightPolicy.MayPrioritizeScorn(false,1f,stacks,1f,2.5f) ||
                XaiverDarkKnightPolicy.MayPrioritizeScorn(true,0f,stacks,.5f,2.5f))
                throw new Exception("Protect actual free candidate/window without inventing a proc or blocking Scorn when free is unavailable.");
        }
        if (XaiverDarkKnightPolicy.MayPrioritizeScorn(true,4f,3,.5f,2.5f) ||
            !XaiverDarkKnightPolicy.MayPrioritizeScorn(true,4f,1,.5f,2.5f) ||
            XaiverDarkKnightPolicy.MayPrioritizeScorn(true,4f,2,.5f,2.5f))
            throw new Exception("Scorn only preempts when every remaining free stack still fits.");
        var drkFree = state with { Job=XaiverTankJob.DarkKnight,Gauge=0,FreeGaugeSpender=true,ReservedMp=3000,Mp=0 };
        AssertPlan(drkFree,XaiverTankIntent.Quietus,XaiverTankIntent.None);
        AssertPlan(drkFree with { AreaMode=false },XaiverTankIntent.Bloodspiller,XaiverTankIntent.None);
        AssertPlan(drkFree with { AreaMode=false,GcdReady=false },XaiverTankIntent.None,XaiverTankIntent.None);
        if (XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(70, 70, true) ||
            !XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(70, 80, true) ||
            !XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(70, 100, true) ||
            XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(70, 100, false) ||
            XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(67, 100, true) ||
            XaiverDarkKnightPolicy.DelaySyncedDeliriumForBloodRoom(80, 100, true))
            throw new Exception("Synced Delirium should only defer for one legal paid spender to protect three Blood Weapon gains.");
        if (XaiverDarkKnightPolicy.MitigationReserve(69) != 0 || XaiverDarkKnightPolicy.MitigationReserve(70) != 3000 ||
            !XaiverDarkKnightPolicy.MaySpendMp(3000, 0, false, false, 0, 5, 0) ||
            XaiverDarkKnightPolicy.MaySpendMp(3000, 3000, false, true, 0, 5, 0) ||
            !XaiverDarkKnightPolicy.MaySpendMp(3000, 3000, true, true, 20, 5, 0) ||
            XaiverDarkKnightPolicy.MaySpendMp(8000, 3000, false, false, 30, 5, 600) ||
            !XaiverDarkKnightPolicy.MaySpendMp(9800, 3000, false, false, 30, 5, 600))
            throw new Exception("Darkside, imminent MP overcap, and level-synced mitigation reserves must remain independent.");
        // At sync 70, being eligible for the quest is not proof of possessing the action.
        var unlearnedTbn = XaiverDarkKnightPolicy.MitigationReserve(70, defensiveQuestUnlocked: false);
        var learnedTbn = XaiverDarkKnightPolicy.MitigationReserve(70, defensiveQuestUnlocked: true);
        var uncertainTbn = XaiverDarkKnightPolicy.MitigationReserve(70, defensiveQuestUnlocked: null);
        if (unlearnedTbn != 0 || learnedTbn != 3000 || uncertainTbn != 3000 ||
            !XaiverDarkKnightPolicy.MaySpendMp(3000, unlearnedTbn, false, false, 0, float.PositiveInfinity, 0) ||
            XaiverDarkKnightPolicy.MaySpendMp(5999, learnedTbn, false, false, 0, float.PositiveInfinity, 0) ||
            !XaiverDarkKnightPolicy.MaySpendMp(6000, learnedTbn, false, false, 0, float.PositiveInfinity, 0) ||
            !XaiverDarkKnightPolicy.MaySpendMp(0, uncertainTbn, true, true, 20, float.PositiveInfinity, 0))
            throw new Exception("Synced DRK level 70 must spend legal Edge with confirmed unlearned TBN and protect learned/unknown defenses.");
        // Manual choice is independent of automatic-defense state. Only a
        // verified current TBN need is a dynamic reserve in the dump strategy.
        var manualOff = XaiverDarkKnightPolicy.MitigationReserve(100, true, manualReserve: false);
        var demand = XaiverDarkKnightPolicy.MitigationReserve(100, true, manualReserve: false, confirmedTbnDemand: true);
        if (manualOff != 0 || demand != 3000 ||
            XaiverDarkKnightPolicy.ReserveEnabled(false) || !XaiverDarkKnightPolicy.ReserveEnabled(true) ||
            XaiverDarkKnightPolicy.MitigationReserve(69, true, false, true) != 0 ||
            XaiverDarkKnightPolicy.MitigationReserve(70, false, false, true) != 0 ||
            XaiverDarkKnightPolicy.MitigationReserve(70, null, false, true) != 0 ||
            XaiverDarkKnightPolicy.MitigationReserve(70, null, true, false) != 3000 ||
            !XaiverDarkKnightPolicy.MaySpendMp(3000, manualOff, false, true, 0, 5, 0) ||
            XaiverDarkKnightPolicy.MaySpendMp(3000, demand, false, true, 0, 5, 0) ||
            !XaiverDarkKnightPolicy.MaySpendMp(6000, demand, false, true, 0, 5, 0) ||
            !XaiverDarkKnightPolicy.MaySpendMp(0, demand, true, true, 0, 5, 0))
            throw new Exception("DRK manual reserve independent, dynamic exact TBN only, preserve free Dark Arts.");
        if (!XaiverDarkKnightPolicy.TbnDemandWindow(1000,6000,1000,true,true,false,false) ||
            !XaiverDarkKnightPolicy.TbnDemandWindow(1000,1600,1000,true,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,6001,1000,true,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,1599,1000,true,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,999,1000,true,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,5000,4500,true,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,5000,1000,false,true,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,5000,1000,true,false,false,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,5000,1000,true,true,true,false) ||
            XaiverDarkKnightPolicy.TbnDemandWindow(1000,5000,1000,true,true,false,true))
            throw new Exception("Unverified, blocked, covered, far, expired, and too-late native events must not reserve MP.");
        if (!XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,3.001f,false,false) ||
            !XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,4f,false,false) ||
            !XaiverDarkKnightPolicy.MayUseUnmend(15,true,true,20f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,3f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,20.001f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,float.NaN,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(14,true,true,10f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,false,true,10f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,false,10f,false,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,4f,true,false) ||
            XaiverDarkKnightPolicy.MayUseUnmend(70,true,true,4f,false,true))
            throw new Exception("Unmend gap uses a learned, ready GCD on engaged enemy only without replacing legal melee/AOE.");
        if (XaiverDarkKnightPolicy.MaySpendShadowbringer(1, 2, false, 15) ||
            !XaiverDarkKnightPolicy.MaySpendShadowbringer(2, 2, false, 15) ||
            !XaiverDarkKnightPolicy.MaySpendShadowbringer(1, 2, true, 15) ||
            !XaiverDarkKnightPolicy.MaySpendShadowbringer(1, 2, false, 90))
            throw new Exception("Shadowbringer should bank a lone charge only while a measured burst is too close to recharge.");
        // At 70 the base Flood is a forward line, while the starter is self-centered.
        // The same guarded footprint is used for CandidateAllowed and submission.
        var actorCenter = System.Numerics.Vector2.Zero;
        var aimedCenter = new System.Numerics.Vector2(3, 0);
        XaiverAoeEnemy[] splitDrkPack = [new(1, aimedCenter), new(2, new(0, 3)), new(3, new(-3, 0))];
        XaiverAoeEnemy[] linedDrkPack = [new(1, aimedCenter), new(2, new(4, 1)), new(3, new(5, -1))];
        if (!XaiverOffensiveAoePolicy.Allows(3621, actorCenter, aimedCenter, splitDrkPack) ||
            XaiverOffensiveAoePolicy.Allows(16466, actorCenter, aimedCenter, splitDrkPack) ||
            !XaiverOffensiveAoePolicy.Allows(16466, actorCenter, aimedCenter, linedDrkPack))
            throw new Exception("Synced DRK must pick Edge for a spread pack and permit Flood only with three actual aligned targets.");
        var darkKnight = state with { Job = XaiverTankJob.DarkKnight, SelfMitigationNeeded = false, Mp = 5999, ReservedMp = 3000 };
        AssertPlan(darkKnight, XaiverTankIntent.Quietus, XaiverTankIntent.None);
        AssertPlan(darkKnight with { Gauge = 49, Mp = 6000 }, XaiverTankIntent.AreaCombo, XaiverTankIntent.Flood);
        AssertPlan(darkKnight with { Mp = 0, DarkArts = true }, XaiverTankIntent.Quietus, XaiverTankIntent.Flood);
        AssertPlan(darkKnight with { SelfMitigationNeeded = true }, XaiverTankIntent.Quietus, XaiverTankIntent.TheBlackestNight);

        if (!XaiverTankBurstPreparation.HoldGunbreakerBloodfest(true, false, 0) ||
            !XaiverTankBurstPreparation.HoldGunbreakerBloodfest(true, false, 5) ||
            XaiverTankBurstPreparation.HoldGunbreakerBloodfest(true, true, 0) ||
            XaiverTankBurstPreparation.HoldGunbreakerBloodfest(false, false, 0) ||
            XaiverTankBurstPreparation.HoldGunbreakerBloodfest(true, false, 5.01f) ||
            XaiverTankBurstPreparation.HoldGunbreakerBloodfest(true, false, float.PositiveInfinity))
            throw new Exception("Bloodfest alignment must wait only for a near, enabled, not-yet-active No Mercy.");
        if (!XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(true, 1, true, 5.01f) ||
            !XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(true, 1, false, float.PositiveInfinity) ||
            XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(true, 1, true, 5) ||
            XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(false, 3, false, 40) ||
            XaiverTankBurstPreparation.SpendGunbreakerCartridgesEarly(true, 0, true, 40))
            throw new Exception("Optional early cartridge spend must not put the next No Mercy in a resource hole.");

        if (!XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(90, 1, true, 6, 2.5f, 0) ||
            !XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(100, 1, true, 6, 2.5f, 2) ||
            XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(89, 1, true, 6, 2.5f, 0) ||
            XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(90, 1, false, 6, 2.5f, 0) ||
            XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(90, 1, true, 2.8f, 2.5f, 0) ||
            XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(90, 1, true, 6, 2.5f, 3) ||
            XaiverTankBurstPreparation.KeepGunbreakerCartridgeForDoubleDown(90, 2, true, 6, 2.5f, 0))
            throw new Exception("Gunbreaker only banks the last cartridge when the next combo safely enables Double Down inside No Mercy.");
        if (!XaiverTankBurstPreparation.UseGunbreakerContinuationBeforeGcd(false, true, true) ||
            !XaiverTankBurstPreparation.UseGunbreakerContinuationBeforeGcd(true, false, true) ||
            XaiverTankBurstPreparation.UseGunbreakerContinuationBeforeGcd(false, false, true) ||
            XaiverTankBurstPreparation.UseGunbreakerContinuationBeforeGcd(true, false, false))
            throw new Exception("A lost weave can recover a native-ready Continuation before the next weaponskill, without bypassing a closed weave.");
        if (!XaiverTankBurstPreparation.PreferGunbreakerFatedCircle(96, true, true) ||
            XaiverTankBurstPreparation.PreferGunbreakerFatedCircle(70, true, true) ||
            XaiverTankBurstPreparation.PreferGunbreakerFatedCircle(100, false, true) ||
            XaiverTankBurstPreparation.PreferGunbreakerFatedCircle(100, true, false))
            throw new Exception("An eligible high-level area spender must not be preempted by a fresh single-target Gnashing Fang.");

        if (!XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(2, 2, 60, 60, 2.5f) ||
            !XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(1, 2, 60, 57.5f, 2.5f) ||
            XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(1, 2, 60, 56, 2.5f) ||
            XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(0, 2, 60, 57.5f, 2.5f) ||
            XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(1, 1, 30, 30, 2.5f) ||
            XaiverTankBurstPreparation.GunbreakerFangChargeAtRisk(1, 2, 60, float.NaN, 2.5f))
            throw new Exception("Gnashing Fang charge pressure must precede overcap without consuming unavailable charges.");

        var gunbreaker = state with { Job = XaiverTankJob.Gunbreaker, Gauge = 2, GaugeCapacity = 3 };
        AssertPlan(gunbreaker, XaiverTankIntent.DoubleDown, XaiverTankIntent.Continuation);
        AssertPlan(gunbreaker with { Gauge = 6, GaugeCapacity = 6 }, XaiverTankIntent.DoubleDown, XaiverTankIntent.Continuation);
        AssertPlan(gunbreaker with { Gauge = 1 }, XaiverTankIntent.GnashingFang, XaiverTankIntent.Continuation);
        AssertPlan(gunbreaker with { Gauge = 0, GcdReady = false, CanWeave = false }, XaiverTankIntent.None, XaiverTankIntent.None);
        ready.Remove(XaiverTankIntent.Continuation);
        AssertPlan(gunbreaker with { Gauge = 3, BurstWindow = false }, XaiverTankIntent.FatedCircle, XaiverTankIntent.NoMercy);
        ready.Remove(XaiverTankIntent.NoMercy);
        AssertPlan(gunbreaker with { Gauge = 3, BurstWindow = false, GunbreakerCartridgePressure = false }, XaiverTankIntent.AreaCombo, XaiverTankIntent.None);
        AssertPlan(gunbreaker with { Gauge = 5, GaugeCapacity = 6, BurstWindow = false, GunbreakerCartridgePressure = true }, XaiverTankIntent.FatedCircle, XaiverTankIntent.None);
        AssertPlan(gunbreaker with { InCombat = false }, XaiverTankIntent.None, XaiverTankIntent.None);

        // Fated Circle/Double Down don't exist at 70. A real AoE pull still generates
        // cartridges with Demon Slaughter, and uses the available single-target spends.
        ready.Remove(XaiverTankIntent.FatedCircle);
        ready.Remove(XaiverTankIntent.DoubleDown);
        var syncedGunbreaker = gunbreaker with { Gauge = 2, GaugeCapacity = 2, BurstWindow = false };
        AssertPlan(syncedGunbreaker with { GunbreakerCartridgePressure = false }, XaiverTankIntent.AreaCombo, XaiverTankIntent.None);
        AssertPlan(syncedGunbreaker with { GunbreakerCartridgePressure = true }, XaiverTankIntent.BurstStrike, XaiverTankIntent.None);
        AssertPlan(syncedGunbreaker with { BurstWindow = true }, XaiverTankIntent.GnashingFang, XaiverTankIntent.None);
        ready.Remove(XaiverTankIntent.GnashingFang);
        AssertPlan(syncedGunbreaker with { AreaMode = false, BurstWindow = true }, XaiverTankIntent.BurstStrike, XaiverTankIntent.None);


        void AssertPlan(XaiverTankCombatState snapshot, XaiverTankIntent gcd, XaiverTankIntent offGcd)
        {
            if (XaiverTankRotation.Evaluate(snapshot, ready) != new XaiverTankPlan(gcd, offGcd))
                throw new Exception($"Unexpected tank plan for {snapshot}.");
        }
    }
}
