namespace XaiverRotation.Engine;

// This is an advisory display, not an ordered gain/loss or a command.
// BossMod's public endpoints do not attest a player, source or status instance.
public sealed class XaiverDmuBossModMonitor
{
    public const uint Territory = 1363, Duty = 1094, Kefka = 0x482B, Neo = 0x4C36, Bomb = 5546;
    public const string Module = "BossMod.Dawntrail.Ultimate.DMU.DMU";

    public readonly record struct Witness(uint Player, int PartySlot, uint PartyActor, uint KefkaActor,
        uint NeoActor, uint StatusSource, int Mode);

    public readonly record struct Sample(long Tick, uint Zone, uint Content, string? ModuleType, Witness Identity,
        int PartyMatches, int KefkaCount, int NeoCount, int BombCount, float LocalSeconds,
        float? HintSeconds, int? ModeAfter);

    private Sample? previous;
    private long lastTick;
    private bool synchronized;

    public void Reset()
    {
        previous = null;
        lastTick = 0;
        synchronized = false;
    }

    // The two distinct observations are just a freshness/consistency check.
    // Any gap hides the comparison, never reporting "resolved" or "resume".
    public string? Observe(in Sample sample)
    {
        var id = sample.Identity;
        if (sample.Tick <= 0 || sample.Tick <= lastTick ||
            sample.Zone != Territory || sample.Content != Duty || sample.ModuleType != Module ||
            id.Player is 0 or 0xE0000000 || id.PartyActor != id.Player || id.PartySlot is < 0 or >= 8 ||
            sample.PartyMatches != 1 || sample.KefkaCount != 1 || sample.NeoCount != 1 || sample.BombCount != 1 ||
            id.KefkaActor is 0 or 0xE0000000 || id.NeoActor is 0 or 0xE0000000 ||
            id.KefkaActor == id.NeoActor || id.KefkaActor == id.Player || id.NeoActor == id.Player ||
            // Source-less client statuses are permitted for display only.
            id.StatusSource is not (0 or 0xE0000000) && id.StatusSource != id.NeoActor && id.StatusSource != id.KefkaActor ||
            id.Mode is not (1 or 3) || sample.ModeAfter != id.Mode ||
            sample.LocalSeconds is not (> 0 and <= 7) || sample.HintSeconds is not (> 0 and <= 7) ||
            Math.Abs(sample.LocalSeconds - sample.HintSeconds.Value) > .35f)
        {
            Reset();
            return null;
        }

        lastTick = sample.Tick;
        if (previous is not { } prior || prior.Identity != id || sample.Tick - prior.Tick > 350)
        {
            previous = sample;
            synchronized = false;
            return null;
        }
        var elapsed = (sample.Tick - prior.Tick) * .001f;
        var localDelta = prior.LocalSeconds - sample.LocalSeconds;
        var hintDelta = prior.HintSeconds.GetValueOrDefault() - sample.HintSeconds.Value;
        if (localDelta < -.025f || hintDelta < -.025f ||
            Math.Abs(localDelta - elapsed) > .15f || Math.Abs(hintDelta - elapsed) > .15f)
        {
            Reset();
            return null;
        }
        if (sample.Tick - prior.Tick >= 100)
        {
            synchronized = localDelta > .02f && hintDelta > .02f;
            previous = sample;
        }
        if (!synchronized) return null;

        // BossMod.Components.StayMove maps Stay to Pyretic (1) and Move
        // to Freezing (3). NoMovement (2) is a different requirement.
        var hint = id.Mode == 1 ? "靜" : "動";
        return $"本人加速度炸彈 {sample.LocalSeconds:F1} 秒　BMR 同期提示：{hint}（僅供對照）";
    }
}
