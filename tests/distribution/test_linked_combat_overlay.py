from pathlib import Path
import unittest
R=Path(__file__).resolve().parents[2]
P=R/'src/DalamudPlugin'
E=R/'src/RotationEngine/PvE'
def read(p):return p.read_text()
class LinkedCombatOverlay(unittest.TestCase):
    def test_exact_pld_grid_and_two_level_control(self):
        ui=read(P/'JobCombatOptionsWindow.cs')
        pld=ui.split('if (row == Paladin)',1)[1].split('else if (row == Warrior)',1)[0]
        self.assertIn('XaiverPaladinBurstOverlay.Place(buttons',pld)
        self.assertIn('("戰逃反應", () => DrawPaladinBurstSubcontrol(false))',pld)
        self.assertIn('(magicLabel, () => DrawPaladinBurstSubcontrol(true))',pld)
        self.assertIn('XaiverPaladinBurstOverlay.Label(true, builtForBurstLevel)',pld)
        add=ui.split('void AddSkills(string label',1)[1].split('private void DrawGunbreakerStop',1)[0]
        self.assertIn('SkillRows: ids',add)
        self.assertIn('if (floatingOverlay && row == Paladin && XaiverPaladinBurstOverlay.IsFamily(ids[0])) return;',add)
        render=ui.split('private void DrawPaladinBurstSubcontrol',1)[1].split('private void DrawMeleeOption',1)[0]
        self.assertIn('Plugin.SixtyBurstEnabled(row)',render)
        self.assertIn('XaiverPaladinBurstOverlay.Effective(magic,level,master,Effective)',render)
        self.assertIn('XaiverSkillSwitches.Set(configuration.DisabledSkillsByJob,row,id,!preferred)',render)
        self.assertNotIn('SetTankAlign60For',render)
        master=ui.split('private void DrawTankAlignment60()',1)[1].split('private void DrawPaladinBurstSubcontrol',1)[0]
        self.assertIn('SetTankAlign60For',master);self.assertNotIn('DisabledSkillsByJob',master)
        self.assertIn('HoldsSixtySecondAction(job, sixtyEnabled, row, adjusted, player?.Level ?? 100)',read(P/'Plugin.cs'))
    def test_labels_derive_from_live_registries_and_do_not_change_saved_controls(self):
        ui=read(P/'JobCombatOptionsWindow.cs')
        policy=read(E/'XaiverPartyMitigationDisplay.cs')
        self.assertIn('XaiverTankDefensePolicy.Actions(job,level,XaiverTankDefenseKind.Raidwide)',policy)
        self.assertIn('XaiverPartyMitigationPolicy.Actions(job)',policy)
        self.assertIn('.Where(a=>a.Level<=level)',policy)
        self.assertNotIn('Add("自動團減"',ui)
        self.assertIn('XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label)',ui)
        self.assertIn('builtForBurstLevel != level',ui)
        for name,next_name,id in [('DrawNonTankPartyMitigation','DrawTankDefense','non-tank-party-defense'),('DrawTankRaidwide','DrawEsuna','tank-raidwide')]:
            body=ui.split('private void '+name+'()',1)[1].split('private void '+next_name+'()',1)[0]
            self.assertIn('XaiverPartyMitigationDisplay.Summary(row,level,UiZhTw.Label)',body)
            self.assertIn('enabled && available, !pvp && available',body)
            self.assertIn('DrawButton("'+id+'"',body)
        self.assertIn('SetAutoTankRaidwideFor(row, !enabled)',ui)
        self.assertIn('configuration.AutoNonTankPartyMitigationJobs.Remove(row)',ui)
        lex=read(P/'UiZhTw.OfficialActionNames.cs')
        for key in ('Feint','Addle','Troubadour','Tactician','Dismantle','Shield Samba','Magick Barrier','Tempera Grassa','Temperance','Sacred Soil','Expedient','Fey Illumination','Sun Sign','Collective Unconscious','Kerachole','Holos','Divine Veil','Shake It Off','Dark Missionary','Heart of Light'):
            self.assertIn('["'+key+'"] = ',lex)

    def test_all_existing_sixty_individuals_use_same_master(self):
        ui=read(P/'JobCombatOptionsWindow.cs')
        self.assertIn('if (!floatingOverlay || linked || row != DarkKnight || ids[0]==3624)',ui)
        self.assertIn('DrawSkills(label, description, ids, linked)',ui)
        self.assertIn('DrawMeleeOption(flag, label, description, invert, linked)',ui)
        self.assertIn('XaiverSixtySecondBurst.LinkedEffective(master',ui)
        self.assertIn('AddSkills("血壤",',ui)
        self.assertIn('AddSkills("無情",',ui)
        self.assertIn('"NoFlourish" => UiZhTw.Label("Flourish")',ui)
        self.assertIn('"NoAetherflow" => UiZhTw.Label("Energy Drain")',ui)
        self.assertIn('XaiverMeleeCombatOverlayLayout.SwapCommonSlots(row,buttons)',ui)
        self.assertIn('UiZhTw.Label("Enshroud")',ui)
        self.assertIn('UiZhTw.Label("Shadow of Death")',ui)
        self.assertIn('UiZhTw.Label("Whorl of Death")',ui)
        self.assertIn('"遠離勾刃・讀條"',ui)
    def test_monk_form_shift_priority_keeps_outer_target_scope(self):
        prep=read(P/'PvE/MonkPreparation.cs')
        self.assertLess(prep.index('if (formShiftEnabled)'),prep.index('XaiverMonkMeditation.CanPrepare'))
        self.assertIn('if(result!=Result.None)return result;',prep)
        driver=read(P/'PvE/CombatAutoRotation.cs')
        self.assertIn('quick.Has(XaiverMeleeQuickOption.FormShift) && HasMonkFormShiftTarget()',driver)
        self.assertIn('Plugin.TargetManager.Target is IBattleNpc target && XaiverPveTarget.IsAttackable(target)',driver)
        self.assertNotIn('TargetManager',prep)
