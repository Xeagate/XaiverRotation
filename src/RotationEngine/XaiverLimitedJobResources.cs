using System;

namespace XaiverRotation.Engine;

/// <summary>Single-target decisions based on verified job data; zero means no proposed action.</summary>
public static class XaiverLimitedJobResources
{
    public const uint SongOfTorment = 11386, Bristle = 11393, OffGuard = 11411, MortalFlame = 34579,
        Whistle = 18309, TripleTrident = 23264, MatraMagic = 23285, GoblinPunch = 34563, SharpenedKnife = 11400,
        BloodDrain = 11395, AbyssalTransfixion = 18300, Reflux = 18319, ColdFog = 23267, WhiteDeath = 23268, MoonFlute = 11415;
    public const uint ColdFogStatus = 2493, TouchOfFrost = 2494, ChelonianGate = 2496, AuspiciousTrance = 2497,
        PhantomFlurry = 2502, Apokalypsis = 3644;
    public const uint BlueMagicCategory = 129, ColdFogUnlock = 185;

    // Only this documented replacement is allowed to resolve a classless/non-player row.
    public static uint BlueSpellRoot(uint row) => row == WhiteDeath ? ColdFog : row;
    public static bool BlueSpellEquipped(ReadOnlySpan<uint> equipped, uint row) =>
        row != 0 && equipped.Length == XaiverLimitedJobPilot.BlueMageSlotCount && equipped.Contains(BlueSpellRoot(row));
    public const uint Bleeding = 1714, Boost = 1716, Vulnerability = 1717, Waxing = 1718,
        MightyGuard = 1719, Diamondback = 1722, MimicTank = 2124, MimicDps = 2125,
        MimicHealer = 2126, MortalFlameDebuff = 3643, Harmonize = 2118, Stun = 2;

    public enum Mimic { Unset, Tank, Damage, Healer, Conflicting }
    public readonly record struct BlueState(Mimic Role, bool Waning, bool Guard, bool Shelled,
        bool OffGuardPresent, bool FlamePresent, float BleedSeconds, float WaxingSeconds,
        bool Boosted, float TargetHpPercent, bool Harmonized = false, bool TargetStunned = false,
        bool ManualChannel = false, float FrostSeconds = 0, uint CurrentMp = 10_000, uint MaxMp = 10_000);

    private static bool BlueStateValid(BlueState state) =>
        !state.Waning && !state.Shelled && !state.ManualChannel &&
        state.Role is (Mimic.Unset or Mimic.Tank or Mimic.Damage or Mimic.Healer) &&
        float.IsFinite(state.BleedSeconds) && state.BleedSeconds >= 0 &&
        float.IsFinite(state.WaxingSeconds) && state.WaxingSeconds >= 0 &&
        float.IsFinite(state.FrostSeconds) && state.FrostSeconds >= 0 &&
        float.IsFinite(state.TargetHpPercent) && state.TargetHpPercent is > 0 and <= 100 &&
        state.MaxMp is > 0 and <= 10_000 && state.CurrentMp <= state.MaxMp;

