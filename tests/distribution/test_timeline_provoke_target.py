import copy
import json
import pathlib
import unittest

ROOT=pathlib.Path(__file__).resolve().parents[2]

def read(p):return (ROOT/p).read_text(encoding="utf-8")
class ProvokeTargetWiring(unittest.TestCase):
    def test_explicit_target_and_final_native_boundary(self):
        plan=read("src/RotationEngine/XaiverTimelinePlan.cs")
        self.assertIn('id == XaiverTimelineProvokeTarget.Action',plan)
        self.assertIn('UInt(Field(action,"TargetNpcNameId"))',plan)
        pb=read("src/RotationEngine/XaiverTimelinePlayback.cs")
        self.assertIn("cue.ActionId==XaiverTimelineProvokeTarget.Action && cue.ProvokeTargetNpcNameId==0",pb)
        self.assertIn("XaiverProvokePermit.MissingExplicitTarget",pb)
        self.assertIn("Plan?.Territory!=context.Territory",pb)
        self.assertIn("!pendingSkills.Contains(cue)",pb)
        ex=read("src/DalamudPlugin/XaiverTimelineExecutor.cs")
        self.assertIn("if(provoke && !CheckProvoke())",ex)
        self.assertIn("finalProvokeGuard: provoke ? () =>",ex)
        self.assertIn("provokeReceipt?.Instance==enemy?.GameObjectId",ex)
        self.assertIn("step.Row==XaiverTimelineProvokeTarget.Action && finalProvokeGuard is null",ex)
        native=ex.split("private unsafe bool SubmitNative",1)[1]
        self.assertLess(native.index("!finalProvokeGuard()"),native.index("manager->UseAction(type, id, target, extra)"))
        guard=read("src/DalamudPlugin/PvE/XaiverTimelineProvokeNative.cs")
        self.assertIn("npc.NameId!=scope.NpcNameId",guard)
        self.assertIn("if(observed.Count>1)return XaiverProvokePermit.AmbiguousTarget;",guard)
        self.assertIn("again.GameObjectId!=receipt.Instance",guard)
        self.assertIn("Plugin.ObjectTable.SearchById(receipt.Instance)",guard)
        self.assertNotIn("Plugin.TargetManager.Target =",guard)
        self.assertNotIn("UseAction",guard)
        ui=read("src/DalamudPlugin/XaiverTimelineEditorPanel.cs")
        self.assertIn('Id(action,"TargetNpcNameId","挑釁目標 NPC 名稱 ID（必填）"',ui)
        self.assertIn("目標獨立於王讀條同步來源",ui)

    def test_target_labeled_v4_keeps_native_and_time_data(self):
        p="examples/ucob-drk/observed-st-mitigation-p5-v4-team-auto"
        old=json.loads(read(p+".json")); new=json.loads(read(p+"-target-labeled.json"))
        self.assertEqual((len(new["Anchors"]),len(new["Entries"]),len(new["xaiverUcobDrkStAssignments"])),(56,65,25))
        expected={
            "039":1482,"040":1482,"048":2612,"05c":1482,"061":2612,"064":1482,"072":3210
        }
        expected={"20261229-0000-4000-8000-000000000"+k:v for k,v in expected.items()}
        check=copy.deepcopy(new);check["Meta"]["Name"]=old["Meta"]["Name"]
        for a,b in zip(old["Entries"],check["Entries"]):
            if b["Guid"] in expected:
                npc=expected.pop(b["Guid"])
                self.assertIn(f"NPC {npc}",b["Name"])
                self.assertEqual(b["EntryGroup"]["Actions"][0]["Type"],"showhint")
                self.assertIn(f"NPC {npc}",b["EntryGroup"]["Actions"][0]["Message"])
                b["Name"]=a["Name"];b["EntryGroup"]["Name"]=a["EntryGroup"]["Name"]
                b["EntryGroup"]["Actions"][0]["Message"]=a["EntryGroup"]["Actions"][0]["Message"]
        self.assertFalse(expected)
        self.assertEqual(check,old)
