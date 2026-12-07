namespace XaiverRotation.Engine;

/// <summary>Known Viper PvE potency procs from the native status sheet.</summary>
public static class XaiverViperProcPolicy
{
    public static uint StarterBuff(string? adjustedAction) => adjustedAction switch
    {
        "Steel Fangs" or "Steel Maw" => 3672, // Honed Steel
        "Reaving Fangs" or "Reaving Maw" => 3772, // Honed Reavers
        _ => 0,
    };

    public static uint FinisherBuff(string? adjustedAction) => adjustedAction switch
    {
        "Flanksting Strike" => 3645,
        "Flanksbane Fang" => 3646,
        "Hindsting Strike" => 3647,
        "Hindsbane Fang" => 3648,
        "Jagged Maw" => 3649,
        "Bloodied Maw" => 3650,
        _ => 0,
    };

    public static uint TwinBuff(string? adjustedAction) => adjustedAction switch
    {
        "Twinfang Bite" => 3657, // Hunter's Venom
        "Twinblood Bite" => 3658, // Swiftskin's Venom
        "Twinfang Thresh" => 3659, // Fellhunter's Venom
        "Twinblood Thresh" => 3660, // Fellskin's Venom
        "Uncoiled Twinfang" => 3665,
        "Uncoiled Twinblood" => 3666,
        _ => 0,
    };

    public static int TwinLane(string? action) => action switch
    {
        "Twinfang Bite" or "Twinfang Thresh" or "Uncoiled Twinfang" => 1,
        "Twinblood Bite" or "Twinblood Thresh" or "Uncoiled Twinblood" => 2,
        _ => 0,
    };

    public static bool IsTwinProcConfirmed(string? adjustedAction, uint observedStatus) =>
        observedStatus != 0 && TwinBuff(adjustedAction) == observedStatus;

    public static string? TailAtStage(byte stage, bool reawakened) => (stage, reawakened) switch
    {
        (1, false) => "Death Rattle",
        (2, false) => "Last Lash",
        (3, true) => "First Legacy",
        (4, true) => "Second Legacy",
        (5, true) => "Third Legacy",
        (6, true) => "Fourth Legacy",
        _ => null,
    };

    public static (string? Fang, string? Blood) TwinStage(byte stage) => stage switch
    {
        7 => ("Twinfang Bite", "Twinblood Bite"),
        8 => ("Twinfang Thresh", "Twinblood Thresh"),
        9 => ("Uncoiled Twinfang", "Uncoiled Twinblood"),
        _ => (null, null),
    };

    public static bool OpensTwinStage(string? lastWeaponskill, byte stage) => (stage, lastWeaponskill) is
        (7, "Hunter's Coil" or "Swiftskin's Coil") or
        (8, "Hunter's Den" or "Swiftskin's Den") or (9, "Uncoiled Fury");

    public const int TwinStatusGraceMilliseconds = 180;
    public const int SecondTwinSettleMilliseconds = 45;

    // Return a single lane when a status or a known just-sent precursor fixes the order.
    // The caller must still verify the exact adjusted ID and native readiness on that lane.
    public static int PickTwinLane(byte stage, bool fangBuff, bool bloodBuff, string? ownPrecursor,
        int usedLanes, long sinceLastAccepted, long sinceStage)
    {
        int available = 3 & ~usedLanes;
        if (available == 0) return 0;
        if ((available & 1) != 0 && fangBuff) return 1;
        if ((available & 2) != 0 && bloodBuff) return 2;
        if (OpensTwinStage(ownPrecursor, stage))
        {
            var settle = available == 3 ? TwinStatusGraceMilliseconds : SecondTwinSettleMilliseconds;
            if (sinceLastAccepted < settle) return 0;
            if (available != 3) return available;
            return ownPrecursor is "Swiftskin's Coil" or "Swiftskin's Den" ? 2 : 1;
        }
        return CanRecoverUnbuffedTwin(fangBuff, bloodBuff, sinceStage) ? available : 0;
    }

    // Keep ranged utility independent from the buffed melee loop. Do not
    // overwrite an observed Tail/Twin follow-up or a committed Vice/Generation.
    public static bool CanUseRangedFiller(bool inVice, bool reawakened, int tribute, byte followupStage)
        => !inVice && !reawakened && tribute == 0 && followupStage == 0;

    public static bool IsBasicContinuation(string? name) => FinisherBuff(name) != 0 ||
        name is "Hunter's Sting" or "Swiftskin's Sting" or "Hunter's Bite" or "Swiftskin's Bite";

    public static bool IsFollowup(string? name) => TwinBuff(name) != 0 ||
        name is "Death Rattle" or "Last Lash" or "First Legacy" or "Second Legacy" or "Third Legacy" or "Fourth Legacy";

