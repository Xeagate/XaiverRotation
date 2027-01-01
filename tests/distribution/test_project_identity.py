import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


class ProjectIdentityTests(unittest.TestCase):
    def test_plugin_project_and_workflows_use_xaiver_identity(self):
        plugin = ROOT / "src/DalamudPlugin"
        self.assertEqual([p.name for p in plugin.glob("*.csproj")], ["XaiverRotation.Dalamud.csproj"])
        project = (plugin / "XaiverRotation.Dalamud.csproj").read_text()
        self.assertIn("<AssemblyName>XaiverRotation</AssemblyName>", project)
        self.assertIn("<Name>Xaiver Rotation</Name>", project)
        self.assertIn("<Author>Xaiver｜Maintained by Xiaoye</Author>", project)
        self.assertIn("Copyright (c) 2026 Xeagate", (ROOT / "LICENSE-MIT-XAIVER.txt").read_text())
        self.assertIn("GNU AFFERO GENERAL PUBLIC LICENSE", (ROOT / "LICENSE").read_text())
        for name in ("ci.yml", "build-dalamud-test.yml"):
            step = (ROOT / ".github/workflows" / name).read_text()
            self.assertIn("src/DalamudPlugin/XaiverRotation.Dalamud.csproj", step)
        self.assertIn("CopyToOutputDirectory", project)
        self.assertIn('Link="XaiverRotation-LICENSE.txt"', project)
        self.assertNotIn("third_party", project)
        self.assertFalse((ROOT / "third_party").exists())

    def test_package_guard_requires_own_assemblies_only(self):
        ci = (ROOT / ".github/workflows/ci.yml").read_text()
        self.assertIn('$_.Name -notin @("XaiverRotation.dll","RotationEngine.dll")', ci)
        self.assertIn('Unexpected bundled assemblies', ci)

    def test_owned_engine_namespaces_are_xaiver(self):
        engine = ROOT / "src/RotationEngine"
        for path in [*engine.glob("*.cs"), *engine.glob("PvE/*.cs"), *engine.glob("PvP/*.cs"), *engine.glob("Jobs/*/*/*.cs")]:
            with self.subTest(path=path.name):
                source = path.read_text(encoding="utf-8-sig")
                self.assertRegex(source, re.compile(r"^namespace XaiverRotation\.Engine;", re.M))

    def test_time_plan_labels_are_independent_of_legacy_file_markers(self):
        source = (ROOT / "src/RotationEngine/XaiverTimelinePlan.cs").read_text(encoding="utf-8")
        self.assertEqual(re.findall(r'format = "([^"]+)"', source),
                         ["相容 PTL", "相容網頁匯出", "相容觸發軸", "Xaiver 編輯器"])

    def test_appearance_preview_has_no_external_tool_or_scene_capture(self):
        plugin = ROOT / "src/DalamudPlugin"
        surface = (plugin / "XaiverWindowSurface.cs").read_text()
        settings = (plugin / "SettingsWindow.cs").read_text()
        self.assertIn('appearance.PanelOpacity()', surface)
        self.assertIn('DrawSurfacePreview()', settings)
        self.assertIn('XaiverSurfaceStyle.Composite', settings)
        self.assertIn('configuration.AppearanceDensity = density', settings)
        self.assertNotIn('Texture', surface)
        self.assertNotIn('Refraction', surface)
        for workflow in (ROOT / ".github/workflows").glob("*.yml"):
            self.assertNotIn("run-" + "gemini-cli", workflow.read_text().lower())
