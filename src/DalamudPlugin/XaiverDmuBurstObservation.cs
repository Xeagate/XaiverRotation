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

    internal static void Reset()
    {
        Gate.Reset();
        Actors.Clear();
        previousPlayer = 0;
        observingDuty = false;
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
        }
        // Personal death and a brief combat-flag drop are not pull boundaries.
        // Keep observing the same duty even if regular action submission is stopped.
        Actors.Clear();
        foreach (var entry in Plugin.ObjectTable)
        {
            if (entry is not IBattleNpc npc) continue;
            var cast = npc.IsCasting ? npc.CastActionId : 0u;
            if (npc.BaseId is not (0x482B or 0x4C37) &&
                cast is not (47908 or 47909 or 47775 or 47776 or 47777)) continue;
            // Hidden spell helpers may have no HP, but their native casts
            // remain valid after the actor-scoped P4 opener/raidwide evidence.
            var defeated = (npc.BaseId is 0x482B or 0x4C37) && (npc.IsDead || npc.CurrentHp == 0);
            Actors.Add(new(npc.GameObjectId, npc.BaseId, npc.IsTargetable, defeated, cast));
        }
        Gate.Observe(territory, CollectionsMarshal.AsSpan(Actors), now);
    }
}
