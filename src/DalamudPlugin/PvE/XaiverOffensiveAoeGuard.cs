using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverOffensiveAoeGuard
{
    [ThreadStatic] private static Frame? current;

    internal static Scope Begin(IPlayerCharacter actor, IBattleNpc? target, bool paladinRotation = false, bool gunbreakerRotation = false, bool darkKnightRotation = false,
        bool machinistRotation = false, bool astrologianRotation = false, bool blackMageFlareBridge = false)
    {
        var previous = current;
        current = new Frame(actor, target, paladinRotation && actor.ClassJob.RowId == 19,
            gunbreakerRotation && actor.ClassJob.RowId == 37, darkKnightRotation && actor.ClassJob.RowId == 32,
            machinistRotation && actor.ClassJob.RowId == 31, astrologianRotation && actor.ClassJob.RowId == 33,
            blackMageFlareBridge && actor.ClassJob.RowId == 25);
        return new Scope(previous);
    }

    internal readonly struct Scope(Frame? previous) : IDisposable
    {
        public void Dispose() => current = previous;
    }

    internal static bool CandidateAllowed(uint row) =>
        current is not { } frame || frame.Allows(row, frame.Target);

    internal static bool SubmissionAllowed(uint row, ulong target) =>
        current is not { } frame || XaiverOffensiveAoePolicy.Footprint(row) is null || frame.Allows(row,
            frame.Target?.GameObjectId == target ? frame.Target : Plugin.ObjectTable.SearchById(target) as IBattleNpc);

    internal static bool AreaRoute(uint job, byte level) => job == 34
        ? XaiverOffensiveAoePolicy.SamuraiAreaRoute(level, CandidateAllowed)
        : CandidateAllowed(job switch
    {
        19 => 7381, 21 => 41, 32 => 3621, 37 => 16141,
        20 => 62, 22 => 86, 30 => 2254, 39 => 24376, 41 => 34614,
        23 => 106, 38 => 15993,
        25 => 147, 27 => 16511, 35 => 16524, 42 => 34656,
        _ => 0,
    });

    internal sealed class Frame(IPlayerCharacter actor, IBattleNpc? target, bool paladinRotation, bool gunbreakerRotation, bool darkKnightRotation,
        bool machinistRotation, bool astrologianRotation, bool blackMageFlareBridge)
    {
        internal IBattleNpc? Target => target;
        private List<XaiverAoeEnemy>? enemies;

        internal bool Allows(uint row, IBattleNpc? aim)
        {
            if (XaiverOffensiveAoePolicy.Footprint(row) is not { } footprint) return true;
            if (footprint.Shape is XaiverAoeShape.Unverified ||
                footprint.Shape is not XaiverAoeShape.SelfCircle &&
                (aim is null || !XaiverTargetSelector.CanContinueAuto(actor, aim))) return false;
            if (enemies is null)
            {
                enemies = new List<XaiverAoeEnemy>();
                if (Plugin.Condition[ConditionFlag.InCombat])
                    foreach (var obj in Plugin.ObjectTable)
                        if (obj is IBattleNpc enemy && XaiverTargetSelector.CanContinueAuto(actor, enemy))
                            enemies.Add(new XaiverAoeEnemy(enemy.GameObjectId, ToPlane(enemy.Position), enemy.HitboxRadius));
            }
            return XaiverOffensiveAoePolicy.Allows(row, ToPlane(actor.Position),
                aim != null ? ToPlane(aim.Position) : null, CollectionsMarshal.AsSpan(enemies), paladinRotation, gunbreakerRotation, darkKnightRotation,
                machinistRotation, astrologianRotation, blackMageFlareBridge);
        }
    }

    private static Vector2 ToPlane(Vector3 position) => new(position.X, position.Z);
}
