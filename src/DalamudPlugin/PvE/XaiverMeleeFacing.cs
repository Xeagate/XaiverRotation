using System;
using System.Numerics;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Lumina.Excel.Sheets;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal static class XaiverMeleeFacing
{
    internal static XaiverEnemyArc Read(IPlayerCharacter actor, IBattleNpc target)
    {
        if (actor.Address == nint.Zero || target.Address == nint.Zero || target.CurrentHp == 0 || !target.IsTargetable)
            return XaiverEnemyArc.Unknown;
        foreach (var status in actor.StatusList)
            if (status.StatusId == XaiverPositional.TrueNorthStatus &&
                float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                return XaiverEnemyArc.Any;
        var uncertainDisregard = false;
        foreach (var status in target.StatusList)
        {
            if (status.StatusId != XaiverPositional.DirectionalDisregardStatus) continue;
            // Enemy 3808 may be permanent: the live status row can have exactly zero remaining.
            // Negative is inactive; a present but non-finite sample is uncertain, not a directional target.
            if (float.IsFinite(status.RemainingTime))
            {
                if (status.RemainingTime >= 0) return XaiverEnemyArc.Any;
            }
            else uncertainDisregard = true;
        }
        if (uncertainDisregard) return XaiverEnemyArc.Unknown;

        // Unknown/missing NPC data must not be treated as a normal directional enemy.
        try
        {
            var sheet = Plugin.DataManager.GetExcelSheet<BNpcBase>();
            if (target.BaseId == 0 || !sheet.TryGetRow(target.BaseId, out var npc))
                return XaiverEnemyArc.Unknown;
            var offset = actor.Position - target.Position;
            return XaiverPositional.Classify(new Vector2(offset.X, offset.Z), target.Rotation, !npc.IsOmnidirectional, false);
        }
        catch (Exception)
        {
            // Facing is advisory. Missing live NPC data must not stop the normal combo.
            return XaiverEnemyArc.Unknown;
        }
    }
}
