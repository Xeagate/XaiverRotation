namespace XaiverRotation.Engine;

/// <summary>Scopes optional out-of-combat self preparation; never arms the combat controller.</summary>
public sealed class XaiverReaperSoulsowReset
{
    public const uint Job = 39, Action = 24387, Status = 2594;
    public const int UnlockLevel = 82;
    private (ulong Actor, uint Territory) identity;
    private long resumeAt;

    public void Observe(ulong actor, uint territory, bool allowed, bool wiped, long now)
    {
        if (!allowed || actor == 0 || territory == 0)
        {
            identity = default;
            resumeAt = 0;
            return;
        }
        if (identity != (actor, territory))
        {
            identity = (actor, territory);
            resumeAt = now;
        }
        if (wiped) resumeAt = Math.Max(resumeAt, now + 350);
    }

    public bool CanPrepare(ulong actor, uint territory, int level, bool alive, bool inCombat,
        bool hasSoulsow, long now) => actor != 0 && territory != 0 && identity == (actor, territory) &&
        level >= UnlockLevel && alive && !inCombat && !hasSoulsow && now >= resumeAt;

    // Allow the self status/hotbar morph to arrive before retrying a confirmed client submission.
    public void Accepted(long now) => resumeAt = now + 1_500;
}
