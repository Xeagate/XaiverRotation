import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "src" / "DalamudPlugin"


class RaidEntryPointTests(unittest.TestCase):
    def test_native_mechanics_is_in_the_existing_tab_before_provider_gates(self):
        plugin = (SRC / "Plugin.cs").read_text(encoding="utf-8-sig")
        panel = (SRC / "XaiverBossModEncounterPanel.cs").read_text(encoding="utf-8-sig")
        tab = (SRC / "XaiverBossModAiWindow.cs").read_text(encoding="utf-8-sig")
        self.assertIn("encounterObservation.Observe(now, wiped || dutyDone)", plugin)
        self.assertIn("encounterObservation.Reset()", plugin)
        self.assertIn("encounterPanel.Draw(bossMod.Installed)", tab)
        self.assertLess(panel.index("DrawEmbeddedHazards();"), panel.index("if (!providerInstalled"))
        embedded = panel.split("private unsafe void DrawEmbeddedHazards()", 1)[1]
        self.assertLess(embedded.index("DrawRaidMechanics(Environment.TickCount64)"), embedded.index("XaiverEmbeddedEncounterHazards.IsSupported"))
        self.assertIn("Xaiver 內建機制提示", embedded)

    def test_native_reader_does_not_route_instructions_or_external_hints(self):
        for path in (SRC / "XaiverEncounterObservation.cs", SRC / "XaiverBossModEncounterPanel.Raid.cs",
                     ROOT / "src/RotationEngine/XaiverRaidMechanics.cs",
                     ROOT / "src/RotationEngine/XaiverDmuSelfObservation.cs"):
            with self.subTest(path=path.name):
                code = path.read_text(encoding="utf-8-sig")
                for token in ("TargetManager", "SendCommand", "ProcessCommand", "UseAction", "SetTarget",
                              "GetIpcSubscriber", "InvokeAction", "InvokeFunc", "XaiverAct", "EncounterWatchLists",
                              "ActionManager", "SetPosition", "FaceTarget", "MovementCommands", "TimelinePlayback",
                              "SpecialModeType", "PartyList", "SelectedTarget", "XaiverPartyDispel"):
                    self.assertNotIn(token, code)
