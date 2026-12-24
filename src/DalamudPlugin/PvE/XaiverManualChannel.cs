using Dalamud.Game.ClientState.Objects.SubKinds;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverManualChannel
{
    internal static bool Active(IPlayerCharacter player)
    {
        var job = player.ClassJob.RowId;
        if (XaiverManualChannelPolicy.StatusFor(job) == 0) return false;
        foreach (var status in player.StatusList)
            if (XaiverManualChannelPolicy.Active(job, status.StatusId, status.SourceId,
                player.EntityId, status.RemainingTime))
                return true;
        return false;
    }
}
