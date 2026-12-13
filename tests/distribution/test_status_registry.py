import hashlib
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
PLUG = ROOT / 'src/DalamudPlugin'
ENGINE = ROOT / 'src/RotationEngine'


class StatusRegistryBoundary(unittest.TestCase):
    def test_placement_and_no_authorization(self):
        window = (PLUG / 'XaiverBossModAiWindow.cs').read_text(encoding='utf-8')
        self.assertIn('encounterLists.Draw()', window.split('ImGui.BeginTabItem("副本機制"')[1])
        lists = (PLUG / 'XaiverEncounterListsPanel.cs').read_text(encoding='utf-8')
        self.assertIn('registry.Draw();', lists)
        self.assertIn('registry.Invalidate();', lists)
        registry = (PLUG / 'XaiverStatusRegistryPanel.cs').read_text(encoding='utf-8')
        engine = (ENGINE / 'XaiverStatusRegistry.cs').read_text(encoding='utf-8')
        self.assertLess(registry.index('SmallButton("貼入四類對照")'), registry.index('ImGui.GetClipboardText()'))
        for name in ('StatusReferenceIds', 'EncounterWatchLists'):
            for path in (PLUG / 'PvE').rglob('*.cs'):
                self.assertNotIn(name, path.read_text(encoding='utf-8'), path)
        for code in (registry, engine):
            for call in ('HttpClient', 'WebRequest', 'File.', 'ProcessCommand', 'SetTarget', 'TargetManager.Target =',
                         'ActionManager', 'UseAction', 'IpcSubscriber', 'InvokeAction', 'SetPosition',
                         'TimelinePlayback', 'Process.Start', 'Assembly.Load', 'CSharpScript', 'AutoEsunaJobs'):
                self.assertNotIn(call, code)
        self.assertIn('GetExcelSheet<RowStatus>()', registry)
        self.assertIn('XaiverDispelPolicy.Removable(', engine)

    def test_ultimate_membership_is_numeric_metadata_and_versioned(self):
        engine = (ENGINE / 'XaiverStatusRegistry.cs').read_text(encoding='utf-8')
        duties = re.findall(r'Add\("([^"]+)",([\d\s,]+)\);', engine)
        self.assertEqual(len(duties), 7)
        sets = [sorted(set(map(int, ids.split(',')))) for _, ids in duties]
        self.assertEqual([len(ids) for ids in sets], [61, 28, 21, 38, 30, 10, 8])
        self.assertEqual(len(set().union(*sets)), 188)
        data = ';'.join(','.join(map(str, ids)) for ids in sets)
        self.assertEqual(hashlib.sha256(data.encode('ascii')).hexdigest(),
                         'd2ebd9936914827d3c4c373c0fd2014de26c6e2b0a5e0605bfc73db13efe9b5a')
        notice = (ROOT / 'THIRD-PARTY-NOTICES.txt').read_text(encoding='utf-8')
        for duty in ('UCOB', 'UWU', 'TEA', 'DSW1', 'DSW2', 'TOP', 'FRU', 'DMU'):
            self.assertIn(f'/Ultimate/{duty}/{duty}Enums.cs', notice)
        self.assertIn('BSD 3-Clause License', notice)
