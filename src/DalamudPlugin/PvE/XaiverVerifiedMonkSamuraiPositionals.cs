using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Read-only native confirmation for the scoped manual-movement bridge, not UI advice.</summary>
internal static class XaiverVerifiedMonkSamuraiPositionals
{
    internal static unsafe string? Read(IPlayerCharacter actor, IBattleNpc target)
    {
        var m = ActionManager.Instance();
        var job = actor.ClassJob.RowId;
        if (m == null || job is not (20 or 34) || actor.CurrentHp == 0 || !XaiverPveTarget.IsAttackable(target))
            return null;

        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        string? Name(uint row) =>
            row != 0 && sheet.TryGetRow(row, out var action) && action.ClassJobLevel <= actor.Level
                ? XaiverLocalActionRows.Key(action) : null;
        bool VerifyAvailable(string? forecast, uint root)
        {
            if (forecast is null || root == 0) return false;
            var adjusted = m->GetAdjustedActionId(root);
            return Name(adjusted) == forecast && Plugin.AllowsSkill(root, adjusted) &&
                m->GetActionStatus(ActionType.Action, adjusted, target.GameObjectId, false) == 0;
        }
        float Remaining(uint row)
        {
            foreach (var status in actor.StatusList)
                if (status.StatusId == row && status.SourceId == actor.EntityId &&
                    float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                    return status.RemainingTime;
            return 0;
        }
        bool Own(uint row) => Remaining(row) > 0;

        if (job == 20)
        {
            if (!Own(109) || Own(110) || Own(2513) || Own(3842) || Own(3843)) return null;
            bool VerifyCoeurl(string? skill)
            {
                var (root, exact) = skill switch
                {
                    "Demolish" => (66u, 66u),
                    "Snap Punch" => (56u, 56u),
                    "Pouncing Coeurl" => (56u, 36947u),
                    _ => (0u, 0u),
                };
                if (exact == 0 || Name(exact) != skill || !Plugin.AllowsSkill(root, exact)) return false;
                var adjusted = m->GetAdjustedActionId(root);
                // The high-level button can be exposed under its exact row before the
                // base hotbar row has morphed. Accept only the matching native action.
                if (adjusted != exact && (adjusted != root || m->GetAdjustedActionId(exact) != exact))
                    return false;
                return m->GetActionStatus(ActionType.Action, exact, target.GameObjectId, false) == 0;
            }
            string? Coeurl(int fury) => XaiverPositionalForecast.AfterWeaponskill(job, "True Strike",
                actor.Level, false, false, fury, 0, XaiverEnemyArc.Unknown);
            var coeurl = Coeurl(Plugin.JobGauges.Get<MNKGauge>().CoeurlFury);
            // Match the normal form route. A disabled/unavailable rear Demolish can
            // fall back only to the truly executable flank Snap Punch/Pouncing Coeurl.
            if (coeurl == "Demolish" && VerifyCoeurl(coeurl)) return coeurl;
            var flank = coeurl == "Demolish" ? Coeurl(1) : coeurl;
            return VerifyCoeurl(flank) ? flank : null;
        }

        if (Own(2959) || Own(XaiverSamuraiQuickPolicy.RepeatReady) || Own(XaiverSamuraiQuickPolicy.Tsubame) ||
            Own(XaiverSamuraiQuickPolicy.TendoSetsugekkaRepeat) || Own(XaiverSamuraiQuickPolicy.TendoGokenRepeat) ||
            Name(m->GetAdjustedActionId(25781)) == "Kaeshi: Namikiri") return null;
        if (Own(XaiverSamuraiQuickPolicy.MeikyoActive))
        {
            var sam = Plugin.JobGauges.Get<SAMGauge>();
            foreach (var finisher in XaiverSamuraiQuickPolicy.MeikyoFinisherOrder(actor.Level,
                         sam.HasGetsu, sam.HasKa, sam.HasSetsu, Remaining(1298), Remaining(1299),
                         XaiverMeleeFacing.Read(actor, target)))
            {
                if (!VerifyAvailable(finisher, SamuraiRoot(finisher))) continue;
                return XaiverPositional.ForAction(finisher) == XaiverPositionalNeed.None ? null : finisher;
            }
            return null;
        }

        var combo = float.IsFinite(m->Combo.Timer) && m->Combo.Timer > 0 ? Name(m->Combo.Action) : null;
        var comboFinisher = XaiverPositionalForecast.AfterWeaponskill(job, combo, actor.Level, false,
            false, 0, 0, XaiverEnemyArc.Unknown);
        return VerifyAvailable(comboFinisher, SamuraiRoot(comboFinisher)) ? comboFinisher : null;
    }

    private static uint SamuraiRoot(string? skill) => skill switch
    {
        "Yukikaze" => 7480,
        "Gekko" => 7481,
        "Kasha" => 7482,
        _ => 0,
    };
}