    public static uint BlueMage(ReadOnlySpan<uint> equipped, BlueState state, Func<uint, bool> ready)
    {
        if (equipped.Length != XaiverLimitedJobPilot.BlueMageSlotCount || !BlueStateValid(state))
            return 0;

        // Keep a player's existing physical preparation for the actual equipped finisher.
        var physicalAllowed = !state.Guard && state.Role is (Mimic.Unset or Mimic.Damage);
        if (state.Harmonized)
            return physicalAllowed && (state.WaxingSeconds == 0 || state.WaxingSeconds >= 3f) &&
                equipped.Contains(TripleTrident) && ready(TripleTrident) ? TripleTrident : 0;

        // White Death is earned only by the player's manually started Cold Fog.
        // Never auto-start Cold Fog, spend a physical boost, or override a manual channel.
        if (state.FrostSeconds > 0 && !state.Boosted)
        {
            if (state.FrostSeconds >= .7f && BlueSpellEquipped(equipped, WhiteDeath) && ready(WhiteDeath))
                return WhiteDeath;
            return 0; // preserve the player's existing replacement window
        }

        // Low MP fallback is deliberately conservative and outside prepared damage windows.
        if (!state.Boosted && !state.Harmonized && state.WaxingSeconds == 0 &&
            (ulong)state.CurrentMp * 5 <= state.MaxMp &&
            BlueSpellEquipped(equipped, BloodDrain) && ready(BloodDrain))
            return BloodDrain;

        // Tank/healer modes keep manual ownership of defensives and healing. Honor ongoing
        // damage windows but never initiate Moon Flute: Waning can block an urgent player action.
        if (physicalAllowed && state.TargetHpPercent >= 25)
        {
            bool songNeeded = state.BleedSeconds <= 3f && equipped.Contains(SongOfTorment);
            bool flameNeeded = !state.FlamePresent && equipped.Contains(MortalFlame);
            if (state.Boosted && songNeeded && ready(SongOfTorment)) return SongOfTorment;

            // Use burst spells here only in the user's manually opened Waxing window.
            // Matra shares cooldown with tank/healer spells, so requires live DPS mimic.
            if (state.WaxingSeconds >= 3f && state.Role == Mimic.Damage &&
                equipped.Contains(MatraMagic) && ready(MatraMagic)) return MatraMagic;
            if (state.WaxingSeconds >= 3f && equipped.Contains(TripleTrident) && ready(TripleTrident))
            {
                if (!state.Boosted && state.CurrentMp >= 1_000 && state.WaxingSeconds >= 6f &&
                    equipped.Contains(Whistle) && ready(Whistle))
                    return Whistle;
                return TripleTrident;
            }
            // No actual Moon Flute slot means no manually planned flute to reserve for.
            // Explicit Damage mimic only; do not spend the player's existing Boost.
            if (state.Role == Mimic.Damage && state.WaxingSeconds == 0 &&
                !equipped.Contains(MoonFlute) && !state.Boosted)
            {
                if (equipped.Contains(MatraMagic) && ready(MatraMagic)) return MatraMagic;
                if (equipped.Contains(TripleTrident) && ready(TripleTrident))
                {
                    // Require ample observed MP and native readiness of BOTH spells before preparing.
                    // The next send still requires observed Harmonized, not a predicted buff receipt.
                    if (state.CurrentMp >= 1_000 && equipped.Contains(Whistle) && ready(Whistle))
                        return Whistle;
                    return TripleTrident;
                }
            }
            if (flameNeeded && ready(MortalFlame)) return MortalFlame;
            if (songNeeded)
            {
                // Require enough known duration to fit a second cast when a manual Waxing is running.
                if (!state.Boosted && state.CurrentMp >= 1_000 && (state.WaxingSeconds == 0 || state.WaxingSeconds >= 6f) &&
                    equipped.Contains(Bristle) && ready(SongOfTorment) && ready(Bristle))
                    return Bristle;
                if (ready(SongOfTorment)) return SongOfTorment;
            }
        }
        if (!state.Boosted && state.Guard && equipped.Contains(GoblinPunch) && ready(GoblinPunch))
            return GoblinPunch;
        if (!state.Boosted && physicalAllowed && state.TargetStunned &&
            equipped.Contains(SharpenedKnife) && ready(SharpenedKnife))
            return SharpenedKnife;
        // Keep the fast Sonic Boom when equipped (useful for a genuine weave), then
        // additional verified direct spells. Never use AoE, debuff-only or moving rows.
        if (state.Boosted) return 0;
        if (equipped.Contains(XaiverLimitedJobPilot.SonicBoom) && ready(XaiverLimitedJobPilot.SonicBoom))
            return XaiverLimitedJobPilot.SonicBoom;
        if (physicalAllowed && equipped.Contains(SharpenedKnife) && ready(SharpenedKnife))
            return SharpenedKnife;
        if (equipped.Contains(Reflux) && ready(Reflux)) return Reflux;
        if (equipped.Contains(AbyssalTransfixion) && ready(AbyssalTransfixion)) return AbyssalTransfixion;
        if (equipped.Contains(XaiverLimitedJobPilot.WaterCannon) && ready(XaiverLimitedJobPilot.WaterCannon))
            return XaiverLimitedJobPilot.WaterCannon;
        // A partial spellbook may have no ranged filler. Never move to force a punch.
        if (!state.Guard && equipped.Contains(GoblinPunch) && ready(GoblinPunch)) return GoblinPunch;
        // Preserve normal filler priority above 20%. A partial spellbook may only
        // have a recovery spell in range; don't idle until MP reaches the hard floor.
        return state.WaxingSeconds == 0 && (ulong)state.CurrentMp * 5 > state.MaxMp &&
            (ulong)state.CurrentMp * 2 <= state.MaxMp && equipped.Contains(BloodDrain) &&
            ready(BloodDrain) ? BloodDrain : 0;
    }

