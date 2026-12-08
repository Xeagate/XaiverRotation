using System.Numerics;
using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

internal static class MesohighReplay
{
    public static void Run(Action<bool, string> check)
    {
        var start = DateTime.UnixEpoch.AddMinutes(7);
        var clock = new ReplayClock { Now = start };
        var main = new Actor(0, new(100, 99)) { InstanceID = 91, Role = Role.Tank };
        var westTank = new Actor(0, new(96, 100)) { InstanceID = 92, Role = Role.Tank };
        var preferred = new Actor(0, new(104, 101)) { InstanceID = 99, Role = Role.Melee, Class = ReplayClass.Damage };
        var alternate = new Actor(0, new(101, 105)) { InstanceID = 93, Role = Role.Melee, Class = ReplayClass.Damage };
        var support = new Actor(0, new(99, 105)) { InstanceID = 90, Role = Role.Healer, Class = ReplayClass.Support };
        var boss = new Actor((uint)OID.Garuda, new(100, 100)) { TargetID = main.InstanceID };
        var east = new Actor((uint)OID.GarudaSister, new(112, 100));
        var west = new Actor((uint)OID.GarudaSister, new(88, 100));
        var host = new BossModule(clock) { PrimaryActor = boss };
        host.Raid.Slots = [(0, main), (1, westTank), (3, support), (5, alternate), (7, preferred)];
        host.Raid.Party = [main, westTank, preferred, alternate, support];
        foreach (var a in host.Raid.Party) clock.Actors.ByInstance.Add(a.InstanceID, a);
        westTank.StatusExtras[(uint)SID.ThermalLow] = 2;
        foreach (var a in new[] { preferred, alternate, support }) a.StatusExtras[(uint)SID.ThermalLow] = 1;
        var assigned = Service.Config.Roles.Resolved;
        assigned[7] = PartyRolesConfig.Assignment.R2;

        try
        {
            var port = new P1Mesohigh(host);
            AIHints Read(int slot, Actor actor)
            {
                var r = new AIHints();
                port.AddAIHints(slot, actor, PartyRolesConfig.Assignment.Unassigned, r);
                return r;
            }
            host.ObserveEnemy(east);
            check(Read(7, preferred).Zones.Count == 0 && Read(7, preferred).ShapeDescriptors.Count == 0,
                "Assignment must wait for both observed sisters.");
            host.ObserveEnemy(west);
            var tether = (uint)TetherID.Mesohigh;
            west.Tether = new(tether, westTank.InstanceID);
            east.Tether = new(tether, support.InstanceID);
            port.OnTethered(west, new(tether + 1, westTank.InstanceID));
            check(Read(1, westTank).Zones.Single().Activation == default, "Other tether IDs must not start the timer.");
            port.OnTethered(west, west.Tether);
            clock.Now = start.AddSeconds(1);
            port.OnTethered(east, east.Tether);
            var deadline = start.AddSeconds(5.1);
            check(Read(1, westTank).Zones.Single() == (new SDInvertedCircle(new(94, 100), 1), deadline),
                "Two-stack tank receives west positioning; re-tether doesn't shift the original activation.");
            var expectedMidpoint = Vector2.Lerp(east.Position, support.Position, .5f);
            check(Read(7, preferred).ShapeDescriptors.Single().Zone.Equals(
                    new SDPrecisePosition(expectedMidpoint, new(0, 1), .5f, preferred.Position, .1f)) &&
                Read(5, alternate).Zones.Single() == (new SDInvertedCircle(new(100, 103), 1), deadline) &&
                Read(0, main).Zones.Count == 0, "Configured R2 takes east; other party members stack and boss target is exempt.");
            preferred.StatusExtras.Clear();
            east.Tether = new(tether, alternate.InstanceID);
            check(Read(5, alternate).Zones.Single() == (new SDInvertedCircle(new(106, 100), 1), deadline) &&
                Read(3, support).Zones.Single().Zone.Center == new Vector2(100, 103),
                "Fallback picks the eligible damage dealer, not the healer with a lower instance ID.");
            uint color = 0;
            port.DrawArenaForeground(0, main);
            check(port.CalcPriority(0, main, 5, alternate, ref color) == PlayerPriority.Danger &&
                host.Arena.Lines.Contains((east.Position, alternate.Position, Colors.Danger)) &&
                host.Arena.Circles.Contains((alternate.Position, 3, Colors.Danger)),
                "The observed tether gets original danger priority and a radius-three overlay descriptor.");
            var fresh = new P1Mesohigh(host);
            var freshHints = new AIHints();
            fresh.AddAIHints(1, westTank, PartyRolesConfig.Assignment.OT, freshHints);
            check(freshHints.Zones.Single().Activation == default, "New component must not carry the previous activation.");
        }
        finally { assigned[7] = PartyRolesConfig.Assignment.Unassigned; }
    }
}
