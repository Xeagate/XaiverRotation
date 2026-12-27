import hashlib
import re
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class UltimateTimelineLibraryTests(unittest.TestCase):
    def test_seven_embedded_files_and_source_metadata(self):
        engine = ROOT / 'src' / 'RotationEngine'
        expected = {
            'dancing_mad.txt': '0f3adb9261252af4b440fc01d96921c6271cab6c51e2328b102bfffca8d691bd',
            'dragonsongs_reprise_ultimate.txt': '7f422829f58c8113a996423222e14291794d2e78eda57ad3cf955967c37f328b',
            'futures_rewritten.txt': 'd66d91d156ec6eb64ffc1e6768fc5c8ecd7830df879a9e9f8d136615c724a007',
            'the_epic_of_alexander.txt': '19a76d1ecd995830caf7797eebbbf78019014918043512bb4d5b685c11248476',
            'the_omega_protocol.txt': '4d5346ab35e53219431f8b020847f73016bf767e1c38847cb6c88c4bbe9df0d4',
            'ultima_weapon_ultimate.txt': '7f46b87fc39f9dc5bd5ced1f27750d41a635c3321361c3e2a634f4b42f6e440f',
            'unending_coil_ultimate.txt': 'c83ef98a584d2e4c3d6f5385b6b82fcaca2de6e4437adb1fa608a9930935a044',
        }
        self.assertEqual({p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in (engine / "Ultimates").glob("*.txt")}, expected)
        self.assertIn('EmbeddedResource Include="Ultimates/*.txt"', (engine / 'RotationEngine.csproj').read_text())
        notices = (ROOT / 'THIRD-PARTY-NOTICES.txt').read_text()
        self.assertIn('OverlayPlugin/cactbot', notices)
        self.assertIn('Apache License', notices)
        self.assertIn('82629dcfad4850e46f23bb352986f97c2aa1dd30', notices)

    def test_every_named_source_event_has_one_pinned_localization(self):
        files = ROOT / 'src' / 'RotationEngine' / 'Ultimates'
        total = 0
        for original in sorted(files.glob('*.txt')):
            source_lines = []
            for index, line in enumerate(original.read_text().splitlines(), 1):
                cue = re.match(r'^\s*[0-9.]+\s+"([^"]+)"', line)
                if cue and not cue[1].startswith('--'):
                    source_lines.append(index)
            rows = [line.split('\t') for line in original.with_suffix('.zh-TW.tsv').read_text().splitlines()]
            self.assertEqual([int(row[0]) for row in rows], source_lines)
            for _, name, flags in rows:
                self.assertTrue(re.search(r'[\u3400-\u9fff]', name) or name == 'Hello, World')
                self.assertTrue(flags == '-' or re.fullmatch(r'(?:T?R?A?|E)', flags))
            for tag in ('T', 'R', 'A'):
                self.assertTrue(any(tag in row[2] for row in rows), (original.name, tag))
            total += len(rows)
        self.assertEqual(total, 1666)

    def test_ui_opens_editable_draft_without_arming_or_applying(self):
        plugin = ROOT / 'src' / 'DalamudPlugin'
        editor = (plugin / 'XaiverTimelineEditorPanel.cs').read_text()
        library = (plugin / 'XaiverTimelineEditorPanel.Ultimates.cs').read_text()
        self.assertNotIn('"基本設定", "預設時間軸", "絕對錨點校準", EditorTab', editor)
        self.assertIn('"絕對錨點校準", EditorTab, "FF Logs 戰鬥紀錄"', editor)
        self.assertIn('if (tab == "基本設定")\n        {\n            if (ImGui.CollapsingHeader("預設時間軸", ImGuiTreeNodeFlags.DefaultOpen)) DrawUltimateLibrary();', editor)
        self.assertIn("selectedTab = EditorTab;", library)
        self.assertIn('ImGui.Combo("Phase", ref ultimatePhase, phases, phases.Length)', library)
        self.assertIn('XaiverUltimateTimelines.EditablePhaseAnchorIndex(draft, encounter, ultimatePhase)', library)
        self.assertIn('if (!sameEncounter && dirty && draft.ToJson() != openedDraftSnapshot)', library)
        self.assertNotIn('片段', library)
        self.assertNotIn('CreateDraft(encounter,', library)
        self.assertNotIn('UseAction(', library)
        self.assertNotIn('ApplyTimeline', library)
        self.assertNotIn('Arm(', library)


    def test_full_ultimate_opens_phase_editor_and_marks_reference(self):
        plugin = ROOT / 'src' / 'DalamudPlugin'
        library = (plugin / 'XaiverTimelineEditorPanel.Ultimates.cs').read_text()
        editor = (plugin / 'XaiverTimelineEditorPanel.cs').read_text()
        engine = ROOT / 'src' / 'RotationEngine'
        source = (engine / 'XaiverUltimateTimelines.cs').read_text()
        self.assertIn('Reset(XaiverUltimateTimelines.CreateFullDraft(encounter))', library)
        self.assertIn('anchor["IsPhaseAnchor"] = true', source)
        self.assertIn('BeginDisabled(draft.IsFullUltimateReference && (DraftFileOrigin is null || dirty))', editor)
        self.assertIn('!ReferenceOnly && (CueCount > 0 || ExecutesOpener || HasNativePartyRaidwideIntents)', (engine / 'XaiverTimelinePlan.cs').read_text())


    def test_ultimate_action_group_can_pick_actual_pve_skill(self):
        plugin = ROOT / 'src' / 'DalamudPlugin'
        editor = (plugin / 'XaiverTimelineEditorPanel.cs').read_text()
        picker = (plugin / 'XaiverTimelineEditorPanel.SkillPicker.cs').read_text()
        self.assertIn('PickTimelineSkill(job, 0, "安排技能"', editor)
        self.assertIn('Add(XaiverTimelineOverview.NewBehavior(pendingBehavior, job, planned.Id, planned.Label))', editor)
        self.assertIn('actions.Add(row)', editor)
        for label in ("批量設定戰技懸浮窗", "加入技能佇列", "加入技能組（只提示）", "強制使用技能"):
            self.assertIn(f'ImGui.Selectable("{label}")', editor)
        self.assertIn("XaiverTimelineDraft.NewSkillHint(job, id, name)", (plugin / 'XaiverTimelineOverview.cs').read_text())
        self.assertIn('XaiverUltimateTimelines.DutyLevel(territory)', picker)
        self.assertIn('row.ClassJobLevel <= level', picker)
        self.assertIn('XaiverSkillPanel.GetSkills(role)', picker)
        self.assertNotIn('UseAction(', picker)


    def test_phase_boss_lane_is_in_the_left_editing_region(self):
        plugin = ROOT / 'src' / 'DalamudPlugin'
        editor = (plugin / 'XaiverTimelineEditorPanel.cs').read_text()
        lane = (plugin / 'XaiverTimelineEditorPanel.Ultimates.cs').read_text()
        left = editor.split("private void DrawRegionAnchorWorkspace", 1)[1].split("private void Region(", 1)[0]
        self.assertIn("DrawUltimateBossTrack(phase)", left)
        self.assertIn("DrawAnchorList(anchors, filterTechnical: true, entries: entries)", left)
        self.assertIn('Region("錨點／區間／技能", height, () => DrawRegionAnchorWorkspace(anchors, entries))', editor)
        self.assertIn('XaiverUltimateTimelines.BossTrack(draft, phase)', lane)
        for token in ('全場秒數', 'Phase 內', '原始秒數', '副本技能／機制', 'entryIndex = row.EntryIndex'):
            self.assertIn(token, lane)
