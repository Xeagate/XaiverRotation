namespace XaiverRotation.Engine;

/// <summary>A display selection; never changes the active job or any saved profile.</summary>
public sealed class XaiverJobWorkspaceSelection
{
    private uint observedLiveJob;
    private bool followOnNextView = true;

    public uint Selected { get; private set; } = XaiverRoleLab.Jobs[0].Row;

    public void FollowOnNextView() => followOnNextView = true;

    public void Observe(uint currentJob)
    {
        var live = XaiverRoleLab.Find(currentJob).Row;
        if (live == 0) return; // Keep the last selection when the actor temporarily vanishes or is unsupported.
        if (followOnNextView || observedLiveJob != live) Selected = live;
        observedLiveJob = live;
        followOnNextView = false;
    }

    public void Browse(uint job)
    {
        if (XaiverRoleLab.Find(job).Row != 0) Selected = job;
    }
}
