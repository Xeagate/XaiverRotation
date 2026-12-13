using System;
using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverLimitedJobResources;

namespace XaiverRotation.SmokeTests;

internal static class XaiverLimitedJobResourceTests
{
    public static void Run()
    {
        static bool Ready(uint _) => true;
        static void Eq(uint want, uint actual)
        {
            if (want != actual) throw new InvalidOperationException($"Limited resources expected {want}; got {actual}.");
        }

        var spells = new uint[XaiverLimitedJobPilot.BlueMageSlotCount];
        spells[0] = XaiverLimitedJobPilot.WaterCannon;
        spells[1] = SongOfTorment;
        spells[2] = Bristle;
        var blue = new BlueState(Mimic.Damage, false, false, false, false, false, 0, 0, false, 100f);
        Eq(Bristle, BlueMage(spells, blue, Ready));
        Eq(Bristle, BlueMage(spells, blue with { BleedSeconds = 3 }, Ready));
        Eq(XaiverLimitedJobPilot.WaterCannon, BlueMage(spells, blue with { BleedSeconds = 3.01f }, Ready));
        Eq(SongOfTorment, BlueMage(spells, blue with { WaxingSeconds = 5.99f }, Ready));
        Eq(Bristle, BlueMage(spells, blue with { WaxingSeconds = 6 }, Ready));
        Eq(SongOfTorment, BlueMage(spells, blue with { Boosted = true }, Ready));
        Eq(0, BlueMage(spells, blue with { Boosted = true, TargetHpPercent = 24.99f }, Ready));
        Eq(XaiverLimitedJobPilot.WaterCannon, BlueMage(spells, blue with { Role = Mimic.Healer }, Ready));
        Eq(XaiverLimitedJobPilot.WaterCannon, BlueMage(spells, blue with { Role = Mimic.Tank }, Ready));
        Eq(0, BlueMage(spells, blue with { Shelled = true }, Ready));
        Eq(0, BlueMage(spells, blue with { Waning = true }, Ready));
        Eq(0, BlueMage(spells, blue with { Role = Mimic.Conflicting }, Ready));
        Eq(0, BlueMage(spells, blue with { BleedSeconds = float.NaN }, Ready));
        Eq(0, BlueMage(spells, blue with { TargetHpPercent = 100.01f }, Ready));
        spells[3] = MortalFlame;
        spells[4] = OffGuard;
        Eq(OffGuard, BlueMage(spells, blue, Ready));
        Eq(MortalFlame, BlueMage(spells, blue with { OffGuardPresent = true }, Ready));
        Eq(Bristle, BlueMage(spells, blue with { OffGuardPresent = true, FlamePresent = true }, Ready));
        Eq(0, BlueMage(spells.AsSpan(0, 23), blue, Ready));

        spells[4] = 0; // off-guard deliberately omitted in this independent burst fixture
        spells[5] = TripleTrident;
        spells[6] = Whistle;
        spells[7] = MatraMagic;
        spells[8] = SharpenedKnife;
        spells[9] = GoblinPunch;
        var manualWaxing = blue with { FlamePresent = true, BleedSeconds = 30 };
        Eq(MatraMagic, BlueMage(spells, manualWaxing with { WaxingSeconds = 3 }, Ready));
        Eq(TripleTrident, BlueMage(spells, manualWaxing with { Role = Mimic.Unset, WaxingSeconds = 5.99f }, Ready));
        Eq(Whistle, BlueMage(spells, manualWaxing with { Role = Mimic.Unset, WaxingSeconds = 6 }, Ready));
        Eq(TripleTrident, BlueMage(spells, manualWaxing with { Harmonized = true }, Ready));
        Eq(0, BlueMage(spells, manualWaxing with { Harmonized = true }, row => row != TripleTrident));
        Eq(0, BlueMage(spells, manualWaxing with { Harmonized = true, WaxingSeconds = 2.99f }, Ready));
        Eq(XaiverLimitedJobPilot.WaterCannon, BlueMage(spells, manualWaxing with { Role = Mimic.Healer, WaxingSeconds = 10 }, Ready));
        Eq(GoblinPunch, BlueMage(spells, manualWaxing with { Role = Mimic.Tank, Guard = true }, Ready));
        Eq(SharpenedKnife, BlueMage(spells, manualWaxing with { TargetStunned = true }, Ready));
        Eq(0, BlueMage(spells, manualWaxing with { Waning = true, TargetStunned = true }, Ready));

        Eq(XaiverLimitedJobPilot.WaterCannon, BlueCommonGcd(spells));
        Eq(0, BlueCommonGcd(spells.AsSpan(0, 23)));
        Eq(LucidDreaming, BlueRecovery(spells, blue, 14, 6000, 10000, false, true, Ready));
        Eq(LucidDreaming, BlueRecovery(spells, blue with { Role = Mimic.Healer }, 80, 0, 10000, false, true, Ready));
        Eq(LucidDreaming, BlueRecovery(spells, blue with { Role = Mimic.Tank, Guard = true }, 80, 4800, 8000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 6001, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 13, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 81, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 0, 0, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 0, 10001, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 10001, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 5000, 10000, true, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 5000, 10000, false, false, Ready));
        Eq(0, BlueRecovery(spells, blue with { Shelled = true }, 14, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue with { WaxingSeconds = 0.01f }, 14, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue with { Waning = true }, 14, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue with { Role = Mimic.Conflicting }, 14, 5000, 10000, false, true, Ready));
        Eq(0, BlueRecovery(spells, blue, 14, 5000, 10000, false, true, _ => false));
        Eq(0, BlueRecovery(new uint[24], blue, 14, 5000, 10000, false, true, Ready));

        var beast = new BeastState(100, 100, 1, 7, 0, 0, Affinity.Volant);
        Eq(AvalancheAxe, BeastGcd(beast, 50, 0, 0, Ready));
        Eq(MistralAxe, BeastGcd(beast with { Heart = Affinity.Rampant }, 50, 0, 0, Ready));
        Eq(SpinningAxe, BeastGcd(beast with { Heart = Affinity.Durant }, 50, 0, 0, Ready));
        Eq(GaleAxe, BeastGcd(beast with { Heart = Affinity.Eldritch }, 50, 0, 0, Ready));
        Eq(XaiverLimitedJobPilot.SmashAxe, BeastGcd(beast with { PlayerTp = 99 }, 50, 0, 0, Ready));
        Eq(AvalancheAxe, BeastGcd(beast with { PlayerTp = 249 }, 50, 0, 0, Ready));
        Eq(XaiverLimitedJobPilot.SmashAxe, BeastGcd(beast with { PlayerTp = 250 }, 50, 0, 0, Ready));
        Eq(AvalancheAxe, BeastGcd(beast with { PlayerTp = 250 }, 49, 0, 0, Ready));
        Eq(XaiverLimitedJobPilot.SmashAxe, BeastGcd(beast, 3, 0, 0, Ready));
        Eq(XaiverLimitedJobPilot.SmashAxe, BeastGcd(beast, 50, 0, 0, row => row != AvalancheAxe));
        Eq(0, BeastGcd(beast with { PlayerTp = 251 }, 50, 0, 0, Ready));
        Eq(0, BeastGcd(beast with { PetRow = 0 }, 50, 0, 0, Ready));
        Eq(0, BeastGcd(beast with { Heart = Affinity.Unknown }, 50, 0, 0, Ready));

        beast = beast with { Heart = Affinity.None };
        Eq(Trick, BeastWeave(beast, 8, true, true, Ready));
        Eq(0, BeastWeave(beast, 7, true, true, Ready));
        Eq(0, BeastWeave(beast, 50, false, true, Ready));
        Eq(0, BeastWeave(beast with { PetRow = 6 }, 50, true, true, Ready));
        Eq(0, BeastWeave(beast with { Battlehorn = 4 }, 50, true, true, Ready));
        Eq(0, BeastWeave(beast with { FamiliarTp = 99 }, 50, true, true, Ready));
        Eq(0, BeastWeave(beast with { PlayerTp = 250 }, 50, true, true, Ready));
        Eq(Rally, BeastWeave(beast with { PlayerTp = 0, Mastered = 1 }, 28, true, true, Ready));
        Eq(0, BeastWeave(beast with { PlayerTp = 1, Mastered = 3 }, 28, true, true, Ready));
        Eq(Rally, BeastWeave(beast with { PlayerTp = 49, Mastered = 2 }, 28, true, true, Ready));
        Eq(0, BeastWeave(beast with { PlayerTp = 0, Mastered = 3 }, 50, true, true,
            row => row == Rally ? throw new Exception("Capped Rally must not reach native readiness.") : true));
        Eq(Rally, BeastWeave(beast with { PlayerTp = 0, Mastered = 3 }, 49, true, true, Ready));
        Eq(Rally, BeastWeave(beast with { PlayerTp = 69, Mastered = 2 }, 50, true, true, Ready));
        Eq(0, BeastWeave(beast with { PlayerTp = 70, Mastered = 2 }, 50, true, true, Ready));
        Eq(RallyingCheer, BeastWeave(beast with { PlayerTp = 70, Mastered = 2, FamiliarTp = 0, Natural = 1 },
            50, true, true, Ready));
        Eq(RallyingCheer, BeastWeave(beast with { FamiliarTp = 0, Natural = 1 }, 40, true, true, Ready));
        Eq(0, BeastWeave(beast with { FamiliarTp = 11, Natural = 3 }, 50, true, true, Ready));
        Eq(0, BeastWeave(beast with { FamiliarTp = 0, Natural = 1 }, 39, true, true, Ready));
        Eq(Trick, BeastWeave(beast with { PetRow = 24 }, 8, true, true, Ready));
        Eq(0, BeastWeave(beast with { PetRow = 24 }, 8, true, false, Ready));
        Eq(0, BeastWeave(beast with { PetRow = 40 }, 8, true, true, Ready));
        Eq(0, BeastWeave(beast with { PetRow = 24, FamiliarTp = 0, Natural = 1 }, 50, true, false, Ready));
        static bool Known(int _) => true;
        byte[] equippedPets = [40, 24, 43];
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 50, 0, false, false, false, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 50, 1, false, true, false, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 50, 0, true, true, false, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 50, 0, false, true, true, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 50, 0, false, true, false, false, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets, 9, 0, false, true, false, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.Summon(equippedPets.AsSpan(0, 2), 50, 0, false, true, false, true, Known, Ready));
        Eq(XaiverLimitedFamiliar.SecondBattlehorn, XaiverLimitedFamiliar.Summon(equippedPets, 10, 0, false, true, false, true, Known, Ready));
        Eq(XaiverLimitedFamiliar.ThirdBattlehorn, XaiverLimitedFamiliar.Summon(equippedPets, 20, 0, false, true, false, true, row => row == 43, Ready));
        Eq(XaiverLimitedFamiliar.ThirdBattlehorn, XaiverLimitedFamiliar.Summon(equippedPets, 20, 0, false, true, false, true, Known, row => row != XaiverLimitedFamiliar.SecondBattlehorn));
        Eq(XaiverLimitedFamiliar.FirstBattlehorn, XaiverLimitedFamiliar.Summon(new byte[] {7, 0, 0}, 1, 0, false, true, false, true, Known, Ready));
        Eq(0, XaiverLimitedFamiliar.SingleTargetTrickRow(20));
        Eq(0, XaiverLimitedFamiliar.SingleTargetTrickRow(1));
        Eq(45029, XaiverLimitedFamiliar.DirectRows(48).Named);
        Eq(0, XaiverLimitedFamiliar.SingleTargetTrickRow(51));
        Eq(49695, XaiverLimitedFamiliar.SingleTargetTrickRow(48));
        if (!CrossesThreshold(1, 99) || !CrossesThreshold(20, 230) ||
            CrossesThreshold(20, 231) || CrossesThreshold(1, 98) ||
            CrossesThreshold(100, 0) || CrossesThreshold(-1, 101))
            throw new InvalidOperationException("Limited-job TP thresholds changed.");
    }
}
