namespace XaiverRotation.Engine;

/// <summary>Re-arms preparation, never the automatic combat controller.</summary>
public sealed class XaiverReaperSoulsowReset
{
    public const uint Job = 39, Action = 24387, Status = 2594;
    public const int UnlockLevel = 82;
    private const long GraceMilliseconds = 30_000;
    private (ulong Actor, uint Territory) identity;
    private long authorizedUntil = -1, pendingUntil = -1;
    private bool sawArmedCombat;

    public void Observe(ulong actor, uint territory, bool allowed, bool armed, bool alive, bool inCombat, bool wiped, long now)
    {
        if (!allowed || actor == 0 || territory == 0)
        {
            Clear();
            return;
        }
        if (identity != (actor, territory))
        {
            Clear();
            identity = (actor, territory);
        }

        if (armed && (inCombat || !alive)) authorizedUntil = now + GraceMilliseconds;
        if (wiped)
        {
            if (armed || now <= authorizedUntil) pendingUntil = now + GraceMilliseconds;
            authorizedUntil = -1;
            sawArmedCombat = false;
            return;
        }
        if (inCombat && alive)
        {
            pendingUntil = -1;
            sawArmedCombat = armed;
            if (!armed) authorizedUntil = -1;
        }
        else if (!inCombat && alive && sawArmedCombat && armed)
        {
            pendingUntil = now + GraceMilliseconds;
            sawArmedCombat = false;
        }
        else if (alive && !armed && now > pendingUntil)
        {
            sawArmedCombat = false;
            authorizedUntil = -1;
        }
    }

    public bool Pending(ulong actor, uint territory, long now) =>
        identity == (actor, territory) && pendingUntil >= 0 && now <= pendingUntil;

    public void Complete() => pendingUntil = -1;

    public void Clear()
    {
        identity = default;
        authorizedUntil = pendingUntil = -1;
        sawArmedCombat = false;
    }
}