    public static bool CanRecoverUnbuffedTwin(bool fangBuff, bool bloodBuff, long elapsedMilliseconds) =>
        !fangBuff && !bloodBuff && elapsedMilliseconds >= 2000;

    // 1 = flank, 2 = rear; AoE finishers and Generations have no positional.
    public static int Positional(string? name) => name switch
    {
        "Flanksting Strike" or "Flanksbane Fang" or "Hunter's Coil" => 1,
        "Hindsting Strike" or "Hindsbane Fang" or "Swiftskin's Coil" => 2,
        _ => 0,
    };

    public static bool PreferSecondFinisher(bool firstBoosted, bool secondBoosted, bool firstMatches, bool secondMatches) =>
        secondBoosted != firstBoosted ? secondBoosted : secondMatches && !firstMatches;

    public static bool PreferSteelStarter(bool honedSteel) => honedSteel;

    public static bool PreferSwiftSecondStep(float huntersSeconds, float swiftSeconds, bool rearVenom, bool flankVenom) =>
        rearVenom != flankVenom ? rearVenom : swiftSeconds <= huntersSeconds;

    public static bool PreferSwiftCoil(float huntersSeconds, float swiftSeconds, bool hunterMatches, bool swiftMatches)
    {
        if (swiftSeconds <= 5 && huntersSeconds > 5) return true;
        if (huntersSeconds <= 5 && swiftSeconds > 5) return false;
        if (hunterMatches != swiftMatches) return swiftMatches;
        return swiftSeconds < huntersSeconds;
    }

    public static bool HasSafeReawakenWindow(int offering, float freeSeconds, float? ireSeconds, bool ireEnabled,
        float? huntersSeconds, float? swiftSeconds, float comboSeconds, float gcdSeconds)
    {
        if (offering is < 0 or > 100 || !float.IsFinite(freeSeconds) || freeSeconds < 0 ||
            (offering < 50 && freeSeconds == 0) ||
            huntersSeconds is float hunter && (!float.IsFinite(hunter) || hunter <= 10) ||
            swiftSeconds is float swift && (!float.IsFinite(swift) || swift <= 10))
            return false;
        var gcd = float.IsFinite(gcdSeconds) && gcdSeconds is >= 1.8f and <= 3.5f ? gcdSeconds : 2.5f;
        if (!float.IsFinite(comboSeconds) || (comboSeconds > 0 && comboSeconds <= 6 * gcd)) return false;
        return freeSeconds > 0 || offering == 100 || !ireEnabled || ireSeconds is not (> 0 and <= 45);
    }

    // Vicewinder and Vicepit share two charges in PvE. At one charge,
    // reserve the next GCDs if the native second charge will land soon.
    public static float? ViceRefillSeconds(float total, float elapsed)
    {
        const float secondsPerCharge = 40f;
        // The native group may expose a single or doubled clock. Reject ordinary
        // weapon GCDs and inconsistent elapsed values rather than guessing.
        if (!float.IsFinite(total) || !float.IsFinite(elapsed) || elapsed < 0 || elapsed > total ||
            Math.Abs(total - secondsPerCharge) > .5f && Math.Abs(total - 2 * secondsPerCharge) > .5f)
            return null;
        var remaining = total - elapsed;
        return remaining <= secondsPerCharge + .1f ? Math.Min(remaining, secondsPerCharge)
            : remaining - secondsPerCharge;
    }

    public static bool ViceChargeAtRisk(int charges, float? timeToCap) =>
        charges == 2 || charges == 1 && timeToCap is float remaining &&
            float.IsFinite(remaining) && remaining is >= 0 and <= 6;

    public static bool ShouldMakeCoilRoom(int coils, int capacity, bool viceCapAtRisk, bool serpentIreReady) =>
        capacity is 2 or 3 && coils == capacity && (viceCapAtRisk || serpentIreReady);

    public static bool ShouldSpendViperCoil(int coils, int cap, float huntersSeconds, float swiftSeconds,
        float freeSeconds, float? ireSeconds) =>
        cap is 2 or 3 && coils > 0 && coils <= cap && freeSeconds == 0 &&
        huntersSeconds > 5 && swiftSeconds > 5 &&
        (coils == cap || coils > 1 && ireSeconds is >= 90 and <= 120);

    public static bool CanInsertVice(float comboSeconds, float swiftSeconds, bool chargeAtRisk = false) =>
        float.IsFinite(comboSeconds) && float.IsFinite(swiftSeconds) &&
        (swiftSeconds > 0 ? comboSeconds <= 0 || comboSeconds > 7.5f
            : chargeAtRisk && (comboSeconds <= 0 || comboSeconds > 9));
}
