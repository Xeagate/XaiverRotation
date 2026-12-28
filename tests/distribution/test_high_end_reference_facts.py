import json
import hashlib
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
FACTS = ROOT / "src/RotationEngine/HighEndReferenceFacts"
class HighEndReferenceFactsTests(unittest.TestCase):
    def test_six_source_fact_sets_and_no_raw_logs(self):
        expected = {
            "m9s": (1321,4,42,35,7,8,"7c1850512c2a1225e4073e95a4e8d2058fa9f17a3c13be3b9151e8c8041bb140"),
            "m10s": (1323,4,84,33,6,26,"489e943aaaad686cfeef405dfd385ad1d7c0df174842293209720d946056918b"),
            "m11s": (1325,3,41,32,4,22,"aa018009c4261915d397c04429956c97a266c5f2c45d771a6bac57c9cd78d57c"),
            "m12s": (1327,3,68,48,6,35,"5522cb61f253d3c3dd8014157af117250c3bfa0b876cf30b0a0b5d9f9cdc5c8b"),
            "ex74": (1308,5,32,23,8,6,"54ace4ea7ee3358cb1f37f3254690556c8d462308b182b83110fa84c01bdeb82"),
            "ex75": (1362,4,33,23,7,14,"cec484937f1d40832ab1335552dfc2f500c285211c1b790a7dfceb4c6ca2aaca"),
        }
        self.assertEqual(set(p.stem for p in FACTS.glob("*.json")),set(expected))
        windows=0
        for key,exp in expected.items():
            d=json.loads((FACTS/(key+".json")).read_text())
            p=d["phases"]
            self.assertEqual((d["territory"],len(p),sum(len(v["events"]) for v in p),
                              sum(len(v["sync"]) for v in p),sum(len(v["transitions"]) for v in p),
                              len(d["unresolved"]),d["sourceSha256"]),exp)
            self.assertEqual(d["sourceCommit"],"20c775dd73c4c98fb07f0ee67e647e7a7597aa19")
            self.assertEqual(len(d["manifestCrlfSha256"]),64)
            self.assertTrue(d["sourcePath"].endswith(key+".encounter.json"))
            self.assertNotIn("evidence",d);self.assertNotIn("schedule",d)
            ids={v["id"] for v in p}
            for phase in p:
                windows+=len(phase["windows"])
                self.assertTrue(all(t["targetPhaseId"] in ids for t in phase["transitions"]))
                self.assertEqual(len({e["id"] for e in phase["events"]}),len(phase["events"]))
            if key=="m12s":
                self.assertEqual(p[2]["sourceClock"],"m12s-p2")
        self.assertEqual(windows,11)

    def test_existing_editor_entry_and_bsd_notice(self):
        lane=(ROOT/"src/DalamudPlugin/XaiverTimelineEditorPanel.Ultimates.cs").read_text()
        self.assertIn("Reset(XaiverHighEndTimelines.CreateFullDraft(encounter))",lane)
        self.assertIn("selectedTab=EditorTab;",lane)
        self.assertNotIn("Arm(",lane)
        self.assertIn("Copyright (c) 2026, AEAssistDev",(ROOT/"THIRD-PARTY-NOTICES.txt").read_text())
