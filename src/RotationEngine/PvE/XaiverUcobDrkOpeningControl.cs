namespace XaiverRotation.Engine;

public enum XaiverUcobDrkOpeningState
{
    Inactive, AwaitingScope, WaitingForTeam, ReleasedByTeam, ReleasedFallback, ReleasedManually, ReleasedClockUnavailable
}

/// <summary>One pull's existing V4 opener hold. Releases are monotonic; reset only by
/// the owning timeline's existing cancellation/rearm lifecycle, never by a UI preference.</summary>
public sealed class XaiverUcobDrkOpeningControl
{
    private XaiverUcobDrkOpeningState state;
    private bool scopeObserved;
    public XaiverUcobDrkOpeningState Snapshot(bool active, int phase) =>
        !active || phase is not (0 or 1) ? XaiverUcobDrkOpeningState.Inactive :
        !scopeObserved ? XaiverUcobDrkOpeningState.AwaitingScope : state;

    public bool Observe(bool authorized, int phase, long? elapsed, bool team)
    {
        scopeObserved = authorized && phase is 0 or 1;
        if (!scopeObserved) return false;
        var released = state is XaiverUcobDrkOpeningState.ReleasedByTeam or XaiverUcobDrkOpeningState.ReleasedFallback or
            XaiverUcobDrkOpeningState.ReleasedManually or XaiverUcobDrkOpeningState.ReleasedClockUnavailable;
        var hold = XaiverUcobDrkTeamBurst.HoldOpening(authorized, phase, elapsed, released, team);
        if (!released)
            state = hold ? XaiverUcobDrkOpeningState.WaitingForTeam :
                team ? XaiverUcobDrkOpeningState.ReleasedByTeam :
                elapsed is >= XaiverUcobDrkTeamBurst.OpeningFallbackMs ? XaiverUcobDrkOpeningState.ReleasedFallback :
                XaiverUcobDrkOpeningState.ReleasedClockUnavailable;
        return hold;
    }

    public bool ReleaseManually(bool active, int phase, long? elapsed)
    {
        if (Snapshot(active, phase) != XaiverUcobDrkOpeningState.WaitingForTeam ||
            elapsed is not (>= 0 and < XaiverUcobDrkTeamBurst.OpeningFallbackMs)) return false;
        state = XaiverUcobDrkOpeningState.ReleasedManually;
        return true; // only removes a transient veto; never dispatches an action
    }

    public void Reset()
    {
        state = XaiverUcobDrkOpeningState.Inactive;
        scopeObserved = false;
    }

    public static string Label(XaiverUcobDrkOpeningState value) => value switch
    {
        XaiverUcobDrkOpeningState.AwaitingScope => "時間軸：待確認 P1 王與戰鬥時鐘",
        XaiverUcobDrkOpeningState.WaitingForTeam => "時間軸：延後爆發，等待兩種團輔（最晚 41.5 秒）",
        XaiverUcobDrkOpeningState.ReleasedByTeam => "時間軸：團輔已確認，已放行",
        XaiverUcobDrkOpeningState.ReleasedFallback => "時間軸：41.5 秒備援，已放行",
        XaiverUcobDrkOpeningState.ReleasedManually => "手動：本場已放行，下場恢復自動",
        XaiverUcobDrkOpeningState.ReleasedClockUnavailable => "時間軸：戰鬥時鐘不可用，未限制爆發",
        _ => "P1 延後爆發：目前無作用",
    };
}
