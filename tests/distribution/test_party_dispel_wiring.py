"""The role-specific live entrypoints must still own the sole native dispatch."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"
PVE = ROOT / "PvE"


def ordered(case, source, *patterns):
    pos = 0
    for pattern in patterns:
        match = source.find(pattern, pos)
        case.assertNotEqual(match, -1, pattern)
        pos = match + len(pattern)


class PartyDispelWiring(unittest.TestCase):
    def test_readonly_shared_esuna_reservation_never_confirms_early(self):
        live = (PVE / "XaiverPartyDispel.cs").read_text()
        wrapper = live.split("FindForSharedGcdReservation(", 1)[1].split("private unsafe XaiverDispelCandidate FindCore", 1)[0]
        for guard in ("!XaiverDispelPolicy.Healer(expectedJob)", "!XaiverOrdinaryGcdQueue.Active", "additional >= 0 && additional != shared", "reserveSharedGcd: true"):
            self.assertIn(guard, wrapper)
        self.assertNotIn("UseAction", wrapper)
        self.assertIn("policy.Confirm(plan, Find(manager, plan.Job))", live)
        healer = (PVE / "HealerAutoRotation.cs").read_text()
        self.assertIn("else if (MayReserveEsuna())", healer)
        self.assertIn("if (!action.Valid && gcd &&", healer)
        self.assertIn("dispel.FindForSharedGcdReservation(manager, job, row).Target != 0", healer)

    def test_controls_and_boundaries(self):
        config = (ROOT / "Configuration.cs").read_text()
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text()
        self.assertIn("HashSet<uint> AutoEsunaJobs { get; set; } = new();", config)
        ordered(self, ui, "if (XaiverDispelPolicy.Healer(row))", 'Add("自動驅散", DrawEsuna)',
                'AddBard(XaiverBardQuickOption.AutoPaean', "private void DrawEsuna()",
                "configuration.AutoEsunaJobs.Remove(row)", "configuration.AutoEsunaJobs.Add(row)", "configuration.Save()")
        live = (PVE / "XaiverPartyDispel.cs").read_text()
        ordered(self, live, "actor.ClassJob.RowId != expectedJob", "AutoPaean", "AutoEsunaJobs", "ActionFor(",
                "ConditionFlag.InCombat", "IsPvP", "Plugin.AllowsSkill(row)", "ActionQueued",
                "WaitingForActionConfirmation", "GetAdjustedActionId", "IsRecastTimerActive",
                "XaiverLocalActionRows.Key", "ClassJobLevel", "Inspect(actor)", "Plugin.PartyList[i]?.GameObject is IPlayerCharacter",
                "Eligible(", "StatusFlags.Hostile", "member.StatusList", "TryGetRow(status.StatusId",
                "Removable(data.CanDispel", "GetActionStatus(ActionType.Action, row, candidate.Target) == 0",
                "target == plan.Target", "policy.Confirm(plan, Find(manager, plan.Job))")
        for forbidden in ("TargetManager", "UseAction(", "WatchList", "AccelerationBomb"):
            self.assertNotIn(forbidden, live)

    def test_gcd_weave_and_acceptance(self):
        dispatch = (PVE / "CombatAutoRotation.cs").read_text()
        self.assertIn("else if (supportSession) activeRotation?.Update(actor, null)", dispatch)
        self.assertIn("executor.Update(actor, target);", dispatch)
        healer = (PVE / "HealerAutoRotation.cs").read_text()
        ordered(self, healer, "if (need.Target != 0)", "ChooseTriage(", "else if (gcd &&", "sagePreparation.AwaitingConfirmation",
                "dispel.Find(manager, job)", "new(XaiverDispelPolicy.Esuna, cleanse.Target", "else if (hasEnemy && gcd)",
                "Plugin.TrainingBlocksSubmission", "!dispel.Confirm(manager, cleanse, action.Row, action.Target)",
                "if (!manager->UseAction(ActionType.Action, action.Row, action.Target))", "return;",
                "dispel.Accepted(cleanse, now)", "localGcdPending = true")
        preview = (PVE / "RangedLivePreview.cs").read_text()
        ordered(self, preview, "automatic && weave ? FindBardUtility()", "AutoPaean", "Dispel.Find(manager, Bard)",
                "TryReady(manager, actions, plan.Target", "return paean with { Cleanse = plan }")
        ranged = (PVE / "RangedAutoRotation.cs").read_text()
        ordered(self, ranged, "XaiverWeaveBudget.CanWeave", "Row: 3561 or 7408", "Submit(m, support, weave: true)",
                "if (support.Row == XaiverDispelPolicy.Paean) return;", "private unsafe bool Submit",
                "IsCandidateReady", "Plugin.TrainingBlocksSubmission", "!weave || !policy.Dispel.Confirm",
                "manager->UseAction(ActionType.Action, action.Row, action.Target)", "return false;",
                "policy.Dispel.Accepted(action.Cleanse, acceptedAt)")
