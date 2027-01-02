using System;
using Dalamud.Game.ClientState.JobGauge.Enums;
using Dalamud.Game.ClientState.JobGauge.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.Game;
using XaiverRotation.Engine;
using GameAction = Lumina.Excel.Sheets.Action;

namespace Xaiver.Dalamud;

/// <summary>Reads the player's live PvE combo and job state. Never sends an action or selects a target.</summary>
internal static class XaiverManualPositionalPreview
{
    internal static bool IsMelee(uint job) => job is 20 or 22 or 30 or 34 or 39 or 41;

    internal static unsafe bool HasActiveNinjaMudraOrTenChiJin(IPlayerCharacter actor)
    {
        if (actor.ClassJob.RowId != 30) return false;
        foreach (var status in actor.StatusList)
            if (status.StatusId is (496 or XaiverNinjaTenChiJin.ActiveStatus) && status.SourceId == actor.EntityId &&
                float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                return true;

        // Native buttons can morph before the corresponding status appears on the player.
        // Cancel positional movement in that transition as well as during confirmed status.
        var manager = ActionManager.Instance();
        return manager != null && XaiverNinjaBurstPolicy.HasNativeSequenceMorph(
            manager->GetAdjustedActionId(XaiverNinjaBurstPolicy.NinjutsuAction),
            manager->GetAdjustedActionId(XaiverNinjaTenChiJin.Ten),
            manager->GetAdjustedActionId(XaiverNinjaTenChiJin.Chi),
            manager->GetAdjustedActionId(XaiverNinjaTenChiJin.Jin));
    }

    internal static unsafe uint ReadVerifiedDummyRearRow(IPlayerCharacter actor, IBattleNpc target)
    {
        if (target.NameId != 541) return 0;
        uint row = actor.ClassJob.RowId switch
        {
            30 => XaiverPositionalForecast.NinjaRearPositionalRow(Read(actor, target)),
            41 => XaiverPositionalForecast.ViperRearPositionalRow(Read(actor, target)),
            _ => 0,
        };
        var manager = ActionManager.Instance();
        return row != 0 && manager != null &&
               manager->GetActionStatus(ActionType.Action, row, target.GameObjectId, false) == 0 ? row : 0;
    }

    internal static unsafe string? ReadVerifiedDragoonPositional(IPlayerCharacter actor, IBattleNpc target, out uint row,
        string? acceptedPrevious = null, bool checkRecast = false, bool forPosition = false)
    {
        row = 0;
        if (actor.ClassJob.RowId != 22 || actor.CurrentHp == 0 || !XaiverPveTarget.IsAttackable(target)) return null;
        var manager = ActionManager.Instance();
        if (manager == null) return null;
        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        string? Key(uint id) => sheet.TryGetRow(id, out var action) && action.ClassJobLevel <= actor.Level
            ? XaiverLocalActionRows.Key(action) : null;
        var nativePrevious = float.IsFinite(manager->Combo.Timer) && manager->Combo.Timer > 0
            ? Key(manager->Combo.Action) : null;
        var skill = XaiverPositionalForecast.DragoonCurrentPositional(actor.Level, nativePrevious, acceptedPrevious);
        var exact = XaiverPositionalForecast.DragoonPositionalRow(skill);
        // An old Drakesbane morph on the other lane must not hide this native positional.
        // The expected root itself must still be the exact positional form.
        if (exact == 0 || Key(exact) != skill) return null;
        var adjusted = manager->GetAdjustedActionId(XaiverPositionalForecast.DragoonPositionalParentRow(exact));
        // A movement/prompt is needed during the preceding GCD, even when the game
        // is not yet accepting the confirmed next combo action. Casts still check status.
        var canPreview = !checkRecast && forPosition && XaiverPositionalForecast.IsDragoonClawOrWheel(exact);
        if (!XaiverPositionalForecast.IsExactDragoonPositional(exact, adjusted,
                canPreview || manager->GetActionStatus(ActionType.Action, exact, target.GameObjectId, checkRecast) == 0 ||
                checkRecast && !forPosition && XaiverOrdinaryGcdQueue.Ready(manager, exact, target.GameObjectId)))
            return null;
        row = exact;
        return skill;
    }

    // Read-only look-ahead shared by the display and guarded AI approach.
    // This is never used to select or submit a combat action.
    internal static unsafe string? ReadDragoonDisplay(IPlayerCharacter actor, IBattleNpc target, bool area)
    {
        if (ReadVerifiedDragoonPositional(actor, target, out _, forPosition: true) is { } exact) return exact;
        if (actor.ClassJob.RowId != 22 || actor.CurrentHp == 0 || area || !XaiverPveTarget.IsAttackable(target))
            return null;
        var manager = ActionManager.Instance();
        if (manager == null || !float.IsFinite(manager->Combo.Timer) || manager->Combo.Timer <= 0 ||
            !Plugin.DataManager.GetExcelSheet<GameAction>().TryGetRow(manager->Combo.Action, out var row))
            return null;
        var prior = XaiverLocalActionRows.Key(row);
        bool? power = null;
        var flags = Plugin.MeleeQuickOptions(22);
        if (flags.Has(XaiverMeleeQuickOption.Straight)) power = false;
        else if (flags.Has(XaiverMeleeQuickOption.Blossom)) power = true;
        else if (prior is "Drakesbane" or "True Thrust" or "Raiden Thrust")
        {
            float ReadStatus(IBattleChara unit, uint first, uint second)
            {
                foreach (var status in unit.StatusList)
                    if ((status.StatusId == first || status.StatusId == second) &&
                        status.SourceId == actor.EntityId && float.IsFinite(status.RemainingTime) &&
                        status.RemainingTime > 0)
                        return status.RemainingTime;
                return 0;
            }
            var gcd = ActionManager.GetAdjustedRecastTime(ActionType.Action, 75) / 1000f;
            if (!float.IsFinite(gcd) || gcd is < 1.8f or > 3.5f) gcd = 2.5f;
            var untilBranch = prior == "Drakesbane" ? 2 * gcd : gcd;
            power = XaiverDragoonPolicy.PreferPowerRoute(
                ReadStatus(actor, XaiverDragoonPolicy.PowerSurge, XaiverDragoonPolicy.LegacyPowerSurge) - untilBranch,
                ReadStatus(target, XaiverDragoonPolicy.ChaosThrust, XaiverDragoonPolicy.ChaoticSpring) - untilBranch,
                actor.Level >= 50, gcd);
        }
        return XaiverPositionalForecast.DragoonUpcomingPositional(actor.Level, prior, power, area);
    }

    internal static unsafe string? Read(IPlayerCharacter actor, IBattleNpc target)
    {
        var job = actor.ClassJob.RowId;
        var m = ActionManager.Instance();
        if (m == null || !IsMelee(job) || actor.CurrentHp == 0 || !XaiverPveTarget.IsAttackable(target))
            return null;

        var sheet = Plugin.DataManager.GetExcelSheet<GameAction>();
        string? ReadAction(uint row) =>
            row != 0 && sheet.TryGetRow(row, out var action) && action.ClassJobLevel <= actor.Level
                ? XaiverLocalActionRows.Key(action) : null;
        string? Adjusted(uint root) => ReadAction(m->GetAdjustedActionId(root));
        bool Own(uint row) => Remaining(row) > 0;
        float Remaining(uint row)
        {
            foreach (var status in actor.StatusList)
                if (status.StatusId == row && status.SourceId == actor.EntityId &&
                    float.IsFinite(status.RemainingTime) && status.RemainingTime > 0)
                    return status.RemainingTime;
            return 0;
        }

        var combo = float.IsFinite(m->Combo.Timer) && m->Combo.Timer > 0 ? ReadAction(m->Combo.Action) : null;
        switch (job)
        {
            case 20: // Use the same native check for prompts and AI movement.
                return XaiverVerifiedMonkSamuraiPositionals.Read(actor, target);
            case 22:
                return ReadVerifiedDragoonPositional(actor, target, out _, forPosition: true);
            case 30:
                if (HasActiveNinjaMudraOrTenChiJin(actor)) return null;
                // Below the upgrade, the native personal-burst button itself has a rear bonus.
                if (actor.Level < 92 && Own(3848) && Adjusted(2258) == "Trick Attack" &&
                    m->GetActionStatus(ActionType.Action, 2258, target.GameObjectId, false) == 0)
                    return "Trick Attack";
                if (Own(497) || Own(2690) || Own(2723)) return null;
                var stacks = Plugin.JobGauges.Get<NINGauge>().Kazematoi;
                return Verify(ManualCombo(combo, kazematoi: stacks, observed: XaiverMeleeFacing.Read(actor, target)), 2255, 3563);
            case 34:
                if (Own(2959) || Own(XaiverSamuraiQuickPolicy.RepeatReady) || Own(XaiverSamuraiQuickPolicy.Tsubame) ||
                    Own(XaiverSamuraiQuickPolicy.TendoSetsugekkaRepeat) || Own(XaiverSamuraiQuickPolicy.TendoGokenRepeat) ||
                    Adjusted(25781) == "Kaeshi: Namikiri") return null;
                if (Own(1233))
                {
                    var sam = Plugin.JobGauges.Get<SAMGauge>();
                    return Verify(XaiverPositionalForecast.SamuraiMeikyo(actor.Level, sam.HasGetsu, sam.HasKa,
                        Remaining(1298), Remaining(1299), XaiverMeleeFacing.Read(actor, target)), 7481, 7482);
                }
                return Verify(ManualCombo(combo), 7481, 7482);
            case 39:
                var reaper = Plugin.JobGauges.Get<RPRGauge>();
                if (reaper.LemureShroud > 0 || reaper.EnshroudedTimeRemaining > 0 ||
                    Own(XaiverReaperPolicy.Enshrouded)) return null;
                var gibbet = XaiverPositionalForecast.VerifiedMorph(job, Adjusted(24382));
                var gallows = XaiverPositionalForecast.VerifiedMorph(job, Adjusted(24383));
                var executioner = XaiverReaperPolicy.HasExecutioner(actor.Level, Own(XaiverReaperPolicy.Executioner),
                    gibbet == "Executioner's Gibbet" || gallows == "Executioner's Gallows");
                if (!Own(XaiverReaperPolicy.SoulReaver) && !executioner) return null;
                if (gibbet != (executioner ? "Executioner's Gibbet" : "Gibbet")) gibbet = null;
                if (gallows != (executioner ? "Executioner's Gallows" : "Gallows")) gallows = null;
                if (gibbet is null || gallows is null) return gibbet ?? gallows;
                var enhancedFlank = Own(XaiverReaperPolicy.EnhancedGibbet);
                var enhancedRear = Own(XaiverReaperPolicy.EnhancedGallows);
                return enhancedFlank != enhancedRear ? (enhancedFlank ? gibbet : gallows) :
                    XaiverMeleeFacing.Read(actor, target) == XaiverEnemyArc.Rear ? gallows : gibbet;
            case 41:
                var viper = Plugin.JobGauges.Get<VPRGauge>();
                if (viper.SerpentCombo != 0 || viper.AnguineTribute > 0 || Own(3670)) return null;
                if (viper.DreadCombo == DreadCombo.HuntersCoil) return Verify("Swiftskin's Coil", 34622);
                if (viper.DreadCombo == DreadCombo.SwiftskinsCoil) return Verify("Hunter's Coil", 34621);
                if (viper.DreadCombo == DreadCombo.Dreadwinder)
                {
                    var arc = XaiverMeleeFacing.Read(actor, target);
                    return XaiverViperProcPolicy.PreferSwiftCoil(Remaining(3668), Remaining(3669),
                        arc == XaiverEnemyArc.Flank, arc == XaiverEnemyArc.Rear)
                        ? Verify("Swiftskin's Coil", 34622) : Verify("Hunter's Coil", 34621);
                }
                if (viper.DreadCombo != 0) return null; // The AoE sequence has no positional.
                var steel = XaiverPositionalForecast.VerifiedMorph(job, Adjusted(34606));
                var reaving = XaiverPositionalForecast.VerifiedMorph(job, Adjusted(34607));
                return XaiverPositionalForecast.ViperFinisher(steel, reaving,
                    Own(XaiverViperProcPolicy.FinisherBuff(steel)), Own(XaiverViperProcPolicy.FinisherBuff(reaving)),
                    XaiverMeleeFacing.Read(actor, target));
            default:
                return null;
        }

        string? ManualCombo(string? previous, int coeurlFury = 0, int kazematoi = 0,
            XaiverEnemyArc observed = XaiverEnemyArc.Unknown) =>
            XaiverPositionalForecast.AfterWeaponskill(job, previous, actor.Level, false, false, coeurlFury, kazematoi, observed);

        string? Verify(string? forecast, params uint[] roots)
        {
            if (forecast is null) return null;
            foreach (var root in roots)
                if (Adjusted(root) == forecast) return forecast;
            return null;
        }
    }
}
