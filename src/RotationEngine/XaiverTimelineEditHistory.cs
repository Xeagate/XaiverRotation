namespace XaiverRotation.Engine;

/// <summary>Bounded document-level undo/redo. Snapshots never refer to the loaded combat plan.</summary>
public sealed class XaiverTimelineEditHistory
{
    private const int MaxSnapshots = 51; // current document and up to 50 edits
    private const int MaxStoredChars = 8 * XaiverTimelinePlan.MaxJsonChars;
    private readonly List<(string Json, Guid? RecentId, XaiverTimelineFileOrigin? FileOrigin)> snapshots = new();
    private int current = -1;
    private uint? editGroup;
    private bool currentUntracked;
    public bool CanUndo => current > 0 || currentUntracked && current >= 0;
    public bool CanRedo => !currentUntracked && current >= 0 && current + 1 < snapshots.Count;

    public Guid? CurrentRecentId => !currentUntracked && current >= 0 ? snapshots[current].RecentId : null;

    public XaiverTimelineFileOrigin? CurrentFileOrigin => !currentUntracked && current >= 0 ? snapshots[current].FileOrigin : null;

    public void EndGroup() => editGroup = null;

    public void Record(string snapshot, uint? group = null, Guid? recentId = null, XaiverTimelineFileOrigin? fileOrigin = null)
    {
        if (!currentUntracked && current >= 0 && snapshots[current] == (snapshot, recentId, fileOrigin)) return;
        if (current + 1 < snapshots.Count) snapshots.RemoveRange(current + 1, snapshots.Count - current - 1);
        if (snapshot.Length > XaiverTimelinePlan.MaxJsonChars)
        {
            currentUntracked = true;
            EndGroup();
            return;
        }
        if (!currentUntracked && current > 0 && group is not null && editGroup == group)
            snapshots[current] = (snapshot, recentId, fileOrigin);
        else
        {
            snapshots.Add((snapshot, recentId, fileOrigin));
            current++;
        }
        currentUntracked = false;
        editGroup = group;
        var chars = snapshots.Sum(s => s.Json.Length);
        while (snapshots.Count > MaxSnapshots || chars > MaxStoredChars)
        {
            chars -= snapshots[0].Json.Length;
            snapshots.RemoveAt(0);
            current--;
        }
    }

    public string? Undo()
    {
        if (!CanUndo) return null;
        EndGroup();
        if (currentUntracked) currentUntracked = false;
        else current--;
        return snapshots[current].Json;
    }

    public string? Redo()
    {
        if (!CanRedo) return null;
        EndGroup();
        return snapshots[++current].Json;
    }
}
