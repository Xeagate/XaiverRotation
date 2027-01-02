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
        Eq(SongOfTorment, BlueMage(spells, blue with { CurrentMp=999 }, Ready));
        Eq(Bristle, BlueMage(spells, blue with { CurrentMp=1000 }, Ready));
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
        Eq(MortalFlame, BlueMage(spells, blue, Ready));
        Eq(OffGuard, BlueOffGuard(spells, blue, true, false, 1.9f, 1000, Ready));
        Eq(0, BlueOffGuard(spells, blue, true, false, 1.8f, 1000, Ready));
        Eq(MortalFlame, BlueMage(spells, blue with { OffGuardPresent = true }, Ready));
        Eq(Bristle, BlueMage(spells, blue with { OffGuardPresent = true, FlamePresent = true }, Ready));
        Eq(0, BlueMage(spells.AsSpan(0, 23), blue, Ready));

        spells[4] = 0; // off-guard deliberately omitted in this independent burst fixture
        spells[5] = TripleTrident;
        spells[6] = Whistle;
        spells[7] = MatraMagic;
        spells[8] = SharpenedKnife;
        spells[9] = GoblinPunch;
        spells[10] = MoonFlute;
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

        // Substantial partial spellbooks using real action rows, no default loadout assumed.
        var partial = new uint[24];
        partial[0] = BloodDrain;
        Eq(BloodDrain, BlueMage(partial, blue with { CurrentMp=5000 }, Ready));
        Eq(0, BlueMage(partial, blue with { CurrentMp=5001 }, Ready));
        Eq(0, BlueMage(partial, blue with { CurrentMp=4000, WaxingSeconds=5 }, Ready));
        Eq(0, BlueMage(partial, blue with { CurrentMp=4000, Boosted=true }, Ready));
        Eq(0, BlueMage(partial, blue with { CurrentMp=4000 }, _ => false));
        partial[0] = GoblinPunch;
        Eq(GoblinPunch, BlueMage(partial, blue, Ready));
        Eq(0, BlueMage(partial, blue, _ => false));
        Eq(0, BlueMage(partial, blue with { ManualChannel=true }, Ready));
        partial[1] = XaiverLimitedJobPilot.WaterCannon;
        Eq(XaiverLimitedJobPilot.WaterCannon, BlueMage(partial, blue, Ready));
        Eq(GoblinPunch, BlueMage(partial, blue, row => row != XaiverLimitedJobPilot.WaterCannon));
        partial[0] = 0;
        partial[1] = Reflux;
        Eq(Reflux, BlueMage(partial, blue, Ready)); // original .483 had no candidate
        partial[2] = AbyssalTransfixion;
        Eq(AbyssalTransfixion, BlueMage(partial, blue, row => row != Reflux));
        partial[3] = SharpenedKnife;
        Eq(SharpenedKnife, BlueMage(partial, blue, Ready));
        partial[4] = XaiverLimitedJobPilot.SonicBoom;
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(partial, blue, Ready));
        Eq(SharpenedKnife, BlueMage(partial, blue with { TargetStunned = true }, Ready));
        Eq(0, BlueMage(partial, blue with { Harmonized = true }, Ready));
        Eq(0, BlueMage(partial, blue with { Boosted = true }, Ready));
        Eq(0, BlueMage(partial, blue, _ => false));
        partial[5] = BloodDrain;
        Eq(BloodDrain, BlueMage(partial, blue with { CurrentMp = 2000 }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(partial, blue with { CurrentMp = 2001 }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(partial, blue with { CurrentMp = 2000, WaxingSeconds=4 }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(partial, blue with { CurrentMp = 2000 }, row=>row != BloodDrain));
        Eq(BloodDrain, BlueMage(partial, blue with { CurrentMp = 1600, MaxMp=8000, Role=Mimic.Healer }, Ready));
        Eq(0, BlueMage(partial, blue with { CurrentMp = 10_001 }, Ready));
        Eq(0, BlueMage(partial, blue with { MaxMp = 0 }, Ready));
        partial[6] = ColdFog;
        Eq(ColdFog, BlueSpellRoot(WhiteDeath));
        if (!BlueSpellEquipped(partial, WhiteDeath) || BlueSpellEquipped(partial.AsSpan(0,23), WhiteDeath))
            throw new Exception("BLU White Death must resolve a 24-slot Cold Fog root.");
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(partial, blue, Ready));
        Eq(WhiteDeath, BlueMage(partial, blue with { FrostSeconds = 5 }, Ready));
        Eq(WhiteDeath, BlueMage(partial, blue with { FrostSeconds = .7f, Role=Mimic.Healer }, Ready));
        Eq(0, BlueMage(partial, blue with { FrostSeconds = .69f }, Ready));
        Eq(0, BlueMage(partial, blue with { FrostSeconds = float.NaN }, Ready));
        Eq(0, BlueMage(partial, blue with { FrostSeconds = 5 }, row => row != WhiteDeath));
        Eq(0, BlueMage(partial, blue with { FrostSeconds = 5, ManualChannel=true }, Ready));
        Eq(0, BlueMage(partial, blue with { FrostSeconds = 5, Boosted=true }, Ready));
        Eq(0, BlueMage(partial, blue with { ManualChannel=true }, Ready));
        Eq(0, BlueRecovery(partial, blue with { ManualChannel=true }, 80, 1000, 10_000, false, true, Ready));
        Eq(0, BlueRecovery(partial, blue with { FrostSeconds=5 }, 80, 1000, 10_000, false, true, Ready));
        partial[6] = WhiteDeath;
        if (BlueSpellEquipped(partial, WhiteDeath)) throw new Exception("Classless row is not a learned spellbook root");
        Eq(0, BlueMage(partial, blue with { FrostSeconds=5 }, Ready));
        partial[7] = OffGuard;
        Eq(OffGuard, BlueOffGuard(partial, blue, true, false, 1.9f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue, true, false, 1.86f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue, false, false, 2.1f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue, true, true, 2.1f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue, true, false, 2.1f, 0, Ready)); // no borrowing player's instant proc
        Eq(0, BlueOffGuard(partial, blue, true, false, 2.1f, 1001, Ready));
        Eq(0, BlueOffGuard(partial, blue, true, false, 2.1f, 1000, _ => false));
        Eq(0, BlueOffGuard(partial, blue with { OffGuardPresent=true }, true, false, 2.1f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue with { Role=Mimic.Tank }, true, false, 2.1f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue with { Boosted=true }, true, false, 2.1f, 1000, Ready));
        Eq(0, BlueOffGuard(partial, blue with { FrostSeconds=5 }, true, false, 2.1f, 1000, Ready));
        // The non-Flute loadout uses the proven DPS-only cooldown route. If the
        // user equips Flute at any time, outside-Waxing cooldown reservation returns.
        var burst = new uint[24];
        burst[0] = XaiverLimitedJobPilot.SonicBoom;
        burst[1] = MatraMagic; burst[2] = TripleTrident; burst[3] = Whistle;
        var dps = blue with { Role=Mimic.Damage, BleedSeconds=30 };
        Eq(MatraMagic, BlueMage(burst, dps, Ready));
        Eq(Whistle, BlueMage(burst, dps, row=>row != MatraMagic));
        Eq(TripleTrident, BlueMage(burst, dps, row=>row != MatraMagic && row != Whistle));
        Eq(TripleTrident, BlueMage(burst, dps with { Harmonized=true }, Ready));
        Eq(0, BlueMage(burst, dps with { Harmonized=true }, row=>row != TripleTrident));
        Eq(0, BlueMage(burst, dps with { Boosted=true }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps with { Role=Mimic.Unset }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps with { Role=Mimic.Healer }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps with { Role=Mimic.Tank }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps with { Guard=true }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps with { TargetHpPercent=24.99f }, Ready));
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps, row=>row != MatraMagic && row != TripleTrident));
        Eq(TripleTrident, BlueMage(burst, dps with { CurrentMp=999 }, row=>row != MatraMagic));
        burst[4] = MoonFlute;
        Eq(XaiverLimitedJobPilot.SonicBoom, BlueMage(burst, dps, Ready));
        Eq(MatraMagic, BlueMage(burst, dps with { WaxingSeconds=6 }, Ready));
        Eq(Whistle, BlueMage(burst, dps with { WaxingSeconds=6 }, row=>row != MatraMagic));
        Eq(TripleTrident, BlueMage(burst, dps with { WaxingSeconds=6, CurrentMp=999 }, row=>row != MatraMagic));
        Eq(Whistle, BlueMage(burst, dps with { WaxingSeconds=6, CurrentMp=1000 }, row=>row != MatraMagic));
        Console.WriteLine("PASS: BLU separate active spell roots, direct fillers, low MP, manual channels, Off-guard budget and DPS-only no-Flute cooldown policy");

        var beast = new BeastState(100, 100, 1, 7, 0, 0, Affinity.Volant);
        Eq(AvalancheAxe, BeastGcd(beast, 50, 0, 0, Ready));
        const uint first = XaiverLimitedJobPilot.SmashAxe, second = XaiverLimitedJobPilot.AxebladeBite;
        Eq(second, BeastGcd(beast, 2, first, 1, Ready));
        Eq(XaiverLimitedJobPilot.Shieldsplitter, BeastGcd(beast, 50, second, .8f, Ready));
        Eq(0, BeastGcd(beast, 50, second, .8f, row => row != XaiverLimitedJobPilot.Shieldsplitter));
        Eq(AvalancheAxe, BeastGcd(beast, 50, second, 1.01f, Ready));
        Eq(0, BeastGcd(beast, 50, first, float.NaN, Ready));
        if (!ProtectBeastCombo(12, second, 2, 1) || ProtectBeastCombo(11, second, 2, 1) ||
            ProtectBeastCombo(50, first, 0, 1) || ProtectBeastCombo(50, 999999, .5f, 0))
            throw new InvalidOperationException("BST combo reservation boundary");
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
