using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

internal sealed class XaiverStandaloneGazeAssist
{
    private long nextTurn;

    internal unsafe bool Tick(long now)
    {
        if (!Plugin.ClientState.IsLoggedIn || Plugin.ClientState.IsPvP || Plugin.Transitioning ||
            Plugin.ViewingCutscene || !Plugin.Condition[ConditionFlag.InCombat] || Plugin.Condition[ConditionFlag.Unconscious] ||
            Plugin.Condition[ConditionFlag.Mounted] || Plugin.Condition[ConditionFlag.InFlight] ||
            Plugin.ClientState.TerritoryType != XaiverStandaloneGaze.Territory ||
            Plugin.DutyState.ContentFinderCondition.RowId != XaiverStandaloneGaze.Duty ||
            Plugin.ObjectTable.LocalPlayer is not { CurrentHp: > 0 } actor || actor.GameObjectId is 0 or 0xE0000000)
            return false;

        // Only one expected boss can own the window. Never infer intent from the selected target.
        IBattleNpc? eye = null;
        foreach (var obj in Plugin.ObjectTable)
        {
            if (obj is not IBattleNpc { CurrentHp: > 0, IsCasting: true } enemy ||
                !XaiverStandaloneGaze.Matches(Plugin.ClientState.TerritoryType,
                    Plugin.DutyState.ContentFinderCondition.RowId, enemy.BaseId, enemy.CastActionId) ||
                (ActionType)enemy.CastActionType != ActionType.Action) continue;
            if (eye != null) return false;
            eye = enemy;
        }
        if (eye == null) return false;
        var decision = XaiverStandaloneGaze.Evaluate(actor.Position, eye.Position, actor.Rotation,
            eye.CurrentCastTime, eye.TotalCastTime);
        if (!decision.HoldNewActions) return false;
        // Don't interrupt a cast or edit the game's auto-facing configuration.
        var am = ActionManager.Instance();
        if (decision.Turn && !actor.IsCasting && now >= nextTurn && am != null)
        {
            var lookAt = decision.LookAt;
            nextTurn = now + 90;
            am->AutoFaceTargetPosition(&lookAt);
        }
        return true;
    }
}
