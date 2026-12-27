using System;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Lumina.Excel.Sheets;
using XaiverRotation.Engine;

namespace Xaiver.Dalamud;

/// <summary>Read-only native CFC and BNpcBase facts; no target cache, guessed life expectancy or timeline override.</summary>
internal static class XaiverSamuraiConserveObservation
{
    internal static XaiverSamuraiConservePolicy.Decision Read(IBattleNpc target, bool higanbanaAvailable,
        bool ikishotenAvailable)
    {
        // Do not disturb configured FF Logs/PTL/opener scopes, including wait/armed/retry states.
        var timelineInUse = Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled ||
            Plugin.TimelineExecutor.Active || Plugin.TimelineExecutor.RetryPending;
        if (timelineInUse || Plugin.IsTraining || Plugin.ClientState.IsPvP ||
            !Plugin.ClientState.IsLoggedIn || Plugin.Transitioning || Plugin.ViewingCutscene ||
            !Plugin.Condition[ConditionFlag.InCombat] || (!higanbanaAvailable && !ikishotenAvailable))
            return default;

        try
        {
            var targetId = target.GameObjectId;
            var baseId = target.BaseId;
            var nameId = target.NameId;
            var hp = target.CurrentHp;
            var maxHp = target.MaxHp;
            if (hp == 0 || maxHp == 0 || hp > maxHp || (ulong)hp * 100 > (ulong)maxHp * 8 ||
                nameId is 0 or 541 || baseId == 0 || targetId == 0)
                return default;
            var dutyId = Plugin.DutyState.ContentFinderCondition.RowId;
            var territory = (uint)Plugin.ClientState.TerritoryType;
            var bound = Plugin.Condition[ConditionFlag.BoundByDuty] ||
                Plugin.Condition[ConditionFlag.BoundByDuty56] || Plugin.Condition[ConditionFlag.BoundByDuty95];
            if (dutyId == 0 || !bound ||
                !Plugin.DataManager.GetExcelSheet<ContentFinderCondition>().TryGetRow(dutyId, out var duty))
                return default;

            var scope = new XaiverSamuraiConservePolicy.DutyFacts(dutyId, duty.TerritoryType.RowId,
                territory, duty.ContentType.RowId, bound, duty.HighEndDuty, duty.PvP, duty.IsInDutyFinder,
                duty.LevelingRoulette || duty.HighLevelRoulette || duty.LevelCapRoulette ||
                    duty.ExpertRoulette || duty.MSQRoulette,
                duty.TrialRoulette, duty.NormalRaidRoulette, duty.AllianceRoulette);
            if (!XaiverSamuraiConservePolicy.IsOrdinaryDuty(scope) ||
                !Plugin.DataManager.GetExcelSheet<BNpcBase>().TryGetRow(baseId, out var npc))
                return default;
            // A fresh exact target sample: rank zero and all other uncertain ranks remain unclassified.
            var facts = new XaiverSamuraiConservePolicy.TargetFacts(targetId, baseId,
                nameId, npc.Rank, hp, maxHp, XaiverPveTarget.CanDamage(target),
                (target.StatusFlags & StatusFlags.InCombat) != 0);
            if (target.GameObjectId != targetId || target.BaseId != baseId || target.NameId != nameId ||
                target.CurrentHp != hp || target.MaxHp != maxHp ||
                Plugin.ClientState.TerritoryType != territory || Plugin.DutyState.ContentFinderCondition.RowId != dutyId)
                return default;
            return XaiverSamuraiConservePolicy.Evaluate(scope, facts, inCombat: true, pvp: false,
                training: false, timelineInUse: false, higanbanaAvailable, ikishotenAvailable);
        }
        catch (Exception)
        {
            // Optional game-sheet classification must never stop the original selector if unavailable.
            return default;
        }
    }
}
