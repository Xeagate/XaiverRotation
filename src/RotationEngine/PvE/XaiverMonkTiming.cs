namespace XaiverRotation.Engine;

public static class XaiverMonkTiming
{
    // Re-observe the client's action queue and animation lock instead of holding the
    // entire rotation for an estimated lock duration (notably after short weaponskills).
    public const int PollMilliseconds = 30;
    public const int BusyPollMilliseconds = 16;
    public const int AfterAcceptedMilliseconds = 45;
}
