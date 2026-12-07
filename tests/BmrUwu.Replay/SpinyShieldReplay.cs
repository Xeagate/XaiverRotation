using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

internal static class SpinyShieldReplay
{
    internal static void Run(Action<bool, string> check)
    {
        var start = DateTime.UnixEpoch.AddMinutes(5);
        var clock = new ReplayClock { Now = start };
        var host = new BossModule(clock);
        var tank = new Actor(0, new(103, 100)) { InstanceID = 71, Role = Role.Tank };
        var first = new Actor(0, new(95, 100)) { InstanceID = 72, Role = Role.Healer };
        var second = new Actor(0, new(97, 100)) { InstanceID = 73, Role = Role.Melee };
        var third = new Actor(0, new(98, 100)) { InstanceID = 74, Role = Role.Melee };
        var plume = new Actor((uint)OID.SpinyPlume, new(103, 100));
        var shield = new Actor((uint)OID.SpinyShield, new(105, 100));
        host.Raid.Slots = [(6, first), (7, tank), (2, second), (0, third)];
        var config = Service.Config.Mistral;
        config.P1Friction.Assignments.AddRange([(6, 0), (2, 1), (0, 2), (7, -1)]);
        config.P1FastAwaken = true;
        try
        {
            var original = new P1SpinyShield(host) { Deadline = start.AddSeconds(23) };
            void Cast(AID id) => original.OnEventCast(plume, new(new((uint)id)));
            AIHints AI(int n, Actor a)
            {
                var hints = new AIHints();
                original.AddAIHints(n, a, PartyRolesConfig.Assignment.Unassigned, hints);
                return hints;
            }
            TextHints Text(int n, Actor a)
            {
                var hints = new TextHints();
                original.AddHints(n, a, hints);
                return hints;
            }

            tank.StatusExtras[(uint)SID.ThermalLow] = 2;
            Cast(AID.WickedWheel);
            check(AI(7, tank).ShapeDescriptors.Count == 0, "Unrelated effect must not begin the shield mechanic.");
            Cast(AID.Gigastorm);
            check(original.Forbidden.Raw == (1u << 7) &&
                AI(7, tank).ShapeDescriptors.Single().Zone.Equals(new SDCircle(plume.Position, 6)) &&
                Text(7, tank).Items.SequenceEqual(["GTFO from bubble!"]),
                "Gigastorm records its provisional circle and excludes the only Thermal Low slot.");
            original.OnActorCreated(shield);
            check(AI(6, first).Zones.Single() == (new SDInvertedCircle(shield.Position, 6), original.Deadline) &&
                Text(6, first).Items.SequenceEqual(["Go to bubble!"]), "The observed shield supersedes the provisional position.");
            original.DrawArenaBackground(7, tank);
            original.DrawArenaForeground(6, first);
            check(host.Arena.FilledZones.Single() == (shield.Position, 6f, Colors.AOE) &&
                host.Arena.CustomOutlines.Single() == (shield.Position, 6f, Colors.Danger, 2f),
                "The drawing descriptions differ for inside/outside assignments.");

            original.Update();
            check(original.Forbidden[7], "Do not admit the first cleanser until the other observed slots are safe.");
            foreach (var a in new[] { first, second, third }) a.Statuses.Add((uint)SID.ThermalHigh);
            original.Update();
            check(original.Forbidden.Raw == 0, "Thermal High on all other slots opens the first cleanse.");

            Cast(AID.SuperCyclone2);
            check(original.Forbidden.Raw == 0x45u, "First SuperCyclone2 excludes all resolved slots, not the unassigned tank.");
            var status = new ActorStatus((uint)SID.ThermalLow, 2);
            original.OnStatusGain(first, ref status);
            check(original.Forbidden[6], "An unsolicited two-stack event before Friction does not admit the first configured slot.");
            Cast(AID.Friction);
            original.OnStatusGain(first, ref status);
            check(original.Forbidden.Raw == 0x05u, "After Friction, the first configured slot can enter.");
            Cast(AID.SuperCyclone2);
            clock.Now = start.AddSeconds(1.999);
            original.Update();
            check(original.Forbidden[2], "Second configured slot remains excluded before two seconds.");
            clock.Now = start.AddSeconds(2);
            original.Update();
            check(!original.Forbidden[2] && original.Forbidden[0], "Only the second configured slot opens at the boundary.");
            Cast(AID.SuperCyclone2);
            clock.Now = start.AddSeconds(4);
            original.Update();
            check(!original.Forbidden[0], "Fast Awaken admits the third configured slot after its two-second delay.");

            for (int i = 0; i < 4; ++i) Cast(AID.SuperCyclone1);
            check(original.Forbidden.Raw == 0, "Four first-strength cleanses don't trigger the all-out state.");
            Cast(AID.SuperCyclone1);
            check(original.Forbidden.Raw == 0xffu, "The fifth first-strength cleanse marks the full original mask.");
            shield.EventState = 7;
            original.Update();
            check(AI(6, first).ShapeDescriptors.Count == 0 && Text(6, first).Items.Count == 0 &&
                new P1SpinyShield(host).Forbidden.Raw == 0, "Inactive shield and fresh instances emit no stale hints.");
        }
        finally
        {
            config.P1Friction.Assignments.Clear();
            config.P1FastAwaken = false;
        }
    }
}
