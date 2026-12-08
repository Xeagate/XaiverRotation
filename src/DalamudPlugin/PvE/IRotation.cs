using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;

namespace Xaiver.Dalamud;

internal readonly record struct XaiverRotationActivation(
    uint Job, bool Area, IBattleNpc? Target, bool Resuming, long EncounterStartedAt, bool ObservedPull = false);

/// <summary>Built-in PvE executor lifecycle. The controller owns targeting, combat identity and recovery.
/// No external registration, pre-pull action queue or independent auto-start.</summary>
internal interface IRotation
{
    string Status { get; }
    bool AllowsTargetless => false;
    bool Halted => false;
    bool Start(XaiverRotationActivation activation);
    // Only the selector flag may change; false defers it until the current native sequence is safe.
    bool TrySetAreaMode(bool areaMode);
    void Update(IPlayerCharacter player, IBattleNpc? enemy);
    void Stop(string reason);
}
