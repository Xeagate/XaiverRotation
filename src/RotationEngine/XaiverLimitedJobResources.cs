using System;

namespace XaiverRotation.Engine;

/// <summary>Single-target decisions based on verified job data; zero means no proposed action.</summary>
public static class XaiverLimitedJobResources
{
    public const uint SongOfTorment = 11386, Bristle = 11393, OffGuard = 11411, MortalFlame = 34579;
    public const uint Bleeding = 1714, Boost = 1716, Vulnerability = 1717, Waxing = 1718,
        MightyGuard = 1719, Diamondback = 1722, MimicTank = 2124, MimicDps = 2125,
        MimicHealer = 2126, MortalFlameDebuff = 3643;

    public enum Mimic { Unset, Tank, Damage, Healer, Conflicting }
    public readonly record struct BlueState(Mimic Role, bool Waning, bool Guard, bool Shelled,
        bool OffGuardPresent, bool FlamePresent, float BleedSeconds, float WaxingSeconds,
        bool Boosted, float TargetHpPercent);

    public static uint BlueMage(ReadOnlySpan<uint> equipped, BlueState state, Func<uint, bool> ready)
    {
        if (equipped.Length != XaiverLimitedJobPilot.BlueMageSlotCount || state.Waning || state.Shelled ||
            state.Role is not (Mimic.Unset or Mimic.Tank or Mimic.Damage or Mimic.Healer) ||
            !float.IsFinite(state.BleedSeconds) || !float.IsFinite(state.WaxingSeconds) ||
            !float.IsFinite(state.TargetHpPercent) || state.TargetHpPercent is <= 0 or > 100)
            return 0;

        // Tank/healer modes keep manual ownership of defensives and healing. Honor ongoing
        // damage windows but never initiate Moon Flute: Waning can block an urgent player action.
        if (!state.Guard && state.Role is (Mimic.Unset or Mimic.Damage) && state.TargetHpPercent >= 25)
        {
            bool songNeeded = state.BleedSeconds <= 3f && equipped.Contains(SongOfTorment);
            bool flameNeeded = !state.FlamePresent && equipped.Contains(MortalFlame);
            if (state.Boosted && songNeeded && ready(SongOfTorment)) return SongOfTorment;

            if (equipped.Contains(OffGuard) && !state.OffGuardPresent && !state.Boosted && ready(OffGuard)) return OffGuard;
            if (flameNeeded && ready(MortalFlame)) return MortalFlame;
            if (songNeeded)
            {
                // Require enough known duration to fit a second cast when a manual Waxing is running.
                if (!state.Boosted && (state.WaxingSeconds == 0 || state.WaxingSeconds >= 6f) &&
                    equipped.Contains(Bristle) && ready(SongOfTorment) && ready(Bristle))
                    return Bristle;
                if (ready(SongOfTorment)) return SongOfTorment;
            }
        }
        // Do not consume a manually prepared damage boost with a filler.
        return state.Boosted ? 0 : XaiverLimitedJobPilot.BlueMage(equipped, false, ready);
    }

    public const uint AvalancheAxe = 44884, MistralAxe = 44887, SpinningAxe = 44888, GaleAxe = 44889;
    public const uint RallyingCheer = 44904, Rally = 44905, Trick = 47093;
    public const uint VolantHeart = 4595, RampantHeart = 4596, DurantHeart = 4597, EldritchHeart = 4598;
    public const uint Sunstrider = 4599, Moonstalker = 4600;
    public const int CuSithRow = 1, Spend = 100, Cap = 250;

    public enum Affinity { None, Volant, Rampant, Durant, Eldritch, Solar, Lunar, Unknown }
    public readonly record struct BeastState(int PlayerTp, int FamiliarTp, int Battlehorn, int PetRow,
        int Natural, int Mastered, Affinity Heart);

    public static bool Valid(BeastState state) =>
        state.PlayerTp is >= 0 and <= Cap && state.FamiliarTp is >= 0 and <= Cap &&
        state.Battlehorn is >= 0 and <= 3 && state.PetRow >= 0 &&
        (state.Battlehorn == 0 ? state.PetRow == 0 : state.PetRow > 0) &&
        state.Natural is >= 0 and <= 3 && state.Mastered is >= 0 and <= 3 &&
        state.Heart is >= Affinity.None and < Affinity.Unknown;

    public static uint BeastGcd(BeastState state, int level, uint combo, float comboSeconds, Func<uint, bool> ready)
    {
        if (!Valid(state) || level is < 1 or > 50) return 0;
        // Current level 50 full-TP replacements are all AoE (two also move). This
        // single-target mode intentionally leaves those button changes to the player.
        if (state.PlayerTp >= Spend && (level < 50 || state.PlayerTp < Cap) && state.Battlehorn > 0)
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

    public static uint BeastWeave(BeastState state, int level, bool safeWindow, bool pairedTargetVerified, Func<uint, bool> ready)
    {
        if (!safeWindow || !Valid(state) || level is < 1 or > 50 || state.Battlehorn == 0) return 0;
        if (level >= 8 && pairedTargetVerified && XaiverLimitedFamiliar.SingleTargetTrickRow(state.PetRow) != 0 && state.Heart == Affinity.None &&
            state.PlayerTp >= Spend && (level < 50 || state.PlayerTp < Cap) &&
            state.FamiliarTp >= Spend && ready(Trick)) return Trick;
        // Rally consumes Mastered Instinct; Cheer consumes Natural Instinct. Only
        // spend when it crosses the 100-point threshold with zero predicted overflow.
        if (level >= 28 && state.Mastered > 0 &&
            CrossesThreshold(state.PlayerTp, 40 + 70 * state.Mastered) && ready(Rally)) return Rally;
        if (level >= 40 && pairedTargetVerified && XaiverLimitedFamiliar.SingleTargetTrickRow(state.PetRow) != 0 && state.Natural > 0 &&
            CrossesThreshold(state.FamiliarTp, 30 + 70 * state.Natural) && ready(RallyingCheer)) return RallyingCheer;
        return 0;
    }

    public static bool CrossesThreshold(int observedTp, int gain) =>
        observedTp is >= 0 and < Spend && gain is >= 0 and <= Cap &&
        observedTp + gain is >= Spend and <= Cap;
}
