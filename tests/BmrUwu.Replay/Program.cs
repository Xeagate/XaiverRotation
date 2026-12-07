using System.Numerics;
using BossMod;
using BossMod.Stormblood.Ultimate.UWU;

static void Check(bool ok, string context)
{
    if (!ok) throw new InvalidOperationException(context);
}

var start = DateTime.UnixEpoch.AddMinutes(1);
var clock = new ReplayClock { Now = start };
var host = new BossModule(clock);
var garuda = new Actor((uint)OID.Garuda, new Vector2(100, 100));
var sister = new Actor((uint)OID.GarudaSister, new Vector2(108, 105));
var helper = new Actor(0, Vector2.Zero);
var p1 = new P1WickedWheel(host);
var wheel = new ActionID((uint)AID.WickedWheel);
var sisterWheel = new ActionID((uint)AID.WickedWheelSister);

p1.OnCastStarted(garuda, new(wheel, start.AddSeconds(3)));
p1.OnCastStarted(sister, new(sisterWheel, start.AddSeconds(3.5)));
var aoes = p1.ActiveAOEs(0, garuda).ToArray();
Check(aoes.Length == 2 && aoes[0] == new AOEInstance(new AOEShapeCircle(8.7f), garuda.Position, 0, start.AddSeconds(3)) &&
      aoes[1] == new AOEInstance(new AOEShapeCircle(8.36f), sister.Position, 0, start.AddSeconds(3.5)),
    "The unchanged upstream component must preserve distinct boss/sister AOEs.");
clock.Now = start.AddSeconds(3);
garuda.Statuses.Add((uint)SID.Woken);
p1.OnEventCast(garuda, new(wheel));
aoes = p1.ActiveAOEs(0, garuda).ToArray();
Check(p1.NumCasts == 1 && aoes.Length == 2 &&
      aoes.Single(a => a.Origin == garuda.Position) ==
      new AOEInstance(new AOEShapeDonut(7, 20), garuda.Position, 0, clock.Now.AddSeconds(2.1f)),
    "Awakened Wheel schedules the original donut without removing the sister's AOE.");
p1.OnEventCast(helper, new(new ActionID((uint)AID.WickedTornado)));
Check(p1.ActiveAOEs(0, garuda).Length == 1 && p1.NumCasts == 2, "Helper effect clears only the donut.");
p1.OnEventCast(sister, new(sisterWheel));
Check(p1.ActiveAOEs(0, garuda).IsEmpty && p1.NumCasts == 3, "Sister resolve clears only its source.");

var newPull = new P1WickedWheel(host);
garuda.Statuses.Clear();
newPull.OnCastStarted(garuda, new(wheel, clock.Now.AddSeconds(3)));
newPull.OnEventCast(garuda, new(wheel));
Check(newPull.ActiveAOEs(0, garuda).IsEmpty && newPull.NumCasts == 1,
    "A fresh component does not carry state or schedule a donut without Woken.");
var p4 = new P4WickedWheel(host);
p4.OnActorPlayActionTimelineEvent(garuda, 0x1E43);
p4.OnCastStarted(garuda, new(wheel, clock.Now.AddSeconds(3)));
Check(p4.ActiveAOEs(0, garuda)[0] == new AOEInstance(new AOEShapeCircle(20), garuda.Position, 0, clock.Now.AddSeconds(3)),
    "The later phase retains its predicted combined shape and uses the observed cast deadline.");
var p5 = new P5WickedWheel(host);
p5.OnCastStarted(garuda, new(wheel, clock.Now.AddSeconds(3)));
var hints = new AIHints();
p5.AddAIHints(0, garuda, PartyRolesConfig.Assignment.Unassigned, hints);
Check(hints.Zones.SequenceEqual(new[] { (new SDInvertedCircle(garuda.Position, 10), clock.Now.AddSeconds(3)) }),
    "The P5 component emits the original stay-close constraint as an offline hint.");
Console.WriteLine("PASS: unchanged BMR UWU Wicked Wheel, awakening, sister, and later phase replay.");
