from pathlib import Path
import unittest


class PositionalForecast(unittest.TestCase):
    def test_forecast_uses_native_morphs_and_live_job_tiebreaks(self):
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        forecast = source.split("private unsafe void ForecastPosition", 1)[1].split("private unsafe ActionChoice Resolve", 1)[0]
        self.assertIn('gibbet == "Executioner\'s Gibbet" || gallows == "Executioner\'s Gallows"', forecast)
        self.assertIn("XaiverReaperPolicy.EnhancedLane(", forecast)
        self.assertIn("XaiverEnemyArc.Rear ? readyRear ?? readyFlank : readyFlank ?? readyRear", forecast)
        self.assertIn("DreadCombo.Dreadwinder or DreadCombo.HuntersCoil or DreadCombo.SwiftskinsCoil", forecast)
        self.assertIn("XaiverViperProcPolicy.PreferSwiftCoil(", forecast)
        self.assertIn("XaiverViperProcPolicy.PreferSecondFinisher(", forecast)
        self.assertLess(forecast.index("(byte)viper.SerpentCombo != 0"), forecast.index("DreadCombo.Dreadwinder"))
        self.assertIn("Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now)", forecast)

    def test_only_committed_native_ready_paths_publish_verified_movement(self):
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        forecast = source.split("private unsafe void ForecastPosition", 1)[1].split("private unsafe ActionChoice Resolve", 1)[0]
        self.assertEqual(forecast.count("committedPositional = skill is not null"), 2)
        self.assertIn("LemureShroud: 0, EnshroudedTimeRemaining: 0", forecast)
        self.assertIn("m->GetActionStatus(ActionType.Action, exact, target.GameObjectId, false) == 0", forecast)
        self.assertIn("Plugin.PositionalHint.Observe(job, target.GameObjectId, skill, now);", forecast)
        self.assertIn("Plugin.PositionalHint.Forecast(job, target.GameObjectId, skill, now, lastWeaponskillAt);", forecast)

    def test_verified_coils_arbitrate_native_readiness_before_position_priority(self):
        source = (Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE/MeleeAutoRotation.cs").read_text()
        forecast = source.split("private unsafe void ForecastPosition", 1)[1].split("private unsafe ActionChoice Resolve", 1)[0]
        for filter_line in ("if (!NativeReady(hunter)) hunter = null;", "if (!NativeReady(swift)) swift = null;"):
            self.assertLess(forecast.index(filter_line), forecast.index("XaiverViperProcPolicy.PreferSwiftCoil"))
        self.assertIn("skill = lane == 1 ? flank : lane == 2 ? rear :", forecast)
        self.assertIn("is not { LemureShroud: 0, EnshroudedTimeRemaining: 0 })", forecast)
        suppressions = forecast.count("Plugin.PositionalHint.Observe(job, target.GameObjectId, null, now);")
        self.assertEqual(suppressions, 2)
