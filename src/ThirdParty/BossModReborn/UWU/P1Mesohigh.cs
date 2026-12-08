// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Unchanged Mesohigh and P1Mesohigh excerpts from BossMod/Modules/Stormblood/Ultimate/UWU/P1Mesohigh.cs.
namespace BossMod.Stormblood.Ultimate.UWU;

// mesohigh: tethers from garuda/sisters that explode on the tethered player; tether can be intercepted
abstract class Mesohigh(BossModule module) : Components.CastCounter(module, (uint)AID.Mesohigh)
{
    protected readonly List<Actor> Sisters = module.Enemies((uint)OID.GarudaSister);
    protected DateTime Activation;
    private const float Radius = 3f;

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.Mesohigh && Activation == default)
        {
            Activation = WorldState.FutureTime(5.1d);
        }
    }

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var count = Sisters.Count;
        for (var i = 0; i < count; ++i)
        {
            DrawTether(Sisters[i]);
        }
        DrawTether(Module.PrimaryActor);
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
    {
        var count = Sisters.Count;
        for (var i = 0; i < count; ++i)
        {
            if (Sisters[i].Tether.Target == player.InstanceID)
            {
                return PlayerPriority.Danger;
            }
        }
        return PlayerPriority.Normal;
    }

    private void DrawTether(Actor source)
    {
        if (source.Tether.ID == (uint)TetherID.Mesohigh && WorldState.Actors.Find(source.Tether.Target) is { } target)
        {
            Arena.AddLine(source.Position, target.Position, Colors.Danger);
            Arena.AddCircleUnfilled(target.Position, Radius, Colors.Danger);
        }
    }

    protected static int ThermalLowStacks(Actor a) => a.FindStatus((uint)SID.ThermalLow)?.Extra ?? 0;
}

// P1 adds 2: thermal low 2 tank takes west sister, configured thermal low 1 role takes east sister; everyone else stacks south of garuda
sealed class P1Mesohigh(BossModule module) : Mesohigh(module)
{
    private readonly UWUConfig _config = Service.Config.Get<UWUConfig>();
    private readonly PartyRolesConfig _roles = Service.Config.Get<PartyRolesConfig>();

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Sisters.Count != 2)
        {
            return;
        }

        Actor? desiredSource = null;
        if (actor.Role == Role.Tank && ThermalLowStacks(actor) == 2)
        {
            desiredSource = Sisters[0].PosRot.X < Sisters[1].PosRot.X ? Sisters[0] : Sisters[1];
        }
        else if (actor == DpsInterceptor())
        {
            desiredSource = Sisters[0].PosRot.X > Sisters[1].PosRot.X ? Sisters[0] : Sisters[1];
        }

        if (desiredSource != null)
        {
            var curTarget = WorldState.Actors.Find(desiredSource.Tether.Target);
            if (curTarget == actor)
            {
                var dest = new WPos(desiredSource.PosRot.X > 100f ? 106f : 94f, 100f);
                hints.AddForbiddenZone(new SDInvertedCircle(dest, 1f), Activation);
            }
            else if (curTarget != null)
            {
                var intercept = WPos.Lerp(desiredSource.Position, curTarget.Position, 0.5f);
                hints.AddForbiddenZone(new SDPrecisePosition(intercept, new(0f, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f));
            }
        }
        else if (Module.PrimaryActor.TargetID != actor.InstanceID)
        {
            hints.AddForbiddenZone(new SDInvertedCircle(new(100f, 103f), 1f), Activation);
        }
    }

    private Actor? DpsInterceptor()
    {
        var assignments = _roles.AssignmentsPerSlot(WorldState.Party);
        for (var i = 0; i < assignments.Length; ++i)
        {
            if (assignments[i] == _config.P1MesohighEast && Raid[i] is { } preferred && ThermalLowStacks(preferred) == 1)
            {
                return preferred;
            }
        }

        Actor? res = null;
        var party = Raid.WithoutSlot();
        var len = party.Length;
        for (var i = 0; i < len; ++i)
        {
            var p = party[i];
            if (p.Class.IsDD() && ThermalLowStacks(p) == 1 && (res == null || p.InstanceID < res.InstanceID))
            {
                res = p;
            }
        }
        return res;
    }
}
