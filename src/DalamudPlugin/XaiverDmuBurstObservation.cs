using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Event-scoped object observation; no native hooks or writes to game state.</summary>
internal static class XaiverDmuBurstObservation
{
    internal static XaiverDmuMachinistBurstGate Gate { get; } = new();
    private static readonly List<XaiverDmuActorSample> Actors = new();
    private static ulong previousPlayer;
    private static bool observingDuty;
    private static XaiverDmuBurstEvidenceJournal? evidence;
    private static long firstObservedAt, sequence;
    private static bool? precedingP5Targetability, precedingOwnWildfireObserved;
    internal static IReadOnlyList<XaiverDmuBurstEvidence> EvidenceSnapshot() => evidence?.Snapshot() ?? [];

    internal static void Reset()
    {
        Gate.Reset();
        Actors.Clear();
        previousPlayer = 0;
        observingDuty = false;
        evidence = null;
        firstObservedAt = sequence = 0;
        precedingP5Targetability = precedingOwnWildfireObserved = null;
    }

    internal static void Update(long now, bool newPullOrEnd)
    {
        uint territory = Plugin.ClientState.TerritoryType;
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || territory != XaiverDmuMachinistBurstGate.Territory)
        {
            if (observingDuty) Reset();
            return;
        }
        if (newPullOrEnd)
        {
            Reset();
            return;
        }
        observingDuty = true;
        if (Plugin.Transitioning)
        {
            Gate.MarkObservationUnavailable();
            return;
        }
        if (Plugin.ObjectTable.LocalPlayer is { } player)
        {
            if (previousPlayer != 0 && player.GameObjectId != previousPlayer) Reset();
            previousPlayer = player.GameObjectId;
            if (evidence is null && previousPlayer != 0 && player.ClassJob.RowId == 31)
            {
                evidence = new(previousPlayer, 0);
                firstObservedAt = now;
            }
        }
        // Personal death and a brief combat-flag drop are not pull boundaries.
        // Keep observing the same duty even if regular action submission is stopped.
        Actors.Clear();
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc npc) continue;
            var cast = npc.IsCasting ? npc.CastActionId : 0u;
            if (npc.BaseId is not (0x4C32 or 0x4C34 or 0x4C35 or 0x482B or 0x4C37) &&
                cast is not (47908 or 47909 or 47775 or 47776 or 47777) &&
                !Gate.TracksP1Actor(npc.GameObjectId) && !XaiverDmuMachinistBurstGate.IsP1SourceCast(cast)) continue;
            // Hidden spell helpers may have no HP, but their native casts
            // remain valid after the actor-scoped P4 opener/raidwide evidence.
            var trackedBoss = npc.BaseId is 0x4C32 or 0x4C34 or 0x4C35 or 0x482B or 0x4C37 ||
                Gate.TracksP1Actor(npc.GameObjectId) || XaiverDmuMachinistBurstGate.IsP1SourceCast(cast);
            var defeated = trackedBoss && (npc.IsDead || npc.CurrentHp == 0);
            Actors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, defeated, cast, npc.CurrentHp, npc.MaxHp, npc.IsDead));
        }
        Gate.Observe(territory, CollectionsMarshal.AsSpan(Actors), now);
        var p5 = Gate.ObservedP5Instance;
        if (p5 == 0 || evidence?.BindVerifiedP5Boss(p5) != true ||
            precedingP5Targetability == Gate.IsP5Targetable) return;
        // Absence/ambiguity is not a positive untargetable object-table sample.
        if (!Gate.IsP5Targetable && !Actors.Exists(a => a.Instance == p5 && a.Oid == 0x4C37 && !a.Targetable))
            return;
        precedingP5Targetability = Gate.IsP5Targetable;
        Record(now, XaiverDmuEvidenceOrigin.ObjectTable, Gate.IsP5Targetable
            ? XaiverDmuEvidenceKind.P5Targetable : XaiverDmuEvidenceKind.P5Untargetable, p5, oid: 0x4C37);
    }

    internal static void ObserveOwnWildfire(long now, ulong target, float remaining)
    {
        if (evidence is null || !Gate.IsP5Targetable || target != Gate.ObservedP5Instance ||
            !float.IsFinite(remaining) || remaining is < 0 or > 15) return;
        bool seen = remaining > 0;
        if (precedingOwnWildfireObserved == seen) return;
        if (!seen && precedingOwnWildfireObserved is null)
        {
            precedingOwnWildfireObserved = false;
            return;
        }
        precedingOwnWildfireObserved = seen;
        // A sampled status edge is not a packet-confirmed application, removal, or damage.
        Record(now, XaiverDmuEvidenceOrigin.NativeStatus, seen ? XaiverDmuEvidenceKind.WildfireObserved :
            XaiverDmuEvidenceKind.WildfireNoLongerObserved, target, status: 861);
    }

    internal static void RecordNativeAcceptance(long now, bool medicine, ulong target)
    {
        if (evidence is null || Plugin.ClientState.TerritoryType != XaiverDmuMachinistBurstGate.Territory) return;
        Record(now, XaiverDmuEvidenceOrigin.NativeSubmissionTrace,
            medicine ? XaiverDmuEvidenceKind.MedicineAccepted : XaiverDmuEvidenceKind.WildfireAccepted, target);
    }

    private static void Record(long now, XaiverDmuEvidenceOrigin origin, XaiverDmuEvidenceKind kind,
        ulong target, uint oid = 0, uint status = 0)
    {
        evidence?.TryRecord(new(origin, kind, ++sequence, now - firstObservedAt,
            XaiverDmuMachinistBurstGate.Territory, previousPlayer, target, oid, status));
    }
}
