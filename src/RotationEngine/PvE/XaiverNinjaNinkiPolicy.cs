namespace XaiverRotation.Engine;

/// <summary>Spend 50-point blocks in Ninja burst without fabricating fractional spends.</summary>
public static class XaiverNinjaNinkiPolicy
{
    public const int Capacity = 100, Cost = 50, MugGain = 40, MeisuiGain = 50;
    public const uint MugStatus = 3183, DokumoriStatus = 3849;
    public const int GaugeConfirmationMilliseconds = 650;

    public static bool CanSpend(int ninki) => ninki is >= Cost and <= Capacity;

    public static bool HasRoom(int ninki, int gain) =>
        ninki is >= 0 and <= Capacity && gain is >= 0 and <= Capacity && ninki <= Capacity - gain;

    public static bool GaugePending(int before, int current, int delta, long now, long pendingUntil) =>
        pendingUntil > now && (delta > 0 ? current < Math.Min(Capacity, before + delta) : current >= before);

    // Reserve only a whole Bunshin cost for a verified upcoming native recast.
    // Two upcoming ordinary GCDs plus the current remaining weave horizon are
    // enough to catch the skill without turning routine filler into long hoarding.
    public static float? BunshinCooldown(float total, float elapsed) =>
        float.IsFinite(total) && total is >= 89.5f and <= 90.5f &&
        float.IsFinite(elapsed) && elapsed >= 0 && elapsed < total ? total - elapsed : null;

    public static bool IsBunshinImminent(bool learnedAndEnabled, float? nativeCooldown,
        float weaveRemaining, float gcd) =>
        learnedAndEnabled && nativeCooldown is float cooldown && float.IsFinite(cooldown) &&
        cooldown > 0 && float.IsFinite(weaveRemaining) && weaveRemaining is >= 0 and <= 3.5f &&
        cooldown <= weaveRemaining + 2 * XaiverNinjaBurstPolicy.MudraGcdSeconds(gcd) + .25f;

    public static bool ShouldSpendDamage(int ninki, float teamRemaining, float personalRemaining,
        float? teamRecast, bool opener, bool spendOverride, bool reserveBunshin = false) =>
        CanSpend(ninki) &&
        (spendOverride || ValidWindow(teamRemaining) || ValidWindow(personalRemaining) ||
         !HasRoom(ninki, 15) || !reserveBunshin && !(opener || teamRecast is > 0 and <= 8));

    public static bool EndsBeforeAnotherWeave(float teamRemaining, float personalRemaining, float gcd) =>
        IsEnding(teamRemaining, gcd) || IsEnding(personalRemaining, gcd);

    private static bool ValidWindow(float seconds) => float.IsFinite(seconds) && seconds > 0;
    private static bool IsEnding(float seconds, float gcd) => ValidWindow(seconds) &&
        seconds <= XaiverNinjaBurstPolicy.MudraGcdSeconds(gcd) + .4f;
}
