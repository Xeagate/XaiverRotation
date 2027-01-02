import unittest
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class OverlayVisibilityWiringTests(unittest.TestCase):
    def read(self, file):
        return (PLUGIN / file).read_text(encoding="utf-8")

    def test_all_four_entry_points_only_gate_drawing(self):
        modes = {
            "ControlWindow.cs": "ControlVisibility",
            "FloatingControlWindow.cs": "FloatingVisibility",
            "JobCombatOptionsWindow.cs": "JobCombatVisibility",
            "ActionHudWindow.cs": "HudVisibility",
        }
        for filename, mode in modes.items():
            with self.subTest(filename=filename):
                draw_conditions = self.read(filename).split("public override bool DrawConditions()", 1)[1]
                boundary = "public override void Draw()" if filename == "ActionHudWindow.cs" else ";"
                condition = draw_conditions.split(boundary, 1)[0]
                self.assertIn(f"XaiverOverlayVisibilityCondition.Allows(configuration.{mode}", condition)
                self.assertIn(", IsOpen", condition)
                self.assertNotIn("IsOpen =", condition)
                self.assertNotIn("rotation.", condition)
        adapter = self.read("XaiverOverlayVisibilityCondition.cs")
        for condition in ("InCombat", "BoundByDuty", "BoundByDuty56", "BoundByDuty95", "LoggingOut", "CreatingCharacter"):
            self.assertIn(f"Plugin.Condition[ConditionFlag.{condition}]", adapter)
        self.assertIn("Plugin.ClientState.IsLoggedIn", adapter)

    def test_settings_and_legacy_preference_are_independent(self):
        settings = self.read("SettingsWindow.cs")
        for mode in ("ControlVisibility", "FloatingVisibility", "JobCombatVisibility", "HudVisibility"):
            self.assertIn(f"configuration.{mode}, v => configuration.{mode} = v", settings)
        for label in ("始終顯示", "僅戰鬥中顯示", "僅副本內顯示", "戰鬥中或副本內顯示"):
            self.assertIn(label, settings)
        config = self.read("Configuration.cs")
        self.assertIn("ResolveHud(hudVisibility, HudCombatOnly)", config)

    def test_manual_close_and_runtime_stop_guards_unchanged(self):
        plugin = self.read("Plugin.cs")
        self.assertIn("statusWindow.IsOpen || controlWindow.IsOpen || floatingControl.IsOpen", plugin)
        self.assertEqual(plugin.count("XaiverOverlayVisibilityCondition.InGame"), 2)
        self.assertIn("!RotationControlsVisible", plugin)
        self.assertIn("所有 Xaiver 控制視窗都已關閉，自動循環已停止。", plugin)
        self.assertIn("Configuration.RetryOpenerAfterWipe && controlsVisible", plugin)
        hud = self.read("ActionHudWindow.cs")
        self.assertIn("preview: preview, offlinePreview: offlineLocate", hud)
        self.assertIn("技能 HUD｜定位預覽（不啟動循環）", hud)
        self.assertNotIn("rotation.Start(", hud)

    def test_live_auxiliary_draw_scopes_and_theme_defaults(self):
        notice = self.read("XaiverTimelineNoticeOverlay.cs")
        self.assertIn("var canPreview=XaiverOverlayVisibilityCondition.InGame", notice)
        self.assertIn("return XaiverOverlayVisibilityCondition.InGame", notice)
        visual = self.read("XaiverBuiltInVisuals.cs")
        for guard in ("CanRead", "CanEdit"):
            self.assertIn(f"BuiltInVisualGate.{guard}(cfg.BuiltInVisualEnabled,XaiverOverlayVisibilityCondition.InGame", visual)
        settings = self.read("SettingsWindow.cs")
        reset = settings.split('if (ImGui.Button("恢復預設外觀"))', 1)[1].split("ApplyTheme();", 1)[0]
        self.assertIn("configuration.FloatingFollowTheme = true;", reset)
        self.assertIn("public bool FloatingFollowTheme { get; set; } = true;", self.read("Configuration.cs"))
