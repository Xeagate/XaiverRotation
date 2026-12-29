using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Recheck the real shared GCD immediately before an ordinary combat weave.
/// A decision made earlier in the frame must not consume the next GCD window.
/// This guard only rejects; it never submits, clears a queue or changes a clock.</summary>
internal static class XaiverTankWeaveHandoff
{
    internal static unsafe XaiverDecisionReason? Blocked(ActionManager* manager, IPlayerCharacter? actor,
        uint gcdReference, int used, long now, bool medicine = false)
    {
        if (manager == null || actor == null || gcdReference == 0)
            return XaiverDecisionReason.TankActionManagerUnavailable;
        if (XaiverTankRuntimeDiagnostics.BusyReason(manager, actor, now) is { } busy)
            return busy;
        // Do not consume the next GCD when the frame's earlier weave window has expired.
        if (!manager->IsRecastTimerActive(ActionType.Action, gcdReference))
            return XaiverDecisionReason.NoWeaveWindow;
        var cycle = manager->GetRecastTime(ActionType.Action, gcdReference);
        var elapsed = manager->GetRecastTimeElapsed(ActionType.Action, gcdReference);
        if (!float.IsFinite(cycle) || !float.IsFinite(elapsed) || cycle <= 0 || elapsed < 0)
            return XaiverDecisionReason.TankInvalidGcdRemaining;
        var remaining = cycle - elapsed;
        var shortCycle = XaiverWeaveBudget.IsShortCycle(cycle);
        if (!XaiverWeaveBudget.CanWeave(used, remaining, shortCycle, manager->AnimationLock) ||
            medicine && !XaiverMachinistLivePolicy.MayUseBurstMedicine(used != 0, shortCycle, remaining, true, false))
            return XaiverDecisionReason.NoWeaveWindow;
        return null;
    }
}
