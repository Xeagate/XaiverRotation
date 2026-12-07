using System.Numerics;
using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

internal static class FrictionReplay
{
    internal static void Run(Action<bool, string> check)
    {
        var start = DateTime.UnixEpoch.AddMinutes(6);
        var host = new BossModule(new ReplayClock { Now = start });
        var garuda = new Actor((uint)OID.Garuda, new(100, 100));
        var target = new Actor(0, new(103, 101)) { InstanceID = 600 };
        var other = new Actor(0, new(102, 99)) { InstanceID = 601 };
        host.WorldState.Actors.ByInstance.Add(target.InstanceID, target);
        var port = new P1Friction(host);
        var cast = new ActorCastInfo(new((uint)AID.Friction), start.AddSeconds(2), TargetID: target.InstanceID);
        AIHints Read(int slot, Actor actor)
        {
            var hints = new AIHints();
            port.AddAIHints(slot, actor, PartyRolesConfig.Assignment.Unassigned, hints);
            return hints;
        }
        port.OnCastStarted(garuda, cast with { Action = new((uint)AID.Gigastorm) });
        port.OnCastStarted(garuda, cast with { TargetID = 999 });
        check(port.Stacks.Count == 0, "Other action or a missing target cannot produce a Friction stack.");
        port.OnCastStarted(garuda, cast);
        check((uint)AID.Friction == 11080 && port.StackInputs == (5f, 0f, 8, int.MaxValue) &&
              port.Stacks.Single().Target == target && Read(0, target).Zones.Count == 0,
            "Original base captures the cast target, but positioning needs an observed shield.");

        var bubble = new Actor((uint)OID.SpinyShield, new(112, 100));
        host.ObserveEnemy(bubble);
        var world = new Vector2(106, 100);
        var marked = Read(0, target);
        var unmarked = Read(1, other);
        check(marked.Zones.SequenceEqual([
                  (new SDInvertedCircle(world, 5f), DateTime.MaxValue),
                  (new SDInvertedCircle(world, 2f), cast.FinishAt)]) &&
              marked.BaseStackHintCalls.Count == 0 &&
              unmarked.Zones.SequenceEqual([(new SDInvertedCircle(world, 5f), DateTime.MaxValue)]) &&
              unmarked.BaseStackHintCalls.Single() == (1, other, 1),
            "The marked player gets the tight deadline; another party member reaches the original base hint handoff.");

        port.OnCastFinished(garuda, cast with { TargetID = other.InstanceID });
        check(port.Stacks.Count == 1 && port.NumFinishedStacks == 0, "An unrelated finish cannot remove the pending stack.");
        port.OnCastFinished(garuda, cast);
        check(port.Stacks.Count == 0 && port.NumFinishedStacks == 1 &&
              Read(0, target).Zones.SequenceEqual([(new SDInvertedCircle(world, 5f), DateTime.MaxValue)]),
            "Matching finish clears only the deadline-bound target hint; the visible shield still supplies its general hint.");
        host.ForgetEnemy(bubble);
        check(Read(0, target).Zones.Count == 0 && new P1Friction(host).Stacks.Count == 0,
            "Removing the shield and recreating the mechanic clear all replay hints/state.");
    }
}
