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
        self.assertIn("countDisplay.LiveScene(count,raw,options,now)", HOST)
        self.assertIn("countDisplay.RecordDraw(raw,now,scene,drawn,replace,CoverScope,externalNow,countdown.Decimals)&&CanKeepNativeCountdownCovered()", HOST)
        self.assertNotIn("BuiltInVisualGate.CanCover(", HOST)

    def test_callback_rechecks_live_guard_and_clears_failed_lease(self):
        self.assertIn("()=>Environment.TickCount64,CanKeepNativeCountdownCovered", HOST)
        self.assertIn("return countDisplay.CanCoverNow(ReadNativeCountdown(),Environment.TickCount64,true,true,false,countdown.Decimals)", HOST)
        self.assertIn("if (!Covering) { Release(); return; }", COVER)
        self.assertIn("if (hidden != 0 && !Covering) Release();", COVER)

    def test_external_and_consent_checks(self):
        self.assertIn("!countdown.HideStandard||!CoverScope||externalCountdown||ExternalCountdownLoaded()", HOST)
        self.assertIn("!SuppressesLive;", HOST)
        settings = (ROOT / "src/DalamudPlugin/CountdownDisplaySettings.cs").read_text()
        self.assertIn('settings.HideStandard=true;', settings)
        self.assertIn('settings.Start=true;', settings)
        self.assertIn('settings.Calm=false;', settings)
        self.assertIn('settings.Sound=false;', settings)
        self.assertIn('name is "CountdownFlare" or "EngageTimer"', settings)
        self.assertIn('loaded.Any(CountdownDisplaySettings.IsExternalCountdown)', HOST)
        self.assertIn("ExternalCountdownLoaded()", HOST)

    def test_external_presence_never_suppresses_explicit_xaiver_observation_or_early_drawing(self):
        capture = HOST.split("private VisualFrame Capture",1)[1].split("internal bool OwnsTimeline",1)[0]
        self.assertIn("CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled)", capture)
        self.assertNotIn("!externalCountdown", capture)
        live = HOST.split("internal void Draw()",1)[1].split("private Vector2 Placed",1)[0]
        self.assertIn("if(CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled))", live)
        self.assertIn("var externalNow=externalCountdown||ExternalCountdownLoaded()", live)
        self.assertIn("CountdownDisplaySettings.EffectiveReplacement(countdown.HideStandard,externalNow)", live)
        self.assertNotIn("&&ExternalCountdownLoaded()", live)
        self.assertIn("Xaiver 仍繪製完整自訂倒數與 START", HOST)
        self.assertIn("畫面可能重疊", HOST)
        self.assertIn("countDisplay.LiveScene(count,raw,options,now)", live)
        self.assertNotIn("補足前段", HOST)
        self.assertIn("不會自行停用其他插件", HOST)
        self.assertIn("總開關已關閉", HOST)
        self.assertIn("目前 Xaiver 開戰倒數未啟用", HOST)
        self.assertIn('Check("原生開戰倒數",CountdownDisplaySettings.LiveEnabled(cfg.BuiltInVisualCountdown,countdown.Enabled)', HOST)
        self.assertIn('cfg.BuiltInVisualCountdown=CountdownDisplaySettings.SetLiveEnabled(countdown,x)', HOST)
        self.assertIn("if(!x){countEvidence.Reset();countDisplay.Clear();count.Clear();", HOST)

    def test_live_animation_and_visible_numeric_proof_are_separate(self):
        sync = (ROOT / "src/DalamudPlugin/CountdownDisplaySync.cs").read_text()
        self.assertNotIn("LiveAgeFloorMs", sync)
        self.assertNotIn("LiveIntroFloorMs", sync)
        self.assertIn("shown.LiveCurrentOnly", sync)
        self.assertIn("MathF.Ceiling(drawn.Left)==MathF.Ceiling(left)", sync)
        self.assertIn("now-drawnAt<=FractionCoverMaxMs&&left<drawn.Left&&drawn.Left-left<=FractionCoverMaxDelta", sync)
        drawing=ROOT/"src/DalamudPlugin/BuiltInVisualSources/CountdownFlare/Drawing"
        for name in ("ArcsLook","SimpleLook","CoreLook","DialLook"):
            self.assertIn("scene.HasBeat",(drawing/f"{name}.cs").read_text())
        for name in ("PlainNumbers","CoreLook","DialLook","QuietLook","SlamLook"):
            self.assertIn("ink.DrawLiveNumber",(drawing/f"{name}.cs").read_text())
        ink=(drawing/"Ink.cs").read_text()
        self.assertIn("LiveDigitsDrawn=body&&fraction",ink)
        self.assertIn("visible>=glyphs.Count*4",ink)
        self.assertIn("if(now.LiveCurrentOnly)return ink.LiveDigitsDrawn", (drawing/"CountView.cs").read_text())

    def test_live_handoff_never_uses_original_preview_clock_or_previous_digit(self):
        sync = (ROOT / "src/DalamudPlugin/CountdownDisplaySync.cs").read_text()
        self.assertIn("if(!replace && raw<=NativeHandoffSeconds)return null;", sync)
        self.assertIn("Number=n.Number", sync)
        self.assertIn("LiveCurrentOnly=true,LiveBeat=scene.Old is not null,Old=null", sync)
        self.assertIn("shown.Old is not null", sync)
        self.assertIn("var scene=frame.Countdown?countDisplay.LiveScene", HOST)
        live_draw = HOST.split("internal void Draw()", 1)[1].split("private Vector2 Placed", 1)[0]
        self.assertNotIn("SceneOf(count,", live_draw)
        self.assertNotIn("count.LeftAt(now)", HOST)
        self.assertIn("SceneOf(sampleCount", HOST)
        for removed in ("倒數顯示方式", "補足前段", "原生讀值", "前六秒低調顯示", "預覽零秒 START 特效", "六秒前倒數音效"):
            self.assertNotIn(removed, HOST)
        self.assertIn("StartScene(current,options,now)",sync)
        self.assertIn("StartCoverIdentity(current)",sync)
        self.assertIn("actualCross",sync)
        self.assertIn("NativeAddonAddress",sync)
        self.assertIn("standard?.Release()", HOST)