    public static uint BlueOffGuard(ReadOnlySpan<uint> equipped, BlueState state, bool clockKnown,
        bool alreadyWeaved, float remaining, int adjustedCastMilliseconds, Func<uint, bool> ready)
    {
        // Off-guard is a spell (1s native cast) on independent recast group 5,
        // not a GCD. Include its real cast plus the ordinary animation/queue margin.
        if (!BlueStateValid(state) || state.Guard || state.Role is not (Mimic.Unset or Mimic.Damage) ||
            state.Boosted || state.Harmonized || state.FrostSeconds > 0 || state.OffGuardPresent ||
            state.TargetHpPercent < 25 || !clockKnown || alreadyWeaved || adjustedCastMilliseconds is <= 0 or > 1_000 ||
            !XaiverWeaveBudget.CanWeave(0, remaining - adjustedCastMilliseconds / 1000f, true) ||
            !BlueSpellEquipped(equipped, OffGuard)) return 0;
        return ready(OffGuard) ? OffGuard : 0;
    }

    // Lucid Dreaming is a separately learned caster role action (ClassJobCategory 120), not a
    // Blue Magic spellbook slot. The native host still validates its exact role row and readiness.
    public const uint LucidDreaming = 7562, LucidDreamingStatus = 1204;
    public const uint LucidCasterCategory = 120;
    private static readonly uint[] BlueCommonGcdRows =
        [SongOfTorment, MortalFlame, Reflux, AbyssalTransfixion, SharpenedKnife, GoblinPunch, BloodDrain];
    public static uint BlueCommonGcd(ReadOnlySpan<uint> equipped)
    {
        if (equipped.Length != XaiverLimitedJobPilot.BlueMageSlotCount) return 0;
        if (equipped.Contains(XaiverLimitedJobPilot.SonicBoom)) return XaiverLimitedJobPilot.SonicBoom;
        if (equipped.Contains(XaiverLimitedJobPilot.WaterCannon)) return XaiverLimitedJobPilot.WaterCannon;
        foreach (var row in BlueCommonGcdRows)
            if (equipped.Contains(row)) return row;
        return 0;
    }

    public static uint BlueRecovery(ReadOnlySpan<uint> equipped, BlueState state, int level,
        uint currentMp, uint maxMp, bool lucidActive, bool safeWindow, Func<uint, bool> ready)
    {
        if (!safeWindow || lucidActive || !BlueStateValid(state) || state.WaxingSeconds != 0 ||
            state.FrostSeconds > 0 || state.Boosted || state.Harmonized ||
            state.Role is not (Mimic.Unset or Mimic.Tank or Mimic.Damage or Mimic.Healer) || level is < 14 or > 80 ||
            maxMp is 0 or > 10_000 || currentMp > maxMp || (ulong)currentMp * 5 > (ulong)maxMp * 3 ||
            BlueCommonGcd(equipped) == 0)
            return 0;
        return ready(LucidDreaming) ? LucidDreaming : 0;
    }

    public const uint AvalancheAxe = 44884, MistralAxe = 44887, SpinningAxe = 44888, GaleAxe = 44889;
    public const uint RallyingCheer = 44904, Rally = 44905, Trick = 47093;
    public const uint VolantHeart = 4595, RampantHeart = 4596, DurantHeart = 4597, EldritchHeart = 4598;
    public const uint Sunstrider = 4599, Moonstalker = 4600;
    public const int CuSithRow = 1, Spend = 100, Cap = 250;

    // All four base instinctual axes are native weaponskills with their own
    // five-second recast (group 16), independent of the ordinary GCD.
    public static bool IndependentBeastAxe(uint row) =>
        row is AvalancheAxe or MistralAxe or SpinningAxe or GaleAxe;

    public enum Affinity { None, Volant, Rampant, Durant, Eldritch, Solar, Lunar, Unknown }
    public readonly record struct BeastState(int PlayerTp, int FamiliarTp, int Battlehorn, int PetRow,
        int Natural, int Mastered, Affinity Heart);

    public static bool Valid(BeastState state) =>
        state.PlayerTp is >= 0 and <= Cap && state.FamiliarTp is >= 0 and <= Cap &&
        state.Battlehorn is >= 0 and <= 3 && state.PetRow >= 0 &&
        (state.Battlehorn == 0 ? state.PetRow == 0 : state.PetRow > 0) &&
        state.Natural is >= 0 and <= 3 && state.Mastered is >= 0 and <= 3 &&
        state.Heart is >= Affinity.None and < Affinity.Unknown;

    public static bool HasBeastContinuation(int level, uint combo, float comboSeconds) =>
        level is >= 1 and <= 50 && float.IsFinite(comboSeconds) && comboSeconds > 0 &&
        (combo == XaiverLimitedJobPilot.SmashAxe && level >= 2 ||
         combo == XaiverLimitedJobPilot.AxebladeBite && level >= 12);

