"""Source routing of the real status-window preview entry; state machine is C# smoke-tested."""
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[2]
HOST=(ROOT/"src/DalamudPlugin/XaiverBuiltInVisuals.cs").read_text()
POSITION=(ROOT/"src/DalamudPlugin/BuiltInVisualPosition.cs").read_text()
PLUGIN=(ROOT/"src/DalamudPlugin/Plugin.cs").read_text()
STATUS=(ROOT/"src/DalamudPlugin/StatusWindow.cs").read_text()

class VisualPreviewDragWiring(unittest.TestCase):
    def test_actual_user_entry_enters_shared_interactive_preview(self):
        self.assertIn("statusWindow.DrawBuiltInVisualSettings = builtInVisuals.DrawSettings",PLUGIN)
        self.assertIn('DrawJobTab("戰鬥特效與倒數", () => DrawBuiltInVisualSettings?.Invoke())',STATUS)
        self.assertIn('PositionButtons(BuiltInVisualLane.Debuff,"負面狀態")',HOST)
        self.assertIn('PositionButtons(BuiltInVisualLane.Timeline,"時間軸")',HOST)
        self.assertIn('if(ImGui.Button("預覽"+label+"##XaiverVisual"+lane))\n                position.BeginPreview(lane,Placed(lane),CanEdit,false,BeginPreview)',HOST)
        self.assertIn("var placing=explicitPlacement||lane is BuiltInVisualLane.Debuff or BuiltInVisualLane.Timeline",POSITION)
        self.assertIn("if(lane==BuiltInVisualLane.Countdown)\n            {\n                ImGui.SameLine();",HOST)

    def test_existing_draft_drag_and_stop_path(self):
        self.assertIn("if(position.Active){standard?.Release();DrawPosition(vp.Pos,vp.Size,now);return;}",HOST)
        self.assertIn("DrawPreview(position.Lane,position.Draft,origin,screen,now,true)",HOST)
        self.assertIn('ImGui.InvisibleButton("拖曳###XaiverVisualDrag",max-min)',HOST)
        self.assertIn('ImGui.Button("停止預覽（取消）##XaiverVisualPlace")){position.Cancel();StopPreview();}',HOST)
        self.assertIn("position.Commit(SavePosition,CanEdit)",HOST)

    def test_unsafe_or_closed_panel_revokes_drag(self):
        self.assertIn("if(!CanEdit||now-lastPanel>500){position.Cancel();StopPreview();}",HOST)
        self.assertIn("if(!position.Check(CanEdit)||now-lastPanel>500",HOST)
        self.assertIn("Alive,Plugin.Condition[ConditionFlag.InCombat])",HOST)
        self.assertIn("&& alive && !combat",POSITION)
