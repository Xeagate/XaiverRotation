using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Names the first existing tank runtime veto; does not change its order or authority.</summary>
internal static class XaiverTankRuntimeDiagnostics
{
    internal static unsafe XaiverDecisionReason? BusyReason(ActionManager* manager, IPlayerCharacter actor, long now)
    {
        if (manager == null) return XaiverDecisionReason.TankActionManagerUnavailable;
        if (manager->ActionQueued) return XaiverDecisionReason.NativeQueuePending;
        if (Plugin.WaitingForActionConfirmation(manager, now)) return XaiverDecisionReason.NativeConfirmationPending;
        if (!float.IsFinite(manager->AnimationLock)) return XaiverDecisionReason.NativeInvalidAnimationLock;
        if (manager->AnimationLock > 0 && !XaiverTeachingForecast.Active) return XaiverDecisionReason.AnimationLock;
        if ((actor.StatusFlags & StatusFlags.IsCasting) != 0) return XaiverDecisionReason.NativeCasting;
        return null;
    }

    internal static XaiverDecisionReason? GcdRemainingReason(float remaining) =>
        !float.IsFinite(remaining) ? XaiverDecisionReason.TankInvalidGcdRemaining : null;

    internal static XaiverDecisionReason? DrkGaugeReason(int gauge) =>
        gauge > 100 ? XaiverDecisionReason.TankInvalidDrkGauge : null;
}