    // Reserve the final animation lock plus a scan and queue margin for a real continuation.
    public static bool ProtectBeastCombo(int level, uint combo, float comboSeconds, float gcdLeft) =>
        HasBeastContinuation(level, combo, comboSeconds) &&
        float.IsFinite(gcdLeft) && gcdLeft >= 0 && comboSeconds <= gcdLeft + 1f;

    public static uint BeastGcd(BeastState state, int level, uint combo, float comboSeconds, Func<uint, bool> ready)
    {
        if (!Valid(state) || level is < 1 or > 50 || !float.IsFinite(comboSeconds) || comboSeconds < 0) return 0;
        if (ProtectBeastCombo(level, combo, comboSeconds, 0))
            return XaiverLimitedJobPilot.Beastmaster(level, combo, comboSeconds, ready);
        // Current level 50 full-TP replacements are all AoE (two also move). This
        // single-target mode intentionally leaves those button changes to the player.
        if (CanSpendPilotPlayerTp(level, state.PlayerTp) && state.Battlehorn > 0)
        {
            (uint row, int unlock) = state.Heart switch
            {
                Affinity.Volant => (AvalancheAxe, 4),
                Affinity.Rampant => (MistralAxe, 8),
                Affinity.Durant => (SpinningAxe, 14),
                Affinity.Eldritch => (GaleAxe, 16),
                _ => (0u, 0)
            };
            if (row != 0 && level >= unlock && ready(row)) return row;
        }
        return XaiverLimitedJobPilot.Beastmaster(level, combo, comboSeconds, ready);
    }

    public static uint BeastWeave(BeastState state, int level, bool safeWindow, bool pairedTargetVerified, Func<uint, bool> ready, bool reserveMasteredForCapstone = false, float observedHeartSeconds = float.NaN)
    {
        if (!safeWindow || !Valid(state) || level is < 1 or > 50 || state.Battlehorn == 0) return 0;
        if (level >= 8 && pairedTargetVerified && XaiverLimitedFamiliar.SingleTargetTrickRow(state.PetRow) != 0 && state.Heart == Affinity.None &&
            CanSpendPilotPlayerTp(level, state.PlayerTp) &&
            state.FamiliarTp >= Spend && ready(Trick)) return Trick;
        // A currently observed own axe-first Heart can be completed by the
        // verified next clockwise familiar Trick, even after the axe spent TP.
        // The host confirms the duration and exact pet/target/native readiness;
        // do not assume a Natural Instinct stack until the gauge actually changes.
        if (ClockwisePetContinuation(state, level, pairedTargetVerified, observedHeartSeconds) && ready(Trick)) return Trick;
        // Rally consumes Mastered Instinct; Cheer consumes Natural Instinct. Only
        // spend when it crosses the 100-point threshold with zero predicted overflow.
        var rallyGain = 40 + 70 * state.Mastered;
        if (level >= 28 && !reserveMasteredForCapstone && state.Mastered > 0 && CrossesThreshold(state.PlayerTp, rallyGain) &&
            CanSpendPilotPlayerTp(level, state.PlayerTp + rallyGain) && ready(Rally)) return Rally;
        if (level >= 40 && pairedTargetVerified && XaiverLimitedFamiliar.SingleTargetTrickRow(state.PetRow) != 0 && state.Natural > 0 &&
            CrossesThreshold(state.FamiliarTp, 30 + 70 * state.Natural) && ready(RallyingCheer)) return RallyingCheer;
        return 0;
    }

    public static bool ClockwisePetContinuation(BeastState state, int level, bool pairedTargetVerified, float observedHeartSeconds)
    {
        var next = state.Heart switch
        {
            Affinity.Volant => Affinity.Rampant, Affinity.Rampant => Affinity.Durant,
            Affinity.Durant => Affinity.Eldritch, Affinity.Eldritch => Affinity.Volant, _ => Affinity.Unknown
        };
        return Valid(state) && level is >= 8 and <= 50 && state.Battlehorn > 0 && pairedTargetVerified &&
            next != Affinity.Unknown && XaiverLimitedFamiliar.DirectAffinity(state.PetRow) == next &&
            state.FamiliarTp >= Spend && float.IsFinite(observedHeartSeconds) && observedHeartSeconds is >= 2.5f and <= 7.5f;
    }

    // At the capped level, 250 TP morphs are owned by the separate explicit-area path.
    private static bool CanSpendPilotPlayerTp(int level, int playerTp) =>
        playerTp >= Spend && (level < 50 || playerTp < Cap);

    public static bool CrossesThreshold(int observedTp, int gain) =>
        observedTp is >= 0 and < Spend && gain is >= 0 and <= Cap &&
        observedTp + gain is >= Spend and <= Cap;
}
