namespace XaiverRotation.Engine;

public enum XaiverDmuBombMode { None, Stay, Move }
public enum XaiverDmuControl { None, Turn, Jump, SelectSelf, RestoreTarget }
public readonly record struct XaiverDmuGazeEye(ulong Actor, float DeltaX, float DeltaZ, bool Inverted);
public readonly record struct XaiverDmuControlIntent(XaiverDmuControl Kind, bool PauseAutomaticActions,
    float Heading = 0, ulong Target = 0);
public readonly record struct XaiverDmuBombReceipt(long Serial, uint Status, bool? OwnOrderTruth,
    float Remaining, bool Active, long VerifiedResolvedSerial = 0, bool PartyOrderVerified = false);
public readonly record struct XaiverDmuMechanicFrame(uint Territory, ulong Player, bool Dead, bool ManualInput,
    long Now, ulong CurrentTarget, bool OriginalTargetStillValid, XaiverDmuBombReceipt Bomb,
    long GazeSerial, float CurrentHeading, bool GazeSourceAndWindowVerified, bool EvidenceInvalid = false);

/// <summary>Produces intents only. The consumer must attest typed object/status/effect observations, not an elapsed cue.</summary>
public sealed class XaiverDmuMechanicPolicy
{
    public const uint Territory = 1363, AccelerationBomb = 5546;
    private const float FinalAutomationSeconds = 1.5f; // local automation lead, not a reference timestamp
    private long bombSerial, retiredBombSerial, gazeSerial, retiredGazeSerial, jumpAt;
    private ulong originalTarget;
    private bool selectedSelf, selfSeen, manualOverride;
    public void Reset()
    {
        bombSerial = retiredBombSerial = gazeSerial = retiredGazeSerial = jumpAt = 0;
        originalTarget = 0;
        selectedSelf = selfSeen = manualOverride = false;
    }

    public static XaiverDmuBombMode Mode(XaiverDmuBombReceipt b) =>
        b.Active && b.PartyOrderVerified && b.Status == AccelerationBomb && b.Serial > 0 &&
        float.IsFinite(b.Remaining) && b.Remaining is > 0 and <= 7 ? b.OwnOrderTruth switch
        {
            true => XaiverDmuBombMode.Stay,
            false => XaiverDmuBombMode.Move,
            _ => XaiverDmuBombMode.None
        } : XaiverDmuBombMode.None;

