namespace XaiverRotation.Engine;

// Instance identity and raw cast target are native observations, never enmity or current target guesses.
public readonly record struct XaiverUcobSheltronTicket(uint Phase, uint BossOid, ulong Boss, uint Cast, ulong Target,
    long StartedAt, long EndsAt);

public readonly record struct XaiverUcobSheltronSample(uint BossOid, ulong Boss, uint Cast, ulong Target,
    long StartedAt, long EndsAt, bool AliveAndTargetable);

public enum XaiverSheltronPermit { Reject, Wait, Permit }

public static class XaiverUcobSheltron
{
    public const uint Action = 3542;
    private const long ResampleToleranceMs = 150;

    public static XaiverSheltronPermit Check(XaiverUcobSheltronTicket ticket, XaiverUcobSheltronSample sample,
        ulong localPlayer, long now, byte oath, bool alreadyCovered)
    {
        if (localPlayer == 0 || ticket.Target != localPlayer || !sample.AliveAndTargetable || sample.Target != localPlayer ||
            ticket.Boss == 0 || ticket.Boss != sample.Boss || ticket.BossOid != sample.BossOid || ticket.Cast != sample.Cast ||
            Math.Abs(ticket.StartedAt - sample.StartedAt) > ResampleToleranceMs ||
            Math.Abs(ticket.EndsAt - sample.EndsAt) > ResampleToleranceMs ||
            sample.StartedAt > now || Math.Min(ticket.EndsAt, sample.EndsAt) - now < 350 || alreadyCovered)
            return XaiverSheltronPermit.Reject;

        return oath >= 50 && Math.Max(ticket.EndsAt, sample.EndsAt) - now <= 2400
            ? XaiverSheltronPermit.Permit : XaiverSheltronPermit.Wait;
    }
}
