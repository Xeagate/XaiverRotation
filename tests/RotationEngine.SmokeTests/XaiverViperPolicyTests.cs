using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverViperPolicyTests
{
    public static void Run()
    {
        if (XaiverViperTiming.CanBeginGenerationRoute(89, (_,_) => true) ||
            !XaiverViperTiming.CanBeginGenerationRoute(90, (_,_) => true) ||
            !XaiverViperTiming.CanBeginGenerationRoute(95, (_,expected) => expected != "Ouroboros") ||
            XaiverViperTiming.CanBeginGenerationRoute(96, (_,expected) => expected != "Ouroboros") ||
            !XaiverViperTiming.CanBeginGenerationRoute(100, (_,_) => true) ||
            XaiverViperTiming.CanBeginGenerationRoute(101, (_,_) => true))
            throw new Exception("Viper must prove four or five mandatory generations only at their actual synced level.");
        foreach(var expected in new[]{"First Generation","Second Generation","Third Generation","Fourth Generation","Ouroboros"})
            if(XaiverViperTiming.CanBeginGenerationRoute(100,(_,step)=>step!=expected))
                throw new Exception("A disabled mandatory result must deny automatic Reawaken: " + expected);
        if(!XaiverViperTiming.CanBeginGenerationRoute(90,(root,_)=>root!="Steel Fangs") ||
            XaiverViperTiming.CanBeginGenerationRoute(90,(root,_)=>root is not ("Steel Fangs" or "Steel Maw")) ||
            !XaiverViperTiming.CanBeginGenerationRoute(100,(root,_)=>root!="Swiftskin's Coil") ||
            XaiverViperTiming.CanBeginGenerationRoute(100,(root,_)=>root is not ("Swiftskin's Coil" or "Swiftskin's Den")))
            throw new Exception("A usable alternate native parent preserves the route, but disabling both denies it.");

        if (!XaiverViperQuickPolicy.PreferOpeningVice(true, 12_000, false, 6, 6, 0) ||
            XaiverViperQuickPolicy.PreferOpeningVice(true, 12_001, false, 6, 6, 0) ||
            XaiverViperQuickPolicy.PreferOpeningVice(true, -1, false, 6, 6, 0) ||
            XaiverViperQuickPolicy.PreferOpeningVice(true, 8_000, true, 6, 6, 0) ||
            XaiverViperQuickPolicy.PreferOpeningVice(true, 8_000, false, 6, 6, 10))
            throw new Exception("The optional Vice opener must not restart or spend a ready free Reawaken.");
        if (XaiverViperProcPolicy.ViceRefillSeconds(40, 35) != 5 ||
            XaiverViperProcPolicy.ViceRefillSeconds(80, 35) != 5 ||
            XaiverViperProcPolicy.ViceRefillSeconds(80, 75) != 5 ||
            XaiverViperProcPolicy.ViceRefillSeconds(2.5f, 2) is not null ||
            XaiverViperProcPolicy.ViceRefillSeconds(40, 41) is not null ||
            !XaiverViperProcPolicy.ViceChargeAtRisk(1, 0) ||
            !XaiverViperProcPolicy.ViceChargeAtRisk(2, null) ||
            !XaiverViperProcPolicy.ViceChargeAtRisk(1, 6) ||
            XaiverViperProcPolicy.ViceChargeAtRisk(1, 6.01f) ||
            XaiverViperProcPolicy.ViceChargeAtRisk(1, float.NaN) ||
            XaiverViperProcPolicy.ViceChargeAtRisk(0, 1) ||
            !XaiverViperProcPolicy.ShouldMakeCoilRoom(2, 2, true, false) ||
            !XaiverViperProcPolicy.ShouldMakeCoilRoom(3, 3, false, true) ||
            XaiverViperProcPolicy.ShouldMakeCoilRoom(2, 3, true, true) ||
            XaiverViperProcPolicy.ShouldMakeCoilRoom(3, 3, false, false) ||
            !XaiverViperProcPolicy.CanInsertVice(0, 0, chargeAtRisk: true) ||
            !XaiverViperProcPolicy.CanInsertVice(10, 0, chargeAtRisk: true) ||
            XaiverViperProcPolicy.CanInsertVice(9, 0, chargeAtRisk: true) ||
            XaiverViperProcPolicy.CanInsertVice(0, 0, chargeAtRisk: false))
            throw new Exception("Vice charge overcap and coil resource overcap must be budgeted separately.");

        if (!XaiverViperQuickPolicy.MayDumpCoils(true, 1, 3, 6, 6, 0, null) ||
            !XaiverViperQuickPolicy.MayDumpCoils(true, 1, 2, 6, 6, 0, 20) ||
            XaiverViperQuickPolicy.MayDumpCoils(true, 1, 3, 6, 6, 0, 5) ||
            XaiverViperQuickPolicy.MayDumpCoils(true, 1, 3, 6, 6, 7, 20) ||
            XaiverViperQuickPolicy.MayDumpCoils(false, 1, 3, 6, 6, 0, 20))
            throw new Exception("The optional coil dump must preserve upkeep and impending burst.");
        if (XaiverViperTiming.NativeWeaveRemaining(1.4f, .45f) != .45f ||
            XaiverViperTiming.NativeWeaveRemaining(0, 2.3f) != 2.3f ||
            XaiverViperTiming.NativeWeaveRemaining(1.15f, 2.3f) != 2.3f ||
            !XaiverViperTiming.MayUseFiveYalmFollowup(1, false, 5, true) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(1, true, 4, true) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(1, false, 5.01f, true) ||
            !XaiverViperTiming.MayUseFiveYalmFollowup(6, true, 5, true) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(6, true, 5.1f, true) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(6, true, 4, false) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(7, true, 4, true) ||
            !XaiverViperTiming.MayUseFiveYalmFollowup(7, false, 4, true) ||
            XaiverViperTiming.MayUseFiveYalmFollowup(8, false, 4, true))
            throw new Exception("Viper native special recast must cap the weave, and Legacy keeps its exact range.");

        if (!XaiverViperTiming.CanUseTwinWeave(9, "Uncoiled Fury", 3.5f, true, 1, 1.08f, 0) ||
            !XaiverViperTiming.CanUseTwinWeave(7, "Hunter's Coil", 2.0f, true, 1, .91f, 0) ||
            XaiverViperTiming.CanUseTwinWeave(7, "Hunter's Coil", 2.0f, true, 1, .80f, 0) ||
            XaiverViperTiming.CanUseTwinWeave(7, "Hunter's Coil", 2.0f, true, 1, 1.1f, .02f) ||
            XaiverViperTiming.CanUseTwinWeave(7, "Hunter's Coil", 2.0f, false, 1, 1.1f, 0) ||
            XaiverViperTiming.CanUseTwinWeave(7, "Hunter's Coil", null, true, 1, 1.1f, 0) ||
            XaiverViperTiming.CanUseTwinWeave(3, "First Generation", 1.5f, true, 1, 1.1f, 0) ||
            XaiverViperTiming.CanUseTwinWeave(9, "Uncoiled Fury", 3.5f, true, 2, 2.0f, 0) ||
            !XaiverMeleeLivePolicy.HasMeleeSpecialRecast(41, "Uncoiled Fury"))
            throw new Exception("Twin windows admit a safe second weave only with measured recast and preserved native lock.");
        var generations = new[] { "First Generation", "Second Generation", "Third Generation", "Fourth Generation" };
        for (var i = 0; i < generations.Length; i++)
        {
            byte stage = (byte)(7 + i);
            if (XaiverViperTiming.ExpectedGeneration(90, 4 - i, stage, true) != generations[i] ||
                XaiverViperTiming.ExpectedGeneration(96, 5 - i, stage, true) != generations[i] ||
                XaiverViperTiming.ExpectedGeneration(100, 5 - i, stage, false) is not null)
                throw new Exception($"Viper native generation stage did not agree with synced tribute at index {i}.");
        }
        if (XaiverViperTiming.ExpectedGeneration(95, 1, 10, true) != "Fourth Generation" ||
            XaiverViperTiming.ExpectedGeneration(96, 1, 11, true) != "Ouroboros" ||
            XaiverViperTiming.ExpectedGeneration(96, 3, 8, true) is not null ||
            XaiverViperTiming.ExpectedGeneration(89, 4, 7, true) is not null)
            throw new Exception("Viper should never infer a different Generation from a transient gauge.");

        if (XaiverViperProcPolicy.TailAtStage(1, false) != "Death Rattle" ||
            XaiverViperProcPolicy.TailAtStage(2, false) != "Last Lash" ||
            XaiverViperProcPolicy.TailAtStage(1, true) is not null ||
            XaiverViperProcPolicy.TailAtStage(6, true) != "Fourth Legacy" ||
            XaiverViperProcPolicy.TailAtStage(6, false) is not null ||
            XaiverViperProcPolicy.TwinStage(7) != ("Twinfang Bite", "Twinblood Bite") ||
            XaiverViperProcPolicy.TwinStage(8) != ("Twinfang Thresh", "Twinblood Thresh") ||
            XaiverViperProcPolicy.TwinStage(9) != ("Uncoiled Twinfang", "Uncoiled Twinblood"))
            throw new Exception("Viper proc lanes must match the observed Serpent gauge.");

        if (!XaiverViperProcPolicy.CanRecoverUnbuffedTwin(false, false, 2000) ||
            XaiverViperProcPolicy.CanRecoverUnbuffedTwin(false, false, 1999) ||
            XaiverViperProcPolicy.CanRecoverUnbuffedTwin(true, false, 4300) ||
            !XaiverViperProcPolicy.OpensTwinStage("Uncoiled Fury", 9) ||
            XaiverViperProcPolicy.OpensTwinStage("Swiftskin's Coil", 8) ||
            !XaiverViperProcPolicy.OpensTwinStage("Hunter's Den", 8) ||
            !XaiverViperProcPolicy.IsBasicContinuation("Bloodied Maw") ||
            XaiverViperProcPolicy.IsBasicContinuation("Reaving Maw"))
            throw new Exception("Viper recovery must be bounded, without swapping a known venom or repeating a late weave.");

        foreach (var (stage, precursor, first) in new (byte, string, int)[]
        {
            (7, "Hunter's Coil", 1), (7, "Swiftskin's Coil", 2),
            (8, "Hunter's Den", 1), (8, "Swiftskin's Den", 2), (9, "Uncoiled Fury", 1),
        })
        {
            var second = 3 ^ first;
            if (XaiverViperProcPolicy.PickTwinLane(stage, false, false, precursor, 0, 179, 0) != 0 ||
                XaiverViperProcPolicy.PickTwinLane(stage, false, false, precursor, 0, 180, 0) != first ||
                XaiverViperProcPolicy.PickTwinLane(stage, false, false, precursor, first, 45, 0) != second ||
                XaiverViperProcPolicy.PickTwinLane(stage, true, true, precursor, 3, 500, 0) != 0)
                throw new Exception($"The native-confirmed twin sequence stalled or repeated after {precursor}.");
        }
        if (XaiverViperProcPolicy.PickTwinLane(7, false, true, "Hunter's Coil", 0, 20, 0) != 2 ||
            XaiverViperProcPolicy.PickTwinLane(7, true, false, "Hunter's Coil", 1, 44, 0) != 0 ||
            XaiverViperProcPolicy.PickTwinLane(8, false, false, "Hunter's Coil", 0, 500, 500) != 0 ||
            XaiverViperProcPolicy.PickTwinLane(9, false, false, null, 0, 180, 1999) != 0 ||
            XaiverViperProcPolicy.PickTwinLane(9, false, false, null, 0, 2000, 2000) != 3)
            throw new Exception("A fresh status is authoritative; a different or unknown precursor cannot use the fast path.");

        if (!XaiverViperProcPolicy.HasSafeReawakenWindow(100, 0, 4, true, 25, 25, 25, 2.5f) ||
            XaiverViperProcPolicy.HasSafeReawakenWindow(50, 0, 45, true, 25, 25, 25, 2.5f) ||
            !XaiverViperProcPolicy.HasSafeReawakenWindow(50, 0, 46, true, 25, 25, 25, 2.5f) ||
            XaiverViperProcPolicy.HasSafeReawakenWindow(50, 10, 4, true, 10, 25, 25, 2.5f) ||
            XaiverViperProcPolicy.HasSafeReawakenWindow(100, 0, 4, true, 25, 25, 15, 2.5f) ||
            !XaiverViperProcPolicy.HasSafeReawakenWindow(0, 10, 4, true, 25, 25, 0, 2.5f))
            throw new Exception("Viper must reserve a real buff window and protect a live, expiring combo.");
        if (!XaiverViperProcPolicy.ShouldSpendViperCoil(2, 3, 25, 25, 0, 100) ||
            XaiverViperProcPolicy.ShouldSpendViperCoil(1, 3, 25, 25, 0, 100) ||
            XaiverViperProcPolicy.ShouldSpendViperCoil(3, 3, 25, 25, 5, 100) ||
            XaiverViperProcPolicy.CanInsertVice(7.5f, 10))
            throw new Exception("Vice and Uncoiled spend require the right window and protect Ready to Reawaken.");

        if (XaiverViperProcPolicy.PreferSecondFinisher(true, false, false, true) ||
            !XaiverViperProcPolicy.PreferSecondFinisher(true, true, false, true) ||
            !XaiverViperProcPolicy.PreferSwiftSecondStep(1, 25, true, false) ||
            XaiverViperProcPolicy.PreferSwiftSecondStep(25, 1, false, true) ||
            XaiverViperProcPolicy.PreferSwiftCoil(5, 25, false, true) ||
            !XaiverViperProcPolicy.PreferSwiftCoil(20, 25, false, true) ||
            XaiverViperProcPolicy.PreferSteelStarter(false) || !XaiverViperProcPolicy.PreferSteelStarter(true) ||
            XaiverViperProcPolicy.Positional("Jagged Maw") != 0 ||
            XaiverViperProcPolicy.Positional("Hunter's Coil") != 1 ||
            XaiverViperProcPolicy.Positional("Hindsbane Fang") != 2)
            throw new Exception("Viper preserves venom and urgent buffs before using position to break equivalent choices.");
    }
}
