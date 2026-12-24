namespace XaiverRotation.Engine;

/// <summary>One local, explicitly armed attempt. No pulling or casting is performed by this class.</summary>
public sealed class XaiverOpenerSequence
{
    private IReadOnlyList<XaiverOpenerAction> actions = [];
    private int index;
    private int issuedIndex = -1;
    private int acceptedGcdSlot;
    private int confirmedWeaves;
    private const int ReadinessPollMs = 25;
    private const int NativeRejectBackoffMs = 100;
    private const int CountdownRewindToleranceMs = 250;
    private const int CountdownHandoffGraceMs = 2000;
    private long nextAttempt;
    private long shortestCountdown = long.MaxValue;
    private long incompletePullAt = -1;
    private bool sawCountdown;
    private bool inCombat;

    public bool IsActive => index < actions.Count;
    public int ConfirmedWeaves => confirmedWeaves;
    public int StepIndex => index;
    public XaiverOpenerAction? PendingStep => IsActive ? actions[index] : null;

    // Read-only queue inspection: do not call Next(), which advances timing and skipping.
    public int PendingCount => Math.Max(0, actions.Count - index);
    public XaiverOpenerAction? PeekPending(int offset) =>
        offset >= 0 && offset < PendingCount ? actions[index + offset] : null;

    public void Arm(IReadOnlyList<XaiverOpenerAction> plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        // Arm a snapshot so editing or replacing the original list cannot alter
        // a plan after the caller has authorized and checked it.
        var snapshot = plan.ToArray();
        Stop();
        actions = snapshot;
    }

    public void Stop()
    {
        actions = [];
        index = 0;
        issuedIndex = -1;
        acceptedGcdSlot = 0;
        confirmedWeaves = 0;
        nextAttempt = 0;
        incompletePullAt = -1;
        shortestCountdown = long.MaxValue;
        sawCountdown = inCombat = false;
    }

    // Input (negative while counting down, nonnegative in combat) comes from observed native state only.
    // Invalid/stale/cancelled countdowns never start a replacement pull or replay already accepted steps.
    public XaiverOpenerAction? Next(long now, bool combat, long elapsed, long? countdown,
        Action<int, XaiverOpenerAction, XaiverTimelineJournalState, long>? skipped = null,
        Func<XaiverOpenerAction, bool>? allowed = null)
    {
        // Submission is synchronous; only a candidate from this observation
        // may be acknowledged. A later poll invalidates the old handoff.
        issuedIndex = -1;
        if (!IsActive) return null;
        if (incompletePullAt >= 0 && (now < incompletePullAt || now - incompletePullAt > CountdownHandoffGraceMs))
        { Stop(); return null; }
        if (combat)
        {
            incompletePullAt = -1;
            inCombat = true;
            while (IsActive && actions[index].At < 0)
            {
                skipped?.Invoke(index, actions[index], XaiverTimelineJournalState.Expired, elapsed);
                index++;
            }
        }
        else
        {
            if (inCombat) { Stop(); return null; }
            if (countdown is not (> 0 and <= 120_000))
            {
                if (sawCountdown && shortestCountdown > 400) { Stop(); return null; }
                if (sawCountdown && incompletePullAt < 0) incompletePullAt = now;
                return null;
            }
            // Once the clock has vanished near zero, only actual combat may
            // finish the handoff. A visible timer is not proof of the same pull.
            if (incompletePullAt >= 0 ||
                (sawCountdown && countdown.Value > shortestCountdown + CountdownRewindToleranceMs))
            {
                Stop();
                return null;
            }
            shortestCountdown = Math.Min(shortestCountdown, countdown.Value);
            sawCountdown = true;
            elapsed = -countdown.Value;
        }

        while (IsActive)
        {
            var step = actions[index];
            XaiverTimelineJournalState reason;
            if (elapsed >= step.ExpiresAt) reason = XaiverTimelineJournalState.Expired;
            else if (combat && step.Kind == XaiverOpenerActionKind.Ability && step.Slot != acceptedGcdSlot)
                reason = XaiverTimelineJournalState.MissingGcd;
            else
            {
                if (elapsed < step.At) return null; // Keep future steps eligible if the switch is turned back on.
                if (allowed?.Invoke(step) == false) reason = XaiverTimelineJournalState.SkillDisabled;
                else
                {
                    if (now < nextAttempt) return null;
                    nextAttempt = now + ReadinessPollMs;
                    issuedIndex = index;
                    return step;
                }
            }
            skipped?.Invoke(index, step, reason, elapsed);
            index++;
        }
        return null;
    }

    // Only an actual declined native submission gets the longer retry delay. A readiness
    // or animation-lock poll must not consume the full short-GCD weave window.
    public void BackoffNativeReject(long now)
    {
        if (!IsActive || issuedIndex != index) return;
        issuedIndex = -1;
        nextAttempt = Math.Max(nextAttempt, now + NativeRejectBackoffMs);
    }

    // A native GCD observed before the zero slot is definitive: never retry
    // the pre-GCD ability after the first GCD has already begun.
    public bool SkipIssuedZeroGcd()
    {
        if (!IsActive || issuedIndex != index || !actions[index].BeforeFirstGcd) return false;
        issuedIndex = -1;
        index++;
        return true;
    }

    public void Accepted()
    {
        if (!IsActive || issuedIndex != index) return;
        issuedIndex = -1;
        var accepted = actions[index++];
        if (accepted.Kind == XaiverOpenerActionKind.Gcd)
        {
            acceptedGcdSlot = accepted.Slot;
            confirmedWeaves = 0;
        }
        else if (accepted.At >= 0 && accepted.Kind == XaiverOpenerActionKind.Ability && accepted.Slot == acceptedGcdSlot)
            confirmedWeaves++;
    }
}
