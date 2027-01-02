import unittest
from pathlib import Path
P = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"

class PartyMitigation(unittest.TestCase):
    def test_every_nontank_adapter_uses_native_safe_weave(self):
        for adapter in ("MeleeAutoRotation", "RangedAutoRotation", "MachinistAutoRotation", "CasterAutoRotation", "HealerAutoRotation"):
            src = (P/"PvE"/(adapter+".cs")).read_text()
            prefix, suffix = src.split("XaiverPartyMitigationWeave.TryUse(",1)
            self.assertIn("weave",prefix[-800:].lower(), adapter)
            self.assertIn("weavesUsed++",suffix[:220],adapter)
            self.assertIn("nextAttempt = now + XaiverWeaveBudget.RetryMilliseconds",suffix[:260],adapter)
        src=(P/"PvE/XaiverPartyMitigationWeave.cs").read_text()
        self.assertIn("Plugin.TimelinePlayback.IsArmed || Plugin.TimelinePlayback.IsAutoFollowEnabled || Plugin.TimelineExecutor.Active",src)
        self.assertIn("Plugin.TankDefenseRaidwideIn(actor.Position)",src)
        self.assertIn("XaiverNativeDamageEvidence.RaidwideCandidate",src)
        self.assertIn("XaiverTankDefensePolicy.RaidwideCast",(P/"PvE/XaiverNativeDamageEvidence.cs").read_text())
        self.assertIn("caster is null || selected.BmrOnly",src)
        self.assertIn("XaiverNativeHostileRange.Allows",src)
        self.assertIn("receipt.Accepted(selected,sameBmr,typed:gigaflare is not null)",src)
        self.assertNotIn("AreaMode",src)
        self.assertIn("!stationary || GroundAtFeet(pos) is not { } floor",src)
        self.assertIn("BGCollisionModule.RaycastMaterialFilter",src)
        self.assertIn("XaiverPartyMitigationPolicy.VerifiedGround",src)
    def test_healer_idle_window_preserves_triage_card_lucid_and_sage_preparation(self):
        src=(P/"PvE/HealerAutoRotation.cs").read_text()
        self.assertIn("bool IRotation.AllowsTargetless => true",src)
        self.assertIn("var mitigationGcdPending = localGcdPending",src)
        self.assertIn("manager->IsRecastTimerActive(ActionType.Action, sageShortGcdRow)",src)
        self.assertLess(src.index("var mitigationGcdPending = localGcdPending"),src.index("if (gcd || localGcdPending"))
        gate=src.split("var partyMitigationWindow =",1)[1].split("weavesUsed++",1)[0]
        for required in ("PartyMitigationWindow(weave, shortGcd, gcd", "enemy is null, action.Valid, need.Target != 0, cardTarget != 0, mitigationGcdPending", "need.Target == 0", "!targetlessCard", "action.Row != XaiverMpRecovery.LucidRow", "sagePreparation.OwnsPreparation", "sagePreparation.AwaitingConfirmation", "Plugin.JobGauges.Get<SGEGauge>().Eukrasia", "XaiverPartyMitigationWeave.TryUse(manager, actor, partyMitigationWindow, now, stationary)"):
            self.assertIn(required,gate)

    def test_consent_and_mch_old_option_preserved(self):
        ui=(P/"JobCombatOptionsWindow.cs").read_text()
        cfg=(P/"Configuration.cs").read_text()
        self.assertIn('XaiverPartyMitigationPolicy.Supported(row)',ui)
        self.assertIn('else Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawNonTankPartyMitigation)',ui)
        self.assertIn('XaiverPartyMitigationPolicy.SplitSupported(row)',ui)
        self.assertIn('Add(UiZhTw.Label(primary.Name),()=>DrawSplitPartyMitigation(primary))',ui)
        self.assertIn('XaiverPartyMitigationOverlayLayout.Place(row,buttons,primaryPartyMitigationIndex',ui)
        self.assertIn('configuration.SplitPartyMitigationActions',ui)
        self.assertIn('Add(UiZhTw.Label(secondary.Name),()=>DrawSplitPartyMitigation(secondary))',ui)
        self.assertLess(ui.index("if(secondaryPartyMitigation is { } secondary)"), ui.index("XaiverPartyMitigationOverlayLayout.Place(row,buttons,primaryPartyMitigationIndex"))
        melee=ui.split('if (XaiverRoleLab.Find(row).Role == "Melee")',1)[1].split('positionalGroupStart = buttons.Count;',1)[0]
        self.assertLess(melee.index("ArrangeMeleeSecondRow();"),melee.index("XaiverPartyMitigationOverlayLayout.Place"))
        self.assertIn("buttons.FindIndex(x=>x.Render==primaryRenderer)",melee)
        self.assertIn("!XaiverMeleeCombatOverlayLayout.Supported(row)",ui)
        self.assertLess(ui.index('AddObservedMedicine();',ui.index('var primaryPartyMitigationIndex')),ui.index("if(secondaryPartyMitigation is { } secondary)"))
        labels=(P/"UiZhTw.OfficialActionNames.cs").read_text()
        for action,label in (("Tactician","策動"),("Dismantle","武裝解除"),("Addle","昏亂"),("Magick Barrier","抗死")):
            self.assertIn(f'["{action}"] = "{label}"',labels)

        self.assertIn("XaiverTimelineJobControls.EffectiveSkill(row,action.Row,savedAllowed)",ui)
        weave=(P/"PvE/XaiverPartyMitigationWeave.cs").read_text()
        self.assertEqual(weave.count("XaiverPartyMitigationPolicy.ActionEnabled(job,action.Row"),2)
        self.assertIn("!Plugin.AllowsSkill(action.Parent,action.Row)",weave)
        self.assertIn("AutoNonTankPartyMitigationJobs { get; set; } = new();",cfg)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation',ui)
        self.assertIn('XaiverMachinistQuickOption.AutoMitigation', (P/"PvE/MachinistAutoRotation.cs").read_text())

if __name__ == "__main__": unittest.main()