    public XaiverDmuControlIntent Step(in XaiverDmuMechanicFrame frame, ReadOnlySpan<XaiverDmuGazeEye> eyes,
        bool allowFacing, bool allowBomb)
    {
        if (frame.Territory != Territory || frame.Player == 0 || frame.Dead || frame.Now < 0 || frame.EvidenceInvalid)
        {
            RetireBomb();
            retiredGazeSerial = Math.Max(retiredGazeSerial, frame.GazeSerial);
            return default;
        }

        if (allowBomb)
        {
            var bomb = frame.Bomb;
            if (bombSerial > 0 && bomb.VerifiedResolvedSerial == bombSerial)
            {
                var target = selectedSelf && !manualOverride && !frame.ManualInput &&
                    frame.CurrentTarget == frame.Player && frame.OriginalTargetStillValid ? originalTarget : 0;
                RetireBomb();
                // A captured target must be revalidated by the consumer before any restoration.
                return target != 0 ? new(XaiverDmuControl.RestoreTarget, true, Target: target) : default;
            }

            var mode = Mode(bomb);
            if (mode != XaiverDmuBombMode.None && bomb.Serial > retiredBombSerial &&
                (bombSerial == 0 || bomb.Serial == bombSerial) && bomb.Remaining <= FinalAutomationSeconds)
            {
                if (bombSerial == 0) bombSerial = bomb.Serial;
                if (selectedSelf && frame.CurrentTarget == frame.Player) selfSeen = true;
                if (frame.ManualInput || selectedSelf && frame.CurrentTarget != frame.Player &&
                    (selfSeen || frame.CurrentTarget != originalTarget)) manualOverride = true;
                if (manualOverride) return new(XaiverDmuControl.None, true);
                if (mode == XaiverDmuBombMode.Stay && !selectedSelf && frame.CurrentTarget != frame.Player)
                {
                    originalTarget = frame.CurrentTarget;
                    selectedSelf = true;
                    return new(XaiverDmuControl.SelectSelf, true, Target: frame.Player);
                }
                if (mode == XaiverDmuBombMode.Move && (jumpAt == 0 || frame.Now >= jumpAt))
                {
                    jumpAt = frame.Now + 500;
                    return new(XaiverDmuControl.Jump, true);
                }
                return new(XaiverDmuControl.None, true);
            }
            // Poll gaps or nominal expiry aren't verified resolution; never
            // restore, turn, repeat jumps or let a pending Stay send attacks.
            if (bombSerial > 0) return new(XaiverDmuControl.None, true);
        }
        else if (bombSerial > 0) RetireBomb();

        if (!allowFacing || !frame.GazeSourceAndWindowVerified)
        {
            retiredGazeSerial = Math.Max(retiredGazeSerial, frame.GazeSerial);
            return default;
        }
        if (frame.GazeSerial <= retiredGazeSerial || frame.GazeSerial < gazeSerial || eyes.Length is 0 or > 2 ||
            !float.IsFinite(frame.CurrentHeading)) return default;
        if (frame.GazeSerial == gazeSerial || frame.ManualInput ||
            !TrySafeHeading(frame.Player, frame.CurrentHeading, eyes, out var desired))
            return new(XaiverDmuControl.None, true);
        gazeSerial = frame.GazeSerial;
        return Distance(desired, frame.CurrentHeading) <= .001f
            ? new(XaiverDmuControl.None, true)
            : new(XaiverDmuControl.Turn, true, desired);
    }

    private void RetireBomb()
    {
        retiredBombSerial = Math.Max(retiredBombSerial, bombSerial);
        bombSerial = jumpAt = 0;
        originalTarget = 0;
        selectedSelf = selfSeen = manualOverride = false;
    }

    private static float Normalize(float radians) => MathF.Atan2(MathF.Sin(radians), MathF.Cos(radians));
    private static float Distance(float a, float b) => MathF.Abs(Normalize(a - b));

    public static bool TrySafeHeading(ulong player, float current, ReadOnlySpan<XaiverDmuGazeEye> eyes, out float result)
    {
        result = current;
        if (player == 0 || !float.IsFinite(current) || eyes.Length is 0 or > 2) return false;
        Span<float> centers = stackalloc float[2], widths = stackalloc float[2];
        int count = 0;
        foreach (var a in eyes)
        {
            if (a.Actor == player) continue;
            if (a.Actor == 0 || !float.IsFinite(a.DeltaX) || !float.IsFinite(a.DeltaZ) ||
                MathF.Abs(a.DeltaX) + MathF.Abs(a.DeltaZ) < .001f) return false;
            var heading = MathF.Atan2(a.DeltaX, a.DeltaZ);
            centers[count] = Normalize(heading + (a.Inverted ? MathF.PI : 0));
            widths[count++] = a.Inverted ? 3 * MathF.PI / 4 : MathF.PI / 4;
        }
        if (count == 0) return false;
        var best = float.PositiveInfinity;
        Test(current, centers[..count], widths[..count], ref best, ref result);
        for (int i = 0; i < count; ++i)
            for (int side = -1; side <= 1; side += 2)
                Test(Normalize(centers[i] + side * (widths[i] + .02f)), centers[..count], widths[..count], ref best, ref result);
        return float.IsFinite(best);

        void Test(float candidate, ReadOnlySpan<float> c, ReadOnlySpan<float> w, ref float min, ref float chosen)
        {
            for (int i = 0; i < c.Length; ++i)
                if (Distance(candidate, c[i]) <= w[i]) return;
            float cost = Distance(candidate, current);
            if (cost >= min) return;
            min = cost;
            chosen = candidate;
        }
    }
}
