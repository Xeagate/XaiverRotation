namespace XaiverRotation.Engine;

/// <summary>Shows the first admissible proposal on a frame, never records an action submission.</summary>
public sealed class XaiverTrainingHint
{
    public const long MaximumAgeMilliseconds = 850;
    private XaiverActionTraceEntry? last;
    private bool proposedThisFrame;
    private VisualProof? visualProof;
    public readonly record struct VisualProof(XaiverTeachingPendingHighlight.Scope Scope, ulong ActionTarget, uint BaseRow, uint EffectiveRow, ushort Sent, ushort Handled);

    public bool ProposedThisFrame => proposedThisFrame;

    public void BeginFrame() => proposedThisFrame = false;

    public void Observe(uint row, string label, long now, VisualProof? proof = null)
    {
        if (proposedThisFrame || row == 0 || string.IsNullOrWhiteSpace(label) || now < 0) return;
        last = new(row, label, now);
        visualProof=proof;
        proposedThisFrame = true;
    }

    public XaiverActionTraceEntry? Read(long now) =>
        last is { } entry && now >= entry.Tick && now - entry.Tick <= MaximumAgeMilliseconds ? entry : null;

    public XaiverActionTraceEntry? ReadVerifiedRetained(long now, XaiverTeachingPendingHighlight.Scope scope,
        ushort sent, ushort handled, Func<VisualProof,bool> nativeValid)
    {
        if(Read(now) is not { } row || visualProof is not { } proof || proof.Scope!=scope ||
            proof.Scope.Target==0 || proof.ActionTarget==0 || proof.BaseRow!=row.Row || proof.EffectiveRow==0 ||
            sent!=handled || proof.Sent!=sent || proof.Handled!=handled || !nativeValid(proof)){visualProof=null;return null;}
        return row;
    }

    public void Clear()
    {
        last = null;
        visualProof=null;
        proposedThisFrame = false;
    }
}

/// <summary>Visual-only native pending action; never creates a new action proposal.
/// Exact native queue/cast evidence may outlive the normal recommendation age.
/// Sequence-only acknowledgement is bounded and cannot cross actor/job/map/target.</summary>
public sealed class XaiverTeachingPendingHighlight
{
    public readonly record struct Scope(uint Job, ulong Actor, uint Territory, ulong Target, bool InCombat);
    private Scope scope;
    private uint pending, previous;
    private ushort sequence;
    private long submittedAt;
    private bool exactQueue, receiptPending;
    private long acceptedAt;
    public const int SequenceLimitMilliseconds = 1000;

    public void Accept(Scope current, uint row, ushort sent, long now)
    {
        if (current.Job == 0 || current.Actor == 0 || row == 0 || now < 0) return;
        if (scope != current) Clear();
        scope = current;
        pending = row;
        sequence = sent;
        submittedAt = acceptedAt = now;
        exactQueue = false;
        receiptPending = true;
    }

    public uint Resolve(Scope current, uint candidate, uint queued, uint casting,
        ushort sent, ushort handled, long now, out bool held, uint adjustedQueued = 0)
    {
        held = false;
        if (current.Job == 0 || current.Actor == 0 || now < 0)
        {
            Clear();
            return 0;
        }
        if (scope != current) { Clear(); scope = current; }
        // Existing recommendation stays when either its exact native queue
        // or current cast still exists (another action may coexist).
        bool MatchesNative(uint row) => row != 0 && (row == casting || row == queued || queued != 0 && row == adjustedQueued);
        if (pending == 0 && MatchesNative(previous))
        {
            // A manually selected recommendation encountered in the exact native queue/cast.
            pending = previous;
            sequence = sent;
            submittedAt = now;
            receiptPending = false;
        }
        var receiptOnly = false;
        if (pending != 0)
        {
            if (MatchesNative(pending))
            {
                exactQueue = queued != 0 && (queued == pending || adjustedQueued == pending);
                sequence = sent;
                submittedAt = now;
                receiptPending = false;
                held = true;
            }
            else if (queued == 0 && casting == 0 && now >= submittedAt &&
                now - submittedAt <= SequenceLimitMilliseconds && sent != handled &&
                (sent == sequence || exactQueue))
            {
                // The same observed queued action entered the sent sequence.
                // Once linked, subsequent unrelated sequence changes cancel it.
                exactQueue = false;
                sequence = sent;
                receiptPending = false;
                held = true;
            }
            else if (receiptPending && queued == 0 && casting == 0 && sent == handled && sent == sequence &&
                now >= acceptedAt && now - acceptedAt <= XaiverHotbarTeachingPolicy.HintAgeMilliseconds)
            {
                // Instant confirmation may precede the first UI frame. Paint
                // its exact accepted identity once, not an unrelated forecast.
                receiptOnly = true;
                held = candidate == 0;
            }
            else { pending = 0; exactQueue = false; receiptPending = false; }
        }
        // A different native manual action is not proof of the old advice.
        // Hide that advice while the different action remains queued / casting.
        var result = held ? pending : (queued != 0 || casting != 0) && !MatchesNative(candidate) ? 0 : candidate;
        if (receiptOnly) { pending = 0; receiptPending = false; }
        previous = result;
        return result;
    }

    public void Clear()
    {
        scope = default;
        pending = previous = 0;
        sequence = 0;
        submittedAt = acceptedAt = 0;
        exactQueue = receiptPending = false;
    }
}
