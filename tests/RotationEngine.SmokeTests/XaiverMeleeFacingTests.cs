using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Xaiver.Dalamud;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMeleeFacingTests
{
    private sealed record Actor(ulong GameObjectId, Vector3 Position, ReplayStatus[] StatusList) : IPlayerCharacter
    {
        public uint CurrentHp => 100;
    }

    private sealed record Npc(ulong GameObjectId, uint BaseId, ReplayStatus[] StatusList) : IBattleNpc
    {
        public uint NameId => 1;
        public Vector3 Position => Vector3.Zero;
        public float Rotation => 0;
        public float HitboxRadius => 1;
    }

    private static ReplayStatus Status(uint id, float remaining) => new(id, 0, remaining);

    internal static void Run()
    {
        var saved = Plugin.DataManager.Npcs;
        try
        {
            Plugin.DataManager.Npcs = [new(1, false), new(2, true)];
            var player = new Actor(101, new Vector3(0, 0, 4), []);
            var target = new Npc(201, 1, []);
            var liveZero = target with { StatusList = [Status(3808, 0)] };
            (string, Actor, Npc, XaiverEnemyArc)[] cases =
            [
                ("first directional", player, target, XaiverEnemyArc.Front),
                ("permanent 3808", player, liveZero, XaiverEnemyArc.Any),
                ("positive 3808", player, target with { StatusList = [Status(3808, 9)] }, XaiverEnemyArc.Any),
                ("negative 3808", player, target with { StatusList = [Status(3808, -1)] }, XaiverEnemyArc.Front),
                ("NaN 3808", player, target with { StatusList = [Status(3808, float.NaN)] }, XaiverEnemyArc.Unknown),
                ("infinity 3808", player, target with { StatusList = [Status(3808, float.PositiveInfinity)] }, XaiverEnemyArc.Unknown),
                ("negative infinity 3808", player, target with { StatusList = [Status(3808, float.NegativeInfinity)] }, XaiverEnemyArc.Unknown),
                ("definite beats uncertain", player, target with { StatusList = [Status(3808, float.NaN), Status(3808, 0)] }, XaiverEnemyArc.Any),
                ("different status zero", player, target with { StatusList = [Status(9999, 0)] }, XaiverEnemyArc.Front),
                ("player TRUE NORTH zero", player with { StatusList = [Status(1250, 0)] }, target, XaiverEnemyArc.Front),
                ("player TRUE NORTH active", player with { StatusList = [Status(1250, 4)] }, target, XaiverEnemyArc.Any),
                ("player 3808 zero is not enemy status", player with { StatusList = [Status(3808, 0)] }, target, XaiverEnemyArc.Front),
                ("enemy 1250 zero", player, target with { StatusList = [Status(1250, 0)] }, XaiverEnemyArc.Front),
                ("static omni", player, target with { BaseId = 2 }, XaiverEnemyArc.Any),
                ("unknown first sheet row", player, target with { BaseId = 3 }, XaiverEnemyArc.Unknown),
                ("zero observed again", player, liveZero, XaiverEnemyArc.Any),
                ("same actor row removed", player, target, XaiverEnemyArc.Front),
                ("reacquire permanent", player, liveZero, XaiverEnemyArc.Any),
                ("switch directional target", player, target with { GameObjectId = 202 }, XaiverEnemyArc.Front),
                ("switch unknown target", player, target with { GameObjectId = 203, BaseId = 3 }, XaiverEnemyArc.Unknown),
            ];
            // Actual live facing adapter, actual shared eligibility policy, representative positional action per job.
            string[] actions = ["Snap Punch", "Wheeling Thrust", "Aeolian Edge", "Kasha", "Gibbet", "Hunter's Coil", "Trick Attack"];
            foreach (var (name, actor, npc, expected) in cases)
            {
                var arc = XaiverMeleeFacing.Read(actor, npc);
                if (arc != expected) throw new Exception($"{name}: expected {expected}, got {arc}");
                foreach (var action in actions)
                {
                    var need = XaiverPositional.ForAction(action);
                    if (need == XaiverPositionalNeed.None) throw new Exception($"Missing tested action {action}");
                    var wrong = XaiverPositional.NeedsTrueNorth(arc, need);
                    if (wrong != (expected == XaiverEnemyArc.Front)) throw new Exception($"{name}/{action}: eligibility");
                    if ((wrong && XaiverPositional.MayUseTrueNorthInWindow(0, 1.1f, false, 0)) != wrong ||
                        (wrong && XaiverPositional.MayUseTrueNorthInWindow(0, 1.9f, false, 0, beforeAbility: true)) != wrong ||
                        (wrong && XaiverPositional.MayUseTrueNorthInWindow(0, .1f, false, 0)) ||
                        XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, wrong, false, true) != wrong ||
                        XaiverBossModPositionalPolicy.UseTrueNorthFallback(false, wrong, false, true) ||
                        XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, wrong, true, true) ||
                        XaiverBossModPositionalPolicy.UseTrueNorthFallback(true, wrong, false, false))
                        throw new Exception($"{name}/{action}: weave/fallback gate");
                }
            }
        }
        finally { Plugin.DataManager.Npcs = saved; }
        Console.WriteLine("PASS: native-facing adapter 3808 permanent/uncertain/expired, six melee jobs + Ninja early, per-target fresh observation, normal weave/fallback gates.");
    }
}
