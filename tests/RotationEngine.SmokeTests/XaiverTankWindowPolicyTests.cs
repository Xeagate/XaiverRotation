using XaiverRotation.Engine;
using static XaiverRotation.Engine.XaiverTankWindowPolicy;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTankWindowPolicyTests
{
    internal static void Run()
    {
        if (!SavePaladinFollowup(2, 8, 7, 2.5f) || SavePaladinFollowup(3, 8, 7, 2.5f) ||
            SavePaladinFollowup(0, 8, 7, 2.5f) || SavePaladinFollowup(2, 2, 7, 2.5f) ||
            SavePaladinFollowup(2, 8, 2.7f, 2.5f) || SavePaladinFollowup(2, 8, float.NaN, 2.5f))
            throw new Exception("PLD: save a real follow-up only if Goring and Fight or Flight both survive.");

        if (!TryWarriorPath(50, true, true, false) || TryWarriorPath(49, true, true, false) ||
            TryWarriorPath(100, false, true, false) || TryWarriorPath(100, true, false, false) ||
            TryWarriorPath(100, true, true, true))
            throw new Exception("WAR: Path is the alternate after Maim, not an unconditional replacement for Eye.");

        if (!MakeBloodRoom(62, 80, false, false, 2.5f, 2.5f) ||
            MakeBloodRoom(61, 80, false, false, 0, 2.5f) || MakeBloodRoom(100, 70, false, false, 0, 2.5f) ||
            MakeBloodRoom(100, 101, false, false, 0, 2.5f) || MakeBloodRoom(100, 80, true, false, 0, 2.5f) ||
            MakeBloodRoom(100, 80, false, true, 0, 2.5f) || MakeBloodRoom(100, 80, false, false, 2.6f, 2.5f) ||
            MakeBloodRoom(100, 80, false, false, float.PositiveInfinity, 2.5f))
            throw new Exception("DRK: only a confirmed imminent generator should override shadow banking.");

        foreach (var area in new[] { false, true })
        {
            var ready = new HashSet<XaiverTankIntent> { XaiverTankIntent.SingleCombo, XaiverTankIntent.AreaCombo };
            var state = new XaiverTankCombatState(XaiverTankJob.DarkKnight, true, true, area, true, false,
                false, 80, 100, 6000, 3000, false, false, false, false);
            if (XaiverDarkKnightPolicy.MaySpendBlood(80, false, false, 5, 0))
                throw new Exception("DRK: original banking scenario changed.");
            var spender = area ? XaiverTankIntent.Quietus : XaiverTankIntent.Bloodspiller;
            if (MakeBloodRoom(100, 80, false, false, 1, 2.5f)) ready.Add(spender);
            if (XaiverTankRotation.Evaluate(state, ready).Gcd != spender)
                throw new Exception("DRK: enabled spender did not reach rotation output.");
        }

        if (!ProtectReignBeforeFang(100, 0, 7.5f, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(99, 0, 7, 0, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 1, 7, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 8, 0, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 0, 2, 0, 3, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 7, 4, 3, 0, 2.5f) || ProtectReignBeforeFang(100, 0, 7, 0, 4, 0, 2.5f) ||
            ProtectReignBeforeFang(100, 0, 7, 0, 3, 5, 2.5f) || ProtectReignBeforeFang(100, 0, 7, 0, 3, 0, float.NaN))
            throw new Exception("GNB: no new chain at the cost of Reign; respect competing deadlines.");
        Console.WriteLine("PASS: PLD follow-up, WAR Maim fallback, DRK blood headroom, GNB Reign vs Fang.");
    }
}
