import json
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET


class CurrentUpdateNotesTests(unittest.TestCase):
    def test_packaged_version_has_nonempty_update_notes(self):
        root = Path(__file__).resolve().parents[2] / "src" / "DalamudPlugin"
        project = ET.parse(root / "XaiverRotation.Dalamud.csproj").getroot()
        version = project.findtext("./PropertyGroup/Version")
        self.assertIsNotNone(version)
        pieces = version.split(".")
        self.assertIn(len(pieces), (3, 4))
        assembly_version = ".".join(pieces + (["0"] if len(pieces) == 3 else []))
        entries = json.loads((root / "Assets" / "UpdateNotes.json").read_text(encoding="utf-8-sig"))
        current = [entry for entry in entries if entry["Version"] == assembly_version]
        self.assertEqual(len(current), 1, f"請在遊戲內更新公告補上 {assembly_version}")
        self.assertTrue(current[0]["Title"].strip())
        self.assertTrue(current[0]["Changes"] or current[0]["Fixes"])
