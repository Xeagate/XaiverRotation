namespace XaiverRotation.Engine;

/// <summary>Local tie-breakers. These rules neither enable skills nor confer readiness.</summary>
public static class XaiverTankWindowPolicy
{
    private static bool ValidGcd(float seconds) => float.IsFinite(seconds) && seconds is >= .5f and <= 5f;

    // Move a verified Atonement-family proc ahead of Goring only if Goring can still
    // land under Fight or Flight on the following weaponskill.
    public static bool SavePaladinFollowup(float follow, float goring, float fight, float gcd) =>
        XaiverTankBurstPreparation.ProcExpiresBeforeNextGcd(follow, gcd) &&
        float.IsFinite(goring) && goring > gcd + .35f && float.IsFinite(fight) && fight > gcd + .35f;

    public static bool TryWarriorPath(int level, bool afterMaim, bool wantedEye, bool eyeReady) =>
        level >= 50 && afterMaim && wantedEye && !eyeReady;

    // Avoid banking for Living Shadow through a confirmed incoming blood generator.
    // Three ten-point gains fit at 70, so do not spend there merely for preparation.
    public static bool MakeBloodRoom(int level, int blood, bool free, bool bloodWeapon,
        float generatorCooldown, float gcd) =>
        level >= 62 && blood is > 70 and <= 100 && !free && !bloodWeapon && ValidGcd(gcd) &&
        float.IsFinite(generatorCooldown) && generatorCooldown >= 0 && generatorCooldown <= gcd;

    // A new Fang chain occupies this GCD and the next two. Protect a verified Reign
    // only if it cannot wait through those three slots and no other deadline competes.
    public static bool ProtectReignBeforeFang(int level, int step, float reign, float sonic, int ammo,
        float noMercy, float gcd) =>
        level >= 100 && step == 0 && ValidGcd(gcd) && float.IsFinite(reign) &&
        reign > gcd + .35f && reign <= 3 * gcd + .35f && sonic == 0 && noMercy == 0 &&
        ammo > 0 && ammo <= XaiverTankBurstPreparation.NormalCartridgeCapacity(level);
}
