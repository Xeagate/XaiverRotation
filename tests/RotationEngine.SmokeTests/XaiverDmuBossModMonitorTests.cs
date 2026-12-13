using XaiverRotation.Engine;
using Sample = XaiverRotation.Engine.XaiverDmuBossModMonitor.Sample;

namespace XaiverRotation.SmokeTests;

internal static class XaiverDmuBossModMonitorTests
{
    internal static void Run()
    {
        var monitor = new XaiverDmuBossModMonitor();
        var first = new Sample(1000, 1363, 1094, "BossMod.Dawntrail.Ultimate.DMU.DMU",
            new(7, 0, 7, 100, 400, 400, 1), 1, 1, 1, 1, 2f, 2f, 1);
        var second = first with { Tick = 1120, LocalSeconds = 1.88f, HintSeconds = 1.88f };
        var next = first with { Tick = 1240, LocalSeconds = 1.76f, HintSeconds = 1.76f };
        var id = first.Identity;

        static void Check(bool valid, string label)
        {
            if (!valid) throw new InvalidOperationException($"DMU BMR comparison failed: {label}");
        }

        var o4s = new XaiverDmuBossModMonitor.LocalBomb(698, 7).Add(5546, 400, 2);
        Check(o4s.Count == 0 && o4s.Describe()!.Contains("目前未讀到"), "ignore DMU in O4S");
        o4s = o4s.Add(1384, 400, 3);
        Check(o4s.Count == 1 && !o4s.InWindow && o4s.Describe()!.Contains("1384") &&
            o4s.Describe()!.Contains("剩餘"), "O4S display only");
        var local = new XaiverDmuBossModMonitor.LocalBomb(1363, 7).Add(1384, 400, 4);
        Check(local.Count == 0, "ignore O4S in DMU");
        var early = local.Add(5546, 400, 14);
        Check(!early.InWindow && early.Describe()!.Contains("剩餘 14") && early.Source == 400, "early status");
        var active = local.Add(5546, 400, 7);
        Check(active.InWindow && active.Describe()!.Contains("5546"), "seven second threshold");
        var duplicate = active.Add(5546, 401, 6);
        Check(!duplicate.InWindow && duplicate.Describe()!.Contains("多筆"), "ambiguous status");
        foreach (var bad in new[] { float.NaN, float.PositiveInfinity, -1f, 0f })
        {
            var invalidTime = local.Add(5546, 400, bad);
            Check(!invalidTime.InWindow && invalidTime.Describe()!.Contains("無效"), "bad duration");
        }
        Check(new XaiverDmuBossModMonitor.LocalBomb(694, 7).Add(1384, 1, 4).Describe() == null, "O4 normal");
        Check(new XaiverDmuBossModMonitor.LocalBomb(1363, 0).Add(5546, 1, 4).Count == 0, "no player");
        Check(!local.InWindow && local.Describe()!.Contains("目前未讀到"), "new frame has no prior status");

        void Seed()
        {
            monitor.Reset();
            Check(monitor.Observe(first) == null, "first frame");
            Check(monitor.Observe(second)?.Contains("同期提示：靜（僅供對照）") == true, "stay");
        }

        Sample[] invalid =
        [
            next with { Zone = 0 }, next with { Content = 0 }, next with { ModuleType = null },
            next with { ModuleType = "DMU" }, next with { Identity = id with { PartyActor = 8 } },
            next with { Identity = id with { PartySlot = -1 } }, next with { Identity = id with { PartySlot = 8 } },
            next with { PartyMatches = 2 }, next with { PartyMatches = 0 },
            next with { KefkaCount = 0 }, next with { KefkaCount = 2 }, next with { NeoCount = 2 },
            next with { BombCount = 0 }, next with { BombCount = 2 },
            next with { Identity = id with { StatusSource = 399 } },
            next with { Identity = id with { NeoActor = 100, StatusSource = 100 } },
            next with { ModeAfter = 3 }, next with { ModeAfter = null },
            next with { Identity = id with { Mode = 2 }, ModeAfter = 2 },
            next with { HintSeconds = null }, next with { HintSeconds = float.PositiveInfinity },
            next with { LocalSeconds = float.NaN }, next with { LocalSeconds = 0 }, next with { HintSeconds = -1 },
            next with { LocalSeconds = 7.1f, HintSeconds = 7.1f }, next with { HintSeconds = 1.1f },
            next with { Tick = 1120 }, next with { Tick = 1090 },
            next with { LocalSeconds = 2f, HintSeconds = 2f },
        ];
        foreach (var bad in invalid)
        {
            Seed();
            Check(monitor.Observe(bad) == null, $"bad sample {bad}");
            Check(monitor.Observe(next with { Tick = 1360, LocalSeconds = 1.64f, HintSeconds = 1.64f }) == null,
                "old pair must not resume immediately");
        }
        foreach (var changed in new[] { id with { PartySlot = 1 }, id with { Player = 8, PartyActor = 8 },
            id with { StatusSource = 100 }, id with { KefkaActor = 101 }, id with { NeoActor = 401, StatusSource = 401 } })
        {
            Seed();
            Check(monitor.Observe(next with { Identity = changed }) == null, "changed witness");
        }

        Seed();
        Check(monitor.Observe(next with { Tick = 1500, LocalSeconds = 1.5f, HintSeconds = 1.5f }) == null, "gap");
        Seed();
        Check(monitor.Observe(next with { HintSeconds = 1.88f }) == null, "frozen hint");
        Seed();
        Check(monitor.Observe(next with { LocalSeconds = 1.88f }) == null, "frozen local status");
        Seed();
        monitor.Reset();
        Check(monitor.Observe(next) == null, "reset");
        var move = id with { Mode = 3, StatusSource = 0 };
        Check(monitor.Observe(next with { Tick = 1360, Identity = move, ModeAfter = 3 }) == null, "changed mode");
        Check(monitor.Observe(next with { Tick = 1480, LocalSeconds = 1.64f, HintSeconds = 1.64f,
            Identity = move, ModeAfter = 3 })?.Contains("同期提示：動（僅供對照）") == true, "move; anonymous status, display only");
        Console.WriteLine("PASS: DMU public hint comparison is contextual, fresh and advisory only.");
    }
}
