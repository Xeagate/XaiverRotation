namespace XaiverRotation.Engine;

public readonly record struct XaiverEncounterScope(uint Territory, uint Duty, ulong Player, ulong Boss);
public readonly record struct XaiverEncounterSubject(uint BossBaseId, uint ObjectiveBaseId, int DeadlineSeconds);
public enum XaiverObjectiveStage { Awaiting, Active, Resolved }
public readonly record struct XaiverObjectiveReadout(XaiverObjectiveStage Stage, float? RemainingSeconds);

/// <summary>Read-only encounter state. Upstream objective IDs and timing are adapted from BSD BossModReborn 7.5.8.15.</summary>
public sealed class XaiverEncounterModule
{
    private XaiverEncounterScope? scope;
    private long lastSample, objectiveStart = -1;
    private bool observedAbsence, wasActive;
    private const long MaxObservationGapMs = 750;

    public static XaiverEncounterSubject? FindSubject(uint duty) => duty switch
    {
        56 => new(0xCF, 0xD0, 35), // Ifrit: Infernal Nail
        57 => new(0xF6, 0x5E3, 62), // Titan: Titan's Heart
        _ => null
    };

    public void Reset()
    {
        scope = null;
        lastSample = 0;
        observedAbsence = false;
        wasActive = false;
        objectiveStart = -1;
    }

    public XaiverObjectiveReadout? Observe(XaiverEncounterScope current, long now, bool inCombat, bool objectiveActive)
    {
        if (!inCombat || current.Territory == 0 || current.Player == 0 || current.Boss == 0 ||
            now < 0 || FindSubject(current.Duty) is not { } module)
        {
            Reset();
            return null;
        }
        if (scope != current || now < lastSample || now - lastSample > MaxObservationGapMs)
        {
            Reset();
            scope = current;
        }
        lastSample = now;

        if (!objectiveActive)
        {
            observedAbsence = true;
            objectiveStart = -1;
            return new(wasActive ? XaiverObjectiveStage.Resolved : XaiverObjectiveStage.Awaiting, null);
        }

        // Never imply a full timer when opening the panel or recovering observations mid-mechanic.
        if (observedAbsence && !wasActive)
            objectiveStart = now;
        wasActive = true;
        return new(XaiverObjectiveStage.Active, objectiveStart < 0 ? null :
            Math.Max(0, module.DeadlineSeconds - (now - objectiveStart) / 1000f));
    }
}
