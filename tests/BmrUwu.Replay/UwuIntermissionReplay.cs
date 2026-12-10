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

        var replay = new XaiverUwuIntermissionReplay();
        for (long pull = 1; pull <= 2; ++pull)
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
            replay.Wipe(pull);
            replay.Begin(pull);
            Check(replay.Stage == XaiverUwuIntermissionStage.Idle && replay.IntermissionAnchor == null &&
                  replay.UltimaAnchor == null && replay.SuppressionAnchor == null, "wipe clears both transition and combat anchors");
        }
        Console.WriteLine("PASS: UWU Titan retirement, ordered intermission, Ultima targetability and Suppression entry over two pulls.");
    }
}
