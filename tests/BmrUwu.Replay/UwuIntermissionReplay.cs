using BossMod.Stormblood.Ultimate.UWU;
using XaiverRotation.Engine;

internal static class UwuIntermissionReplay
{
    public static void Run()
    {
        static void Check(bool result, string scenario)
        {
            if (!result) throw new InvalidOperationException("UWU intermission: " + scenario);
        }
        Check(XaiverUwuIntermissionReplay.Titan == (uint)OID.Titan &&
              XaiverUwuIntermissionReplay.Helper == (uint)OID.Helper &&
              XaiverUwuIntermissionReplay.MagitekBit == (uint)OID.MagitekBit &&
              XaiverUwuIntermissionReplay.Lahabrea == (uint)OID.Lahabrea &&
              XaiverUwuIntermissionReplay.UltimaWeapon == (uint)OID.UltimaWeapon &&
              XaiverUwuIntermissionReplay.Freefire == (uint)AID.FreefireIntermission &&
              XaiverUwuIntermissionReplay.Blight == (uint)AID.Blight &&
              XaiverUwuIntermissionReplay.Ultima == (uint)AID.Ultima &&
              XaiverUwuIntermissionReplay.TankPurge == (uint)AID.TankPurge &&
              XaiverUwuIntermissionReplay.HomingLasers == (uint)AID.HomingLasers &&
              XaiverUwuIntermissionReplay.Suppression == (uint)AID.UltimateSuppression, "verify pinned source IDs");
        Check(XaiverUwuIntermissionReplay.LaserCenter == (uint)AID.AetherochemicalLaserCenter &&
              XaiverUwuIntermissionReplay.AethericBoom == (uint)AID.AethericBoom &&
              XaiverUwuIntermissionReplay.PrepareGaruda == (uint)AID.PrepareGaruda &&
              XaiverUwuIntermissionReplay.PrepareIfrit == (uint)AID.PrepareIfrit &&
              XaiverUwuIntermissionReplay.PrepareTitan == (uint)AID.PrepareTitan &&
              XaiverUwuIntermissionReplay.EnrageVictim == (uint)AID.EnrageSelectVictim, "verify pinned tail IDs");

        var replay = new XaiverUwuIntermissionReplay();
        for (long pull = 1; pull <= 3; ++pull)
        {
            replay.Begin(pull);
            void Actor(long now, OID oid, ulong instance, uint hp, bool targetable) => replay.Actor(pull, now, (uint)oid, instance, hp, targetable);
            bool Effect(long now, long occurred, OID oid, ulong instance, AID action) => replay.Effect(pull, now, occurred, (uint)oid, instance, (uint)action);
            bool Cast(long now, OID oid, ulong instance, AID action) => replay.Cast(pull, now, now, (uint)oid, instance, (uint)action);
            if (pull == 2)
                Check(!replay.Effect(1, 900000, 900000, (uint)OID.Helper, 90, (uint)AID.FreefireIntermission), "old pull cannot change clock");
            Actor(10, OID.Titan, 21, 99, true);
            Actor(100, OID.Titan, 21, 50, false);
            Check(replay.Stage == XaiverUwuIntermissionStage.Titan && replay.IntermissionAnchor == null, "temporary disappearance");
            Actor(200, OID.Titan, 22, 1, false);
            Check(replay.Stage == XaiverUwuIntermissionStage.Titan, "wrong Titan instance");
            Actor(500, OID.Titan, 21, 1, false);
            Check(replay.Stage == XaiverUwuIntermissionStage.Intermission && replay.IntermissionAnchor == 500, "verified Titan retirement");
            Check(!Effect(10000, 499, OID.Helper, 90, AID.FreefireIntermission), "old effect does not enter the new intermission");
            Check(!Effect(10001, 10001, OID.Lahabrea, 31, AID.Blight), "out-of-order Blight");
            Check(Effect(12000, 12000, OID.Helper, 90, AID.FreefireIntermission), "ordered effect after downtime");
            Check(!Effect(12001, 12000, OID.Helper, 90, AID.FreefireIntermission), "duplicate effect");
            Actor(13000, OID.MagitekBit, 41, 50, true);
            Check(Effect(14000, 14000, OID.Lahabrea, 31, AID.Blight), "Blight from Lahabrea");
            Check(!Effect(14001, 14000, OID.Lahabrea, 31, AID.Blight), "duplicate Blight");
            Actor(15000, OID.Lahabrea, 31, 40, true);
            Check(!Effect(15100, 15100, OID.UltimaWeapon, 51, AID.TransitionUltima), "transition visual is not a cue");
            Actor(15200, OID.UltimaWeapon, 51, 80, true);
            Check(replay.UltimaAnchor == null, "early targetability does not lock");
            Check(Cast(16000, OID.UltimaWeapon, 51, AID.Ultima), "intermission Ultima cast");
            Actor(22000, OID.UltimaWeapon, 52, 79, true);
            Check(replay.UltimaAnchor == null, "wrong Ultima instance");
            Actor(22500, OID.UltimaWeapon, 51, 79, true);
            Actor(22600, OID.UltimaWeapon, 51, 78, true);
            Check(replay.UltimaAnchor == 22500 && replay.Stage == XaiverUwuIntermissionStage.UltimaAttackable &&
                  replay.SuppressionAnchor == null, "attackable anchor locks once; not Suppression");
            Check(!Effect(22700, 14000, OID.Lahabrea, 31, AID.Blight), "late intermission cue cannot replay");
            Check(Cast(23000, OID.UltimaWeapon, 51, AID.TankPurge) &&
                  Cast(28000, OID.UltimaWeapon, 51, AID.HomingLasers), "selected active casts");
            Check(Cast(50000, OID.UltimaWeapon, 51, AID.UltimateSuppression) &&
                  replay.Stage == XaiverUwuIntermissionStage.Suppression && replay.SuppressionAnchor == 50000 &&
                  replay.UltimaAnchor == 22500, "independent Suppression entry");
            Actor(50100, OID.UltimaWeapon, 51, 50, false);
            Check(!Cast(50200, OID.UltimaWeapon, 51, AID.TankPurge), "Purge requires observed lasers");
            Check(Cast(51000, OID.Ifrit, 41, AID.Eruption) &&
                  Cast(52000, OID.UltimaWeapon, 51, AID.LightPillar) &&
                  Cast(52100, OID.Garuda, 21, AID.MistralSongCone), "selected Suppression casts");
            Check(Cast(53000, OID.UltimaWeapon, 51, AID.AetherochemicalLaserCenter) &&
                  !Cast(53000, OID.UltimaWeapon, 51, AID.AetherochemicalLaserCenter) &&
                  Cast(54000, OID.UltimaWeapon, 51, AID.AetherochemicalLaserLeft) &&
                  Cast(55000, OID.UltimaWeapon, 51, AID.AetherochemicalLaserRight), "three observed lasers, no duplicate");
            Actor(55500, OID.UltimaWeapon, 51, 40, true);
            Check(replay.ReturnAnchor == null, "too early before suppression purge");
            Check(Cast(56000, OID.UltimaWeapon, 51, AID.TankPurge), "Purge during downtime");
            Actor(57000, OID.UltimaWeapon, 51, 39, true);
            Check(replay.ReturnAnchor == 57000 && replay.FirstPrimal == null, "return doesn't guess primal order");
            Check(Cast(58000, OID.UltimaWeapon, 51, AID.Ultima) &&
                  Cast(60000, OID.UltimaWeapon, 51, AID.AethericBoom), "post-return cast order");
            AID[] order = pull switch
            {
                1 => [AID.PrepareGaruda, AID.PrepareIfrit, AID.PrepareTitan],
                2 => [AID.PrepareIfrit, AID.PrepareGaruda, AID.PrepareTitan],
                _ => [AID.PrepareTitan, AID.PrepareIfrit, AID.PrepareGaruda],
            };
            for (int index = 0; index < order.Length; ++index)
            {
                long time = 65000 + index * 5000;
                var prepare = order[index];
                Check(Cast(time, OID.UltimaWeapon, 51, prepare) &&
                      !Cast(time, OID.UltimaWeapon, 51, prepare) &&
                      !Cast(time + 1, OID.UltimaWeapon, 51, order[(index + 1) % 3]) &&
                      replay.CompletedPrimals == index, "only the observed Prepare, no duplicate or prefire");
                var (primal, raidwide) = prepare switch
                {
                    AID.PrepareGaruda => (OID.Garuda, AID.AerialBlast),
                    AID.PrepareIfrit => (OID.Ifrit, AID.Hellfire),
                    _ => (OID.Titan, AID.EarthenFury),
                };
                Check(!Cast(time + 2, OID.Helper, 90, raidwide) &&
                      Cast(time + 2500, primal, 71, raidwide), "observe each primal raidwide from the correct source");
            }
            Check(replay.FirstPrimal == (uint)order[0] && replay.CompletedPrimals == 3, "locked branch and three observed primals");
            Actor(80000, OID.UltimaWeapon, 51, 20, false);
            Actor(83000, OID.UltimaWeapon, 51, 20, true);
            Check(!Effect(83100, 83100, OID.UltimaWeapon, 51, AID.EnrageSequenceStart) &&
                  !Cast(83200, OID.UltimaWeapon, 51, AID.EnrageSelectVictim) &&
                  !Effect(83300, 83300, OID.Helper, 90, AID.EnrageSelectVictim), "visual, CastStart, or no party target cannot enrage");
            Check(!replay.Effect(pull, 83400, 82999, (uint)OID.Helper, 90, (uint)AID.EnrageSelectVictim, partyTarget: true) &&
                  replay.Effect(pull, 83500, 83500, (uint)OID.Helper, 90, (uint)AID.EnrageSelectVictim, partyTarget: true) &&
                  !replay.Effect(pull, 83600, 83500, (uint)OID.Helper, 90, (uint)AID.EnrageSelectVictim, partyTarget: true) &&
                  replay.EnrageAnchor == 83500 && replay.Stage == XaiverUwuIntermissionStage.Enrage, "only valid victim effect marks enrage once");
            replay.Wipe(pull);
            replay.Begin(pull);
            Check(replay.Stage == XaiverUwuIntermissionStage.Idle && replay.IntermissionAnchor == null &&
                  replay.UltimaAnchor == null && replay.SuppressionAnchor == null && replay.ReturnAnchor == null && replay.EnrageAnchor == null &&
                  replay.FirstPrimal == null && replay.CompletedPrimals == 0, "wipe clears transition, branch and enrage state");
        }
        Console.WriteLine("PASS: UWU through enrage victim effect; all three observed primal orders and fresh pulls.");
    }
}
