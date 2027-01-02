"""Host source routing checks supplement actual source-linked callback tests."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
HOST = (ROOT / "src/DalamudPlugin/XaiverBuiltInVisuals.cs").read_text()
COVER = (ROOT / "src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Reading/StandardCount.cs").read_text()

class CountdownDisplaySyncWiring(unittest.TestCase):
    def test_framework_only_records_verified_native_sample(self):
        self.assertIn("if(native.Available && countGate.Accept(native.NativeBusy))", HOST)
        self.assertIn("countDisplay.Observe(raw,native.Active,now)", HOST)
        self.assertIn("countEvidence.Reset(); countDisplay.Clear(); count.Clear()", HOST)

    def test_live_draw_uses_raw_and_same_scene_for_proof(self):
        self.assertIn("countDisplay.CountingScene(count,raw,options,countdown.HideStandard,now)", HOST)
        self.assertIn("countDisplay.RecordDraw(raw,now,scene,drawn,countdown.HideStandard,CoverScope,false,countdown.Decimals)&&CanKeepNativeCountdownCovered()", HOST)
        self.assertNotIn("BuiltInVisualGate.CanCover(", HOST)

    def test_callback_rechecks_live_guard_and_clears_failed_lease(self):
        self.assertIn("()=>Environment.TickCount64,CanKeepNativeCountdownCovered", HOST)
        self.assertIn("return countDisplay.CanCoverNow(ReadNativeCountdown(),Environment.TickCount64,true,true,false,countdown.Decimals)", HOST)
        self.assertIn("if (!Covering) { Release(); return; }", COVER)
        self.assertIn("if (hidden != 0 && !Covering) Release();", COVER)

    def test_external_and_consent_checks(self):
        self.assertIn("!countdown.HideStandard||!CoverScope||externalCountdown||ExternalCountdownLoaded()", HOST)
        self.assertIn("!SuppressesLive&&count.Phase==CountPhase.Counting", HOST)
        settings = (ROOT / "src/DalamudPlugin/CountdownDisplaySettings.cs").read_text()
        self.assertIn('new Settings { HideStandard=false, Decimals=0, HideText=false }', settings)
        self.assertIn('TryGetProperty(nameof(Settings.HideStandard)', settings)
        self.assertIn('name is "CountdownFlare" or "EngageTimer"', settings)
        self.assertIn('loaded.Any(CountdownDisplaySettings.IsExternalCountdown)', HOST)
        self.assertIn("ExternalCountdownLoaded()", HOST)

    def test_live_handoff_never_uses_original_preview_clock_or_previous_digit(self):
        sync = (ROOT / "src/DalamudPlugin/CountdownDisplaySync.cs").read_text()
        self.assertIn("if(!replace && raw<=NativeHandoffSeconds)return null;", sync)
        self.assertIn("Number=n.Number,Old=null", sync)
        self.assertIn("shown.Old is not null", sync)
        self.assertIn("var scene=frame.Countdown?countDisplay.CountingScene", HOST)
        live_draw = HOST.split("internal void Draw()", 1)[1].split("private Vector2 Placed", 1)[0]
        self.assertNotIn("SceneOf(count,", live_draw)
        self.assertNotIn("count.LeftAt(now)", HOST)
        self.assertIn("SceneOf(sampleCount", HOST)
        self.assertIn("倒數顯示方式", HOST)
        self.assertIn("最後 5 秒及開始交給原生", HOST)
        self.assertIn("standard?.Release()", HOST)
