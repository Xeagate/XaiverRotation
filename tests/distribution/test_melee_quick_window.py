from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class MeleeQuickWindow(unittest.TestCase):
    def test_each_job_shares_real_switches_between_surfaces(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        adapter = (ROOT / "PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        shared = ui.split("else if (row == Ninja)", 1)[1].split("void Add(string label", 1)[0]
        self.assertEqual(ui.count('Add("單體／群體", DrawArea)'), 1)
        self.assertNotIn('DrawArea', shared)
        self.assertNotIn('Add("真北", DrawTrueNorth)', ui)
        melee_shared = ui.split('if (XaiverRoleLab.Find(row).Role == "Melee")', 1)[1].split("void Add(string label", 1)[0]
        self.assertIn('Describe(XaiverMeleeQuickOption.Position, "身位提示（固定顯示）"', melee_shared)
        self.assertNotIn('AddPosition();', melee_shared)
        self.assertIn('AddMelee(XaiverMeleeQuickOption.BossModPosition, floatingOverlay ? "AI" : "AI身位",', melee_shared)
        for name in ("Bunshin", "Suiton", "Enshroud", "HarvestMoon", "DualDot", "Drakesbane", "NoBalance", "Pool"):
            key = f"XaiverMeleeQuickOption.{name}"
            self.assertIn(key, shared)
            self.assertIn(key, adapter)
        self.assertIn("configuration.MeleeQuickOptionsByJob[row] = XaiverMeleeQuickPolicy.Toggle", ui)
        self.assertIn("active, !pvp && !controlled", ui)
        self.assertIn("var shown = Plugin.MeleeQuickOptions(row);", ui)
        self.assertIn("var lit = enabled && (clickable || timelineControlled);", ui)
        self.assertNotIn('"開啟"', ui)
        before, tail = ui.split("private static string MovementLabel", 1)
        menu_labels, after = tail.split("private (string? Text, XaiverPositionalNeed Side) PositionalHint", 1)
        self.assertNotIn('"關閉"', before + after)
        self.assertIn('_ => "關閉"', menu_labels)

    def test_floating_melee_row_two_moves_existing_controls(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        row = ui.split("void ArrangeMeleeSecondRow()", 1)[1].split("void Add(string label", 1)[0]
        self.assertIn('var cycle60 = Take("60爆發");', row)
        self.assertIn('var ranged = Take(rangedLabel);', row)
        self.assertIn('var area = Take("單體／群體");', row)
        self.assertIn("buttons.InsertRange(3, new[] { cycle60, ranged, area });", row)
        self.assertIn("XaiverMeleeCombatOverlayLayout.SwapCommonSlots(row,buttons);",row)
        self.assertIn("buttons.RemoveAt(index)", row)
        for job,label in (("Monk","monkRangedLabel"),("Dragoon",'"遠離貫穿尖"'),("Ninja",'"遠離飛刀"'),("Samurai",'"遠離燕飛"'),("Reaper",'"遠離勾刃"'),("Viper",'"遠離飛蛇之牙"')):
            self.assertIn(f"{job} => {label}",row)
        self.assertNotIn('遠離收穫月',row)
        self.assertNotIn('遠離勾刃・讀條',row)
        self.assertIn('builtForBurstLevel is >= 40 and < 74',ui)
        self.assertIn('遠離空鳴拳" : "遠離萬象鬥氣圈',ui)

    def test_ranged_filler_labels_use_consistent_prefix(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        for label in ("遠離飛蛇之牙", "遠離燕飛", "遠離飛刀", "遠離勾刃", "遠離收穫月", "遠離貫穿尖"):
            self.assertIn(f'"{label}"', ui)

    def test_existing_melee_60_is_positive_and_first_cell_of_second_row(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        build = ui.split("private void BuildButtons", 1)[1].split("// Every supported PvE job", 1)[0]
        self.assertIn("if (row is Monk or Dragoon or Ninja)", build)
        self.assertLess(build.index('"120爆發"'), build.index('"打斷"'))
        self.assertLess(build.index('"打斷"'), build.index('"內丹"'))
        self.assertLess(build.index('"內丹"'), build.index('Add("60爆發"'))
        self.assertIn('Add("60爆發", () => DrawMeleeOption(XaiverMeleeQuickOption.No60, "60爆發", SixtyTooltip(row), invert: true))', build)
        self.assertIn('Describe(XaiverMeleeQuickOption.No60, "不打60", cfg => cfg.MeleeQuickOptionsFor(row));', build)
        self.assertNotIn('AddMelee(XaiverMeleeQuickOption.No60, "不打60"', ui)
        self.assertEqual(ui.count('DrawMeleeOption(XaiverMeleeQuickOption.No60,'), 1)

    def test_machinist_switches_use_shared_settings_and_live_routes(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        adapter = (ROOT / "PvE/MachinistAutoRotation.cs").read_text(encoding="utf-8")
        shared = ui.split("if (row == Machinist)", 1)[1].split("else if (row == Samurai)", 1)[0]
        for label in ("全金屬爆發", "自動減傷", "野火優先", "爆發藥", "存資源"):
            self.assertIn(f'"{label}"', shared)
        for option in ("AutoMitigation", "WildfirePriority", "BurstMedicine", "SaveResources"):
            self.assertIn(f"XaiverMachinistQuickOption.{option}", shared)
        for expression in ("FullMetalEnabled()", "MayUseTactician(", "TryApplyWildfire(",
                           "TryBurstMedicine(", "ReserveResource("):
            self.assertIn(expression, adapter)
        self.assertIn('AddSkills("全金屬爆發"', shared)
        self.assertIn("36982", shared)
        self.assertIn("Plugin.AllowsSkill(BarrelStabilizerRow, row)", adapter)
        self.assertIn("configuration.MachinistQuickOptions = XaiverMachinistLivePolicy.Toggle", ui)

    def test_pve_job_options_use_shared_grid_and_global_120_label(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn('AddOption(XaiverJobCombatOption.HoldBurst, "120爆發"', ui)
        self.assertNotIn('"自動爆發"', ui)
        for job, option in (("Bard", "AutoPaean"), ("Dancer", "ForceStandardFinish"),
                            ("Summoner", "SwiftSlipstream"), ("RedMage", "Corps"),
                            ("Pictomancer", "QuickHammer"), ("Viper", "NoReawaken")):
            self.assertIn(f"else if (row == {job})", ui)
            self.assertIn(f"Add{('Pct' if job == 'Pictomancer' else job)}(Xaiver{job}QuickOption.{option}", ui)
        self.assertIn("set(toggle(prior, flag))", ui)

    def test_legacy_duplicate_burst_buttons_migrate_to_one_toggle(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        config = (ROOT / "Configuration.cs").read_text(encoding="utf-8")
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        melee = (ROOT / "PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        self.assertEqual(ui.count('"120爆發"'), 1)
        self.assertNotIn('"不打120"', ui)
        self.assertNotIn('No120, "120"', ui)
        self.assertIn("BurstTooltip(row)", ui)
        self.assertIn("saved & ~XaiverMeleeQuickOption.No120", config)
        self.assertIn("CombatOptionsByJob.GetValueOrDefault(job) | XaiverJobCombatOption.HoldBurst", config)
        self.assertIn("Configuration.MergeLegacy120Switches()", plugin)
        self.assertEqual(melee.count("Plugin.CombatOptionsFor(job).HasFlag(XaiverJobCombatOption.HoldBurst)"), 5)

    def test_auto_form_shift_is_shared_and_sent_only_as_self_preparation(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        runner = (ROOT / "PvE/CombatAutoRotation.cs").read_text(encoding="utf-8")
        prep = (ROOT / "PvE/MonkPreparation.cs").read_text(encoding="utf-8")
        self.assertIn('XaiverMeleeQuickOption.FormShift, "自動演武"', ui)
        waiting = runner.split("== XaiverRotationPhase.WaitingForCombat", 1)[1].split("var dragonLine", 1)[0]
        for gate in ("!timelineOwnsActions", "!Plugin.TimelineExecutor.Active", "!Plugin.IsTraining",
                     "XaiverMeleeQuickOption.FormShift", "monkPreparation.TryPrepare"):
            self.assertIn(gate, waiting)
        self.assertIn("UseAction(ActionType.Action, row, Self)", prep)
        self.assertIn("!Plugin.AllowsSkill(row, automaticBurst: false)", prep)
        self.assertNotIn("TargetManager", prep)

    def test_window_fits_actual_grid_on_open_and_job_change(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        self.assertIn("override void OnOpen() => fit.Reopen()", ui)
        self.assertIn("Measure(controls.ButtonCount", ui)
        self.assertIn("controls.FooterWidth(rotation, configuration)", ui)
        self.assertIn("Size = fit.ShouldFit(row, minimum) ? minimum : null", ui)
        self.assertIn("MinimumSize = minimum", ui)
        self.assertNotIn("ImGuiCond.FirstUseEver", ui)

    def test_samurai_reserve_applies_only_to_automatic_shinten(self):
        source = (ROOT / "PvE/MeleeAutoRotation.cs").read_text(encoding="utf-8")
        samurai = source.split("case 34: // Samurai", 1)[1].split("case 39: // Reaper", 1)[0]
        filler = samurai.split("var kenkiFiller =", 1)[1].split("var dumpKenki", 1)[0]
        self.assertIn('canSpendKenki ? Around("Hissatsu: Kyuten")', filler)
        self.assertIn('CanSpendSamuraiShinten(sam.Kenki, reserveZanshin)', filler)
        self.assertIn('Target("Hissatsu: Shinten")', filler)
        self.assertEqual(samurai.count('Target("Hissatsu: Shinten")'), 1)

    def test_positional_hint_is_visual_only(self):
        ui = (ROOT / "JobCombatOptionsWindow.cs").read_text(encoding="utf-8")
        hint = ui.split("PositionalHint(CombatAutoRotation runtime)", 1)[1].split("private void DrawAutomaticPositional()", 1)[0]
        self.assertNotIn("XaiverMeleeFacing", hint)
        self.assertIn("Plugin.PositionalHint.Read(row, runtime.SelectedEncounterTarget", hint)
        self.assertIn("Plugin.ManualPositionalHint.Read(row, Plugin.TargetManager.Target?.GameObjectId", hint)
        plugin = (ROOT / "Plugin.cs").read_text(encoding="utf-8")
        off_branch = plugin.split("if (!autoRotation.IsEnabled)", 1)[1].split("if (!RotationControlsVisible", 1)[0]
        self.assertIn("XaiverManualPositionalPreview.Read(actor, target)", off_branch)
        self.assertIn("ManualPositionalHint.Observe", off_branch)
        manual = (ROOT / "PvE/XaiverManualPositionalPreview.cs").read_text(encoding="utf-8")
        for job in (20, 22, 30, 34, 39, 41):
            self.assertIn(f"case {job}:", manual)
        for forbidden in ("UseAction", "SetTarget", "Teleport", "Plugin.AllowsSkill"):
            self.assertNotIn(forbidden, manual)
        self.assertIn("m->Combo.Timer", manual)
        self.assertIn("GetAdjustedActionId(XaiverPositionalForecast.DragoonPositionalParentRow(exact))", manual)
        self.assertIn("action.Required", hint)
        self.assertIn("UiZhTw.Label(action.Skill)", hint)
        monk = ui.split("else if (row == Monk)", 1)[1].split("void Add(string label", 1)[0]
        self.assertNotIn('DrawArea', monk)
        self.assertNotIn("XaiverMeleeQuickOption.No60", monk)
        self.assertLess(monk.index("XaiverMeleeQuickOption.FormShift"), monk.index("XaiverMeleeQuickOption.NoBalance"))
        self.assertIn("DisplayPositionalFallback.Read(row, runtime.SelectedEncounterTarget", hint)
        self.assertIn("PositionalHint.HasVerifiedDecision(job, targetId, now)", plugin)
        bridge = plugin.split("private void UpdateBossModPosition", 1)[1].split("private void UpdateSystemIndicator", 1)[0]
        self.assertNotIn("DisplayPositionalFallback", bridge)
        self.assertIn('Adjusted(2258) == "Trick Attack"', manual)
        self.assertIn("actor.Level < 92", manual)
        self.assertIn("XaiverPositionalForecast.SamuraiMeikyo", manual)
        self.assertIn("XaiverPositionalForecast.ViperFinisher", manual)
        for forbidden in ("UseAction", "SetTarget", "Position =", "Teleport"):
            self.assertNotIn(forbidden, hint)
