import unittest
from pathlib import Path

SRC = Path(__file__).resolve().parents[2] / "src/DalamudPlugin"


class BossModEncounterPanelTests(unittest.TestCase):
    def test_mechanics_has_its_own_tab_and_reads_only_public_endpoints(self):
        window = (SRC / "XaiverBossModAiWindow.cs").read_text()
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        self.assertRegex(window, r'ImGui\.BeginTabItem\("副本機制"(?:\)|,)')
        self.assertIn("encounterPanel.Draw(bossMod.Installed)", window)
        self.assertIn("BossMod.Timeline.{key}", panel)
        for endpoint in ("NextRaidwideIn", "NextTankbusterIn", "NextKnockbackIn", "NextDowntimeIn",
                         "NextDowntimeEndIn", "NextVulnerableIn", "NextVulnerableEndIn"):
            self.assertIn(endpoint, panel)
        for prohibited in ("InvokeAction", "ProcessCommand", "UseAction", "SetTarget", "TimelinePlayback."):
            self.assertNotIn(prohibited, panel)

    def test_native_cast_works_without_the_optional_provider(self):
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        self.assertLess(panel.index("DrawNativeCasts();"), panel.index("if (!providerInstalled"))
        self.assertIn("XaiverEncounterTiming.ReadTargetCast", panel)
        self.assertIn("foreach (var entry in Plugin.ObjectTable)", panel)
        self.assertIn("right.Selected.CompareTo(left.Selected)", panel)
        self.assertIn("left.Seconds.CompareTo(right.Seconds)", panel)
        self.assertIn("Math.Min(casts.Count, VisibleCastLimit)", panel)
        self.assertIn("if (territory != currentTerritory)", panel)
        self.assertIn("ReadCountdown(seconds, observedAt, now)", panel)

    def test_dmu_comparison_is_only_in_the_read_only_panel(self):
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        for channel in ("ActiveModuleType", "Hints.SpecialModeType", "Hints.SpecialModeIn"):
            self.assertIn(f'"BossMod.{channel}"', panel)
        draw = panel.split("internal void Draw(bool providerInstalled)", 1)[1].split(
            "private void DrawDmuComparison", 1)[0]
        self.assertLess(draw.index("if (active != true)"), draw.index("DrawDmuComparison(now, local)"))
        self.assertLess(draw.index("DrawLocalBomb();"), draw.index("if (!providerInstalled"))
        raw = panel.split("private static LocalBomb DrawLocalBomb()", 1)[1].split(
            "private void DrawDmuComparison", 1)[0]
        for guard in ("Plugin.ClientState.IsLoggedIn", "Plugin.ClientState.IsPvP", "Plugin.Transitioning",
                      "Plugin.ViewingCutscene", "LocalBomb.O4S", "XaiverDmuBossModMonitor.Territory",
                      "Plugin.ObjectTable.LocalPlayer", "player.StatusList", "status.SourceId",
                      "status.RemainingTime", "local.Describe()"):
            self.assertIn(guard, raw)
        for forbidden in ("Call(", "dmu.Observe", "Plugin.PartyList", "TargetManager", "ActionManager"):
            self.assertNotIn(forbidden, raw)
        compare = panel.split("private void DrawDmuComparison", 1)[1].split(
            "private unsafe void DrawEmbeddedHazards", 1)[0]
        for guard in ("Plugin.DutyState.ContentFinderCondition.RowId", "ConditionFlag.InCombat",
                      "Plugin.ObjectTable.LocalPlayer", "!local.InWindow", "player.EntityId != local.Player",
                      "Plugin.PartyList[i]", "member.EntityId != player.EntityId", "npc.BaseId",
                      "dmu.Observe(", "ImGui.TextWrapped(line)"):
            self.assertIn(guard, compare)
        self.assertEqual(compare.count("Call(specialMode)"), 2)
        for prohibited in ("Jump", "FaceTarget", "TargetManager", "ActionManager", ".Publish(", ".Send("):
            self.assertNotIn(prohibited, compare)

    def test_damage_hints_are_scoped_to_the_active_panel_module(self):
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text()
        for endpoint in ("NextDamageType", "NextDamageIn", "NextRaidwideDamageIn", "NextTankbusterDamageIn"):
            self.assertIn(f'"BossMod.Hints.{endpoint}"', panel)
        sample = panel.split("private void Sample(", 1)[1].split("private void DrawNativeCasts", 1)[0]
        self.assertLess(sample.index("if (active != true || sampleProvider is null)"), sample.index("Call(nextDamageType)"))
        self.assertLess(sample.index("Call(nextDamageType)"), sample.index("Call(nextDamage)"))
        self.assertLess(sample.index("Call(nextDamage)"), sample.rindex("Call(nextDamageType)"))
        self.assertIn("Merge(0, XaiverEncounterTiming.Damage.Raidwide, raidwideHint)", sample)
        self.assertIn("Merge(1, XaiverEncounterTiming.Damage.Tankbuster, tankbusterHint)", sample)
        self.assertLess(panel.index('("全隊傷害", Timer('), panel.index('("坦克重擊", Timer('))
        self.assertIn("XaiverEncounterTiming.Nearest(", sample)
        self.assertIn("XaiverBossModRoute.Resolve(providerInterface) != sampleProvider", sample)
