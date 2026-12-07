using System.Numerics;
using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

internal static class SuppressionReplay
{
    public static void Run(ReplayClock clock, Action<bool, string> check)
    {
        var host = new BossModule(clock);
        var west = new Actor((uint)OID.GarudaSister, new(100, 100));
        var east = new Actor((uint)OID.GarudaSister, new(160, 100));
        host.ObservedEnemies.AddRange([west, east, new Actor((uint)OID.Garuda, new(101, 100))]);
        var marked = new Actor(0, new(115, 100)) { InstanceID = 501, Role = Role.Healer };
        var wrongSide = new Actor(0, new(99, 100)) { InstanceID = 502, Role = Role.Melee };
        var near = new Actor(0, new(103, 102)) { InstanceID = 503, Role = Role.Melee };
        var tank = new Actor(0, new(104, 100)) { InstanceID = 504, Role = Role.Tank };
        host.Raid.Slots = [(7, marked), (1, wrongSide), (6, near), (2, tank)];
        uint icon = (uint)IconID.MistralSong;
        var port = new P4MistralSong(host);
        TextHints Hints(P4MistralSong mechanics, int slot, Actor actor)
        {
            var hints = new TextHints();
            mechanics.AddHints(slot, actor, hints);
            return hints;
        }
        void Draw(P4MistralSong mechanics)
        {
            host.Arena.MarkedActors.Clear();
            host.Arena.Lines.Clear();
            mechanics.DrawArenaForeground(7, marked);
        }

        port.OnEventIcon(near, icon + 1, marked.InstanceID);
        port.OnEventIcon(near, icon, 9999);
        port.Update();
        Draw(port);
        check(host.Arena.MarkedActors.Count == 0 && Hints(port, 6, near).Items.Count == 0,
            "Without a valid marked party slot, Suppression must not emit lines or hints.");

        port.OnEventIcon(near, icon, marked.InstanceID);
        port.Update();
        Draw(port);
        check(host.Arena.MarkedActors.SequenceEqual([west, east]) &&
              host.Arena.Lines.SequenceEqual([(west.Position, near.Position, Colors.Danger)]),
            "A closer actor on the wrong side is excluded; the 45-yalm east target is outside the search radius.");
        check(Hints(port, 2, tank).Items.SequenceEqual(["Intercept add!"]) &&
              Hints(port, 6, near).Items.SequenceEqual(["GTFO from add!"]) &&
              Hints(port, 1, wrongSide).Items.Count == 0,
            "The selected non-tank and intercepting tank get separate upstream text without duplicate warnings.");

        near.Position = new(100, 101);
        port.Update();
        Draw(port);
        check(host.Arena.Lines.Single().To == near.Position, "The 90-degree boundary is included.");
        near.Position = new(99.99f, 101);
        port.Update();
        Draw(port);
        check(host.Arena.Lines.Single().To == tank.Position && Hints(port, 2, tank).Items.SequenceEqual(["GTFO from add!"]),
            "Past the 90-degree boundary, the closest valid tank takes the line without an intercept warning.");

        tank.Position = new(102, 100);
        marked.Position = new(120, 100);
        port.Update();
        Draw(port);
        check(host.Arena.Lines.SequenceEqual([(west.Position, tank.Position, Colors.Danger), (east.Position, marked.Position, Colors.Danger)]),
            "Recompute nearest intercept after movement, including a target exactly 40 yalms out.");
        marked.Position = new(119.99f, 100);
        port.Update();
        Draw(port);
        check(host.Arena.Lines.SequenceEqual([(west.Position, tank.Position, Colors.Danger)]),
            "Moving just outside 40 yalms clears the old line without clearing the other sister.");

        var reset = new P4MistralSong(host);
        reset.Update();
        Draw(reset);
        check(host.Arena.MarkedActors.Count == 0 && host.Arena.Lines.Count == 0,
            "Recreating the component clears marks instead of leaking the last pull.");
    }
}
