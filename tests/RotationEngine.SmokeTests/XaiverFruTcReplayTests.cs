using System;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

public static class XaiverFruTcReplayTests
{
    public static void Run()
    {
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        var replay = new XaiverFruRaidPreview();
        replay.BeginRun(1);
        replay.ObserveTargetable(1, 10, XaiverFruRaidPreview.Fatebreaker, 10, true);
        Check(replay.ObserveCast(1, 11, XaiverFruRaidPreview.Fatebreaker, 12, 40144, FruCastObservation.Started, 1) is null, "P1 clone");
        Check(replay.ObserveCast(1, 12, XaiverFruRaidPreview.Fatebreaker, 10, 40144, FruCastObservation.Started, 1)?.Name == "暴風破", "P1 cast label");
        Check(replay.ObserveCast(1, 13, XaiverFruRaidPreview.Fatebreaker, 10, 40144, FruCastObservation.Started, 1) is null, "P1 duplicate");
        replay.ObserveTargetable(1, 20, XaiverFruRaidPreview.ShivaP2, 20, true);
        Check(replay.ObserveCast(1, 21, XaiverFruRaidPreview.ShivaP2, 21, 40224, FruCastObservation.Started, 1) is null, "Wrong Shiva");
        Check(replay.ObserveCast(1, 22, XaiverFruRaidPreview.ShivaP2, 20, 40224, FruCastObservation.Started, 1)?.Name == "絕對零度", "P2 marker");
        replay.ObserveIceVeil(1, 23, 30, false);
        replay.ObserveTargetable(1, 24, XaiverFruRaidPreview.GaiaP3, 40, true);
        Check(replay.Phase == FruReadOnlyPhase.CrystalIntermission, "Premature Gaia");
        replay.ObserveIceVeil(1, 25, 31, true);
        replay.ObserveCast(1, 26, XaiverFruRaidPreview.Helper, 99, 40226, FruCastObservation.Started, 2);
        Check(!replay.JunctionObserved, "Junction cannot be a cast start");
        replay.ObserveCast(1, 27, XaiverFruRaidPreview.Helper, 99, 40226, FruCastObservation.Effect, 2);
        Check(replay.JunctionObserved && replay.Phase == FruReadOnlyPhase.CrystalIntermission, "Junction is effect only");
        replay.ObserveIceVeil(1, 28, 30, true);
        replay.ObserveTargetable(1, 29, XaiverFruRaidPreview.GaiaP3, 40, false);
        Check(replay.Phase == FruReadOnlyPhase.CrystalIntermission, "Gaia is not targetable");
        replay.ObserveTargetable(1, 30, XaiverFruRaidPreview.GaiaP3, 40, true);
        replay.ObserveTargetable(1, 31, XaiverFruRaidPreview.GaiaP3, 40, true);
        Check(replay.Phase == FruReadOnlyPhase.P3 && replay.Boss(XaiverFruRaidPreview.GaiaP3)?.FirstTargetableMs == 30, "P3 first targetability");
        replay.ObserveTargetable(1, 32, XaiverFruRaidPreview.ShivaP4, 50, true);
        replay.ObserveTargetable(1, 34, XaiverFruRaidPreview.ShivaP4, 50, false);
        replay.ObserveTargetable(1, 33, XaiverFruRaidPreview.ShivaP4, 50, true);
        replay.ObserveTargetable(1, 35, XaiverFruRaidPreview.ShivaP4, 51, true);
        replay.ObserveTargetable(1, 36, XaiverFruRaidPreview.GaiaP4, 60, true);
        Check(!replay.BothCurrentlyTargetable && replay.Boss(XaiverFruRaidPreview.ShivaP4)?.FirstTargetableMs == 32, "Stale or wrong instance updates");
        replay.ObserveTargetable(1, 37, XaiverFruRaidPreview.ShivaP4, 50, true);
        Check(replay.BothCurrentlyTargetable, "Current dual targets");
        replay.ObserveCast(1, 38, XaiverFruRaidPreview.GaiaP4, 61, 40298, FruCastObservation.Started, 3);
        replay.ObserveCast(1, 38, XaiverFruRaidPreview.ShivaP4, 50, 40240, FruCastObservation.Started, 4);
        Check(!replay.CrystallizeTimeActive, "Wrong instance or Shiva visual");
        Check(replay.ObserveCast(1, 39, XaiverFruRaidPreview.GaiaP4, 60, 40298, FruCastObservation.Started, 5)?.Name == "時間結晶", "Gaia anchor");
        Check(replay.ObserveCast(1, 40, XaiverFruRaidPreview.GaiaP4, 60, 40298, FruCastObservation.Started, 5) is null, "Duplicate anchor");
        replay.ObserveCrystalStatus(1, 41, 100, 3263, true);
        replay.ObserveCrystalStatus(1, 42, 200, 2461, true);
        replay.ObservePlayerDeath(1, 43, 100, true);
        replay.ObserveCrystalStatus(1, 44, 100, 3263, false);
        replay.ObservePlayerDeath(1, 45, 100, false);
        replay.ObserveCrystalStatus(1, 46, 100, 2462, true);
        Check(replay.PlayerCrystalStatuses(100).Count == 0 && replay.PlayerCrystalStatuses(200).Count == 1, "Independent players, no revival replay");
        replay.ObserveCast(1, 47, XaiverFruRaidPreview.ShivaP4, 50, 40230, FruCastObservation.Started, 6);
        replay.ObserveCast(1, 48, XaiverFruRaidPreview.GaiaP4, 60, 40298, FruCastObservation.Started, 7);
        Check(!replay.CrystallizeTimeActive && replay.PlayerCrystalStatuses(200).Count == 0, "A closed window does not reopen");
        replay.ObserveTargetable(1, 49, XaiverFruRaidPreview.Pandora, 70, true);
        Check(replay.Phase == FruReadOnlyPhase.P5 && !replay.BothCurrentlyTargetable, "P5");
        replay.BeginRun(2);
        replay.ObserveTargetable(1, 99, XaiverFruRaidPreview.Fatebreaker, 10, true);
        replay.EndRun(1, 99);
        Check(replay.Phase == FruReadOnlyPhase.AwaitingP1 && replay.Boss(XaiverFruRaidPreview.GaiaP4) is null, "Previous run isolated");
        Console.WriteLine("FRU replay checks passed.");
    }
}
