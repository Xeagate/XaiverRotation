namespace XaiverRotation.Engine;

/// <summary>Receives world snapshots independently of UI visibility. Consumers only read the last scoped result.</summary>
public sealed class XaiverEncounterRuntime
{
    private readonly XaiverEncounterModule objective = new();
    private XaiverEncounterScope? activeScope;
    private XaiverObjectiveReadout? latest;
    private long sampledAt;
    public const long UiSnapshotLifetimeMs = 550;

    public void Reset()
    {
        objective.Reset();
        activeScope = null;
        latest = null;
    }

    public void Observe(XaiverEncounterScope scope, long now, bool inCombat, bool objectiveActive)
    {
        latest = objective.Observe(scope, now, inCombat, objectiveActive);
        activeScope = latest is null ? null : scope;
        sampledAt = now;
    }

    public XaiverObjectiveReadout? Read(uint territory, uint duty, ulong player, long now)
    {
        if (activeScope is not { } scope || scope.Territory != territory || scope.Duty != duty ||
            scope.Player != player || now < sampledAt || now - sampledAt > UiSnapshotLifetimeMs || latest is not { } data)
            return null;
        return data.RemainingSeconds is { } seconds ? data with
        {
            RemainingSeconds = Math.Max(0, seconds - (now - sampledAt) / 1000f)
        } : data;
    }
}
