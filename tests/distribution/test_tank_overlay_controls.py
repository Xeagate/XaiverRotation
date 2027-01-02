import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
PLUGIN = ROOT / "src/DalamudPlugin"
OVERLAY = (PLUGIN / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
TANK = (PLUGIN / "PvE/TankAutoRotation.cs").read_text(encoding="utf-8")
PINS = (ROOT / "src/RotationEngine/PvE/XaiverPveActionIdentity.cs").read_text(encoding="utf-8")


def job_controls(job):
    return OVERLAY.split(f"(row == {job})\n", 1)[1].split("else if", 1)[0]


class TankOverlayControlsTests(unittest.TestCase):
    def test_switches_use_exact_native_pve_action_rows(self):
        expected = {
            "Paladin": [[20], [7383, 36921]],
            "Warrior": [[46], [7387], [36925], [3549], [38, 7389], [52]],
            "DarkKnight": [
                [3624], [7392], [3641], [7391], [16472], [36932], [3625, 7390],
                [16466, 16469], [16467, 16470], [25757], [3643], [3639], [25755],
            ],
        }
        for job, rows in expected.items():
            branch = job_controls(job)
            bindings = [
                [int(row) for row in match[1].split(", ")]
                for match in re.finditer(r'AddSkills\("[^"]+", "[^"]+", (\d+(?:, \d+)*)\);', branch)
            ]
            self.assertEqual(rows, bindings, job)
            names = {
                int(row): action
                for row, action in re.findall(r'\[(\d+)\] = \(\d+, \d+, false, "([^"]+)"\)', PINS)
            }
            for group in bindings:
                for row in group:
                    self.assertIn(f'"{names[row]}"', TANK)
            self.assertNotIn("DrawArea", branch)
        self.assertEqual(OVERLAY.count('Add("單體／群體", DrawArea);'), 1)
        self.assertIn('"群體", area', OVERLAY)

    def test_dark_knight_overlay_shows_strategies_without_removing_skill_settings(self):
        branch = job_controls("DarkKnight")
        self.assertIn('Add("預留3000MP", DrawDarkKnightReserve);', branch)
        skills = OVERLAY.split("void AddSkills(string label", 1)[1].split("private void DrawGunbreakerStop", 1)[0]
        self.assertIn("SkillRows: ids", skills)  # Existing timeline keys are still registered.
        self.assertIn("if (!floatingOverlay || linked || row != DarkKnight || ids[0]==3624)", skills)
        self.assertIn("XaiverSixtySecondBurst.GroupedSkillControl(row,builtForBurstLevel,ids)", skills)
        self.assertIn("Add(label, () => DrawSkills(label, description, ids, linked));", skills)
        self.assertIn("if (!XaiverTankDefensePolicy.Supported(row) || !floatingOverlay)\n            AddOption(XaiverJobCombatOption.AllowSelfProtection", OVERLAY)
        configs = (PLUGIN / "Configuration.cs").read_text(encoding="utf-8")
        self.assertIn("public bool DarkKnightReserveMp { get; set; } = false;", configs)
        reserve = OVERLAY.split("private void DrawDarkKnightReserve()", 1)[1].split("private void DrawPaladinRangedSwitch()", 1)[0]
        self.assertNotIn("AutoTankDefenseJobs", reserve)
        self.assertNotIn("autoDefense", reserve)
        self.assertNotIn("lockedOn:", reserve)
        self.assertIn("ReserveEnabled(configuration.DarkKnightReserveMp)", reserve)
        self.assertIn('"預留3000MP", shown, !pvp, help', reserve)
        self.assertIn('"傾瀉資源", shown, !pvp, help', reserve)
        self.assertIn('Add("傾瀉資源", DrawDarkKnightDump);', branch)
        self.assertIn("SelectDarkKnightReserve(true)", reserve)
        self.assertIn("SelectDarkKnightReserve(false)", reserve)
        self.assertIn("var shown = !XaiverDarkKnightPolicy.ReserveEnabled(configuration.DarkKnightReserveMp)", reserve)
        self.assertIn("configuration.DarkKnightReserveMp = reserve", reserve)
        self.assertIn("configuration.Save()", reserve)

    def test_paladin_overlay_exact_three_column_order_and_per_tank_toggle(self):
        section = OVERLAY.split("private void BuildButtons(bool describeOnly = false)", 1)[1].split("else if (row == Warrior)", 1)[0]
        # The new positive melee-only branch cannot contribute a tank button.
        melee = section.split("if (row is Monk or Dragoon or Ninja)", 1)[1].split("// Every supported PvE job", 1)[0]
        self.assertIn('DrawMeleeOption(XaiverMeleeQuickOption.No60', melee)
        section = section.replace("if (row is Monk or Dragoon or Ninja)" + melee, "")
        labels = re.findall(r'Add(?:Option|Skills|Paladin)?\((?:[^,\n"]+, )?"([^"\n]+)"', section)
        self.assertEqual(["120爆發", "打斷", "內丹", "單體／群體", "60爆發", "戰逃反應", "絕對統治",
                          "遠離投盾", "遠離聖靈"], labels)
        self.assertIn("SupportsSixtySecondAlignment(row)", section)
        self.assertIn('DrawButton($"tank60-{row}", "60爆發", shown, !pvp && !controlled && XaiverSixtySecondBurst.DisplayRows(row, BurstLevel(row)).Length>0, help, controlled)', OVERLAY)
        self.assertIn('var shown = Plugin.TankAlign60For(row);', OVERLAY)
        self.assertIn("var align60 = Plugin.TankAlign60For(actor.ClassJob.RowId);", TANK)
        self.assertIn("var alignMagicBurst = align60 &&", TANK)
        self.assertIn('EnabledCooldown("Inner Release")', TANK)
        self.assertIn('EnabledCooldown("Delirium")', TANK)
        self.assertIn('actor.Level >= 62 && !holdGunbreakerDamage ? Ready("Bow Shock", Self)', TANK)

    def test_emergency_invulnerability_is_per_tank_and_separate_from_normal_defense(self):
        section = OVERLAY.split("private void BuildButtons(bool describeOnly = false)", 1)[1]
        self.assertIn('if (XaiverTankDefensePolicy.Supported(row)) { AddTankThirdRow(); AddEmergencyInvulnerabilityControl(); }', section)
        self.assertIn('void AddEmergencyInvulnerabilityControl() => Add("自動無敵", DrawEmergencyInvulnerability);', section)
        control = OVERLAY.split("private void DrawEmergencyInvulnerability()", 1)[1].split("private void DrawTankDefense()", 1)[0]
        self.assertIn('configuration.AutoEmergencyInvulnerabilityJobs.Remove(row)', control)
        self.assertIn('configuration.AutoEmergencyInvulnerabilityJobs.Add(row)', control)
        self.assertNotIn('AutoTankDefenseJobs', control)
        runtime = (PLUGIN / "Plugin.cs").read_text(encoding="utf-8")
        section = runtime.split('var scopedPanelOpen = actionTimeline.IsOpen;', 1)[1]
        self.assertLess(section.index('emergencyInvulnerability.TryUse('), section.index('TimelineExecutor.TryLiveSkill('))
        self.assertLess(section.index('emergencyInvulnerability.TryUse('), section.index('if (!autoRotation.IsEnabled)'))

    def test_tank_overlay_second_row_is_common_before_specific_actions(self):
        section = OVERLAY.split("private void BuildButtons(bool describeOnly = false)", 1)[1]
        self.assertLess(section.index('Add("60爆發", DrawTankAlignment60)'), section.index("AddTankDefenseControls();"))
        self.assertLess(section.index("AddTankDefenseControls();"), section.index("if (row == Paladin)"))
        common = section.split("void AddTankDefenseControls()", 1)[1].split("void Describe", 1)[0]
        self.assertLess(common.index('Add("自動坦姿"'), common.index('Add("自動坦克減傷"'))
        self.assertEqual(section.count('Add("自動坦姿"'), 1)
        self.assertEqual(section.count('Add("自動坦克減傷"'), 1)

    def test_tank_overlay_third_row_reuses_native_flags_and_medicine(self):
        section = OVERLAY.split("private void BuildButtons(bool describeOnly = false)", 1)[1]
        self.assertLess(section.index("AddTankDefenseControls();"), section.index("AddTankThirdRow();"))
        self.assertLess(section.index("AddTankThirdRow();"), section.index("if (row == Paladin)"))
        ranged = section.split("void AddTankRangedControl()", 1)[1].split("void AddTankThirdRow()", 1)[0]
        common = section.split("void AddTankDefenseControls()", 1)[1].split("void Describe", 1)[0]
        third = section.split("void AddTankThirdRow()", 1)[1].split("void AddObservedMedicine()", 1)[0]
        self.assertLess(common.index('Add("自動坦姿"'), common.index("AddTankRangedControl();"))
        self.assertLess(common.index("AddTankRangedControl();"), common.index('Add("自動坦克減傷"'))
        self.assertIn("if (floatingOverlay && XaiverTankDefensePolicy.Supported(row)) AddTankRangedControl();", common)
        self.assertLess(third.index('Add("自動雪仇", DrawAutoReprisal)'), third.index('Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide)'))
        self.assertLess(third.index('Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide)'), third.index("AddObservedMedicine();"))
        for label, skill in [("遠離飛斧", 46), ("遠離傷殘", 3624), ("遠離閃雷彈", 16143)]:
            self.assertRegex(ranged, fr'AddSkills\("{label}", "[^"]+", {skill}\)')
        self.assertIn('Add("遠離聖靈", DrawPaladinRangedSwitch);', ranged)
        self.assertEqual(ranged.count("AddTankRangedControl"), 0)
        self.assertIn('if (!floatingOverlay && XaiverTankDefensePolicy.Supported(row))\n                Add(XaiverPartyMitigationDisplay.Label(row, builtForBurstLevel, UiZhTw.Label), DrawTankRaidwide);', common)
        self.assertIn("configuration.SetAutoReprisalFor(row, !enabled);", OVERLAY)
        switch = section.split("private void DrawPaladinRangedSwitch()", 1)[1].split("private void DrawAutoReprisal()", 1)[0]
        self.assertIn("Overridden(XaiverPaladinRangedOptions.ShieldLob) || Overridden(XaiverPaladinRangedOptions.HolySpirit)", switch)
        self.assertIn("ApplyFloatingRangedClick(true)", switch)
        self.assertIn("ApplyFloatingRangedClick(false)", switch)
        self.assertIn("configuration.PaladinRangedSelection = next.Selected", switch)
        self.assertIn("clickable && rightClick != null && ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Right)", OVERLAY)

    def test_all_four_tanks_visual_grid_exact_order_and_no_overflow_shift(self):
        section = OVERLAY.split("private void BuildButtons(bool describeOnly = false)", 1)[1]
        self.assertIn("internal const int Columns = 3;", OVERLAY)
        self.assertIn("buttons[i].Render();", OVERLAY)
        self.assertIn("if (!XaiverTankDefensePolicy.Supported(row) || !floatingOverlay)", section)
        self.assertIn('if (XaiverTankDefensePolicy.Supported(row)) { AddTankThirdRow(); AddEmergencyInvulnerabilityControl(); }', section)
        self.assertIn('if (!describeOnly && XaiverMedicineEffects.For(row) is not null) AddObservedMedicine();', section)
        self.assertIn('void AddEmergencyInvulnerabilityControl() => Add("自動無敵", DrawEmergencyInvulnerability);', section)
        self.assertIn("SupportsSixtySecondAlignment(uint job) => job is 19 or 21 or 32 or 37;",
                      (ROOT/"src/RotationEngine/PvE/XaiverTankBurstPreparation.cs").read_text())
        medicine = (ROOT/"src/RotationEngine/PvE/XaiverObservedMedicineWindow.cs").read_text()
        ranged = section.split("void AddTankRangedControl()", 1)[1].split("void AddTankThirdRow()", 1)[0]
        for job, row, expected, first, raidwide in (("Paladin",19,"遠離聖靈","","聖光幕簾"), ("Warrior",21,"遠離飛斧","動亂","擺脫"),
                                          ("DarkKnight",32,"遠離傷殘","預留3000MP","暗黑佈道"), ("Gunbreaker",37,"遠離閃雷彈","無情","光之心")):
            branch = ranged.split(f"case {job}:",1)[1].split("break;",1)[0]
            labels = re.findall(r'Add(?:Skills)?\("([^"]+)"', branch)
            self.assertEqual(labels, [expected], job)
            self.assertRegex(medicine, rf'\b{row}\b')
            specific = job_controls(job)
            if first:self.assertIn(first, specific)
            # Common cells remain; PLD reserves row4/col3 and links row5.
            grid = [["120爆發","打斷","單體／群體"], ["60爆發","自動坦姿",labels[0]],
                    ["自動坦克減傷","自動雪仇",raidwide], ["爆發藥","自動無敵",first]]
            if job=="Paladin":
                self.assertIn("XaiverPaladinBurstOverlay.Place(buttons",specific)
                grid.append(["戰逃反應","絕對統治"])
            self.assertEqual(grid[1][2],expected)
            self.assertEqual(grid[2],["自動坦克減傷","自動雪仇",raidwide])
            self.assertEqual(len(set(sum(grid,[]))),14 if job=="Paladin" else 12)
            print(job, " / ".join(" | ".join(r) for r in grid))

    def test_paladin_range_options_gate_only_fallback(self):
        helper = TANK.split("bool TryPaladinRangedFiller()", 1)[1].split("float EnabledCooldown", 1)[0]
        self.assertRegex(helper, r'HasFlag\(XaiverPaladinRangedOptions.HolySpirit\)\s*\? Ready\("Holy Spirit"')
        self.assertIn('XaiverPaladinRangedPolicy.MayFallbackToShieldLob(rangedOptions, holyLegal)', helper)
        self.assertIn('return shieldFallback && XaiverTankBurstPreparation.MayUseRangedAnchor', helper)
        self.assertIn('Add(XaiverTankIntent.HolySpirit, "Holy Spirit", singleTarget)', TANK)
        self.assertEqual(1, TANK.count("Plugin.PaladinRangedOptions"))
        self.assertIn("= XaiverPaladinRangedOptions.Defaults;", (PLUGIN / "Configuration.cs").read_text(encoding="utf-8"))

    def test_warrior_movement_and_aoe_rules_are_unchanged(self):
        self.assertIn("gcd && Own(WarriorRuinationReadyStatus)", TANK)
        self.assertNotIn('Ready("Primal Rend", singleTarget)', TANK)
        self.assertIn("XaiverOffensiveAoeGuard.AreaRoute(actor.ClassJob.RowId, actor.Level)", TANK)
        self.assertIn("rotation.TrySetAreaPreference(configuration, row, !area)", OVERLAY)


    def test_gunbreaker_switches_control_live_ready_policy(self):
        branch = job_controls("Gunbreaker")
        for label in ("停手", "無情", "血壤", "先打血壤連", "延後血壤", "傾瀉資源", "遠離閃雷彈"):
            self.assertIn(f'"{label}"', branch)
        for id in (16138, 16164, 16143):
            self.assertRegex(branch, rf'AddSkills\([^\n]+, {id}\)')
        self.assertIn('rotation.Stop("已從戰技懸浮窗停手。")', OVERLAY)
        self.assertIn('if (!floatingOverlay) Add("停手", DrawGunbreakerStop);', branch)
        self.assertNotIn('var gnbStart = buttons.Count;', branch)
        self.assertNotIn('buttons[gnbStart', branch)
        # Registry filters actual grouped skill cells; general settings retain them.
        labels = re.findall(r'Add(?:Skills)?\("([^"]+)"|AddGunbreaker\(XaiverGunbreakerQuickOption\.\w+, "([^"]+)"', branch)
        original = [a or b for a,b in labels]
        self.assertEqual(original, ["停手","無情","血壤","先打血壤連","延後血壤","傾瀉資源","遠離閃雷彈"])
        overlay = [name for name in original if name not in ("停手","遠離閃雷彈")]
        self.assertEqual(overlay, ["無情","血壤","先打血壤連","延後血壤","傾瀉資源"])
        self.assertIn("XaiverSixtySecondBurst.GroupedSkillControl(row,builtForBurstLevel,ids)", OVERLAY)
        self.assertIn("refill.IsValid || willRefillInBurst", TANK)
        self.assertIn("SpendGunbreakerCartridgesEarly(", TANK)
        self.assertNotIn("開場爆發藥", branch)
        self.assertNotIn("落地無情", branch)


if __name__ == "__main__":
    unittest.main()
