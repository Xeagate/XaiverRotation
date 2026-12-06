namespace XaiverRotation.Engine;

/// <summary>Observation bounds, not a replacement for native action readiness.</summary>
public static class XaiverActionCadence
{
    public const int PollMilliseconds = 20;
    public const int PreviewPollMilliseconds = 16;
    public const int AcceptedScanMilliseconds = 64;
    public const int NativeConfirmationMilliseconds = 120;

    public static bool WaitingForConfirmation(ushort sent, ushort handled, long ageMilliseconds) =>
        sent != handled && ageMilliseconds is >= 0 and < NativeConfirmationMilliseconds;

    public static float ProjectWeaveRemaining(float gcdRemaining, float animationLock) =>
        !float.IsFinite(gcdRemaining) || !float.IsFinite(animationLock) || animationLock < 0
            ? float.NaN : Math.Max(0, gcdRemaining - animationLock);
}
