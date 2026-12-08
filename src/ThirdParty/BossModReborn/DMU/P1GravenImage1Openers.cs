namespace BossMod.Dawntrail.Ultimate.DMU;

sealed class PulseWave(BossModule module) : Components.GenericKnockback(module, (uint)AID.PulseWave)
{
    public bool active = false;
    public DateTime activation;
    public const float KnockbackDistance = 13.0f;
    public BitMask affectedPlayers;
    public Actor? tetherSource = null;
    private readonly DMUConfig dmuConfig = Service.Config.Get<DMUConfig>();

    public override void OnTethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.GravenImageTether && Raid.FindSlot(tether.Target) is var slot && slot >= 0)
        {
            tetherSource = source;
            affectedPlayers[slot] = true;
            activation = WorldState.FutureTime(5.1f);
            active = true;
        }
    }

    public override void OnUntethered(Actor source, in ActorTetherInfo tether)
    {
        if (tether.ID == (uint)TetherID.GravenImageTether && Raid.FindSlot(tether.Target) is var slot && slot >= 0)
        {
            affectedPlayers[slot] = false;
            NumCasts++;

            if (NumCasts == 4)
            {
                active = false;
            }
        }
    }

    public override ReadOnlySpan<Knockback> ActiveKnockbacks(int slot, Actor actor)
    {
        if (affectedPlayers[slot] && tetherSource != null)
        {
            return new Knockback[1] { new(tetherSource.Position, KnockbackDistance, activation, ignoreImmunes: true) };
        }

        return [];
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!active)
        {
            return;
        }

        var spot = P1GravenImage1Data.PulseWavePrePositions.GetValueOrDefault(actor.Role);
        if (spot == default)
        {
            return;
        }

        // Case: Non-tethered players
        if (!affectedPlayers[slot])
        {
            hints.GoalZones.Add(AIHints.GoalProximity(spot.normal, PositionAIRadius.PRECISE, PositionWeights.PRE_POSITION));
        }

        // Case: Tethered players
        if (affectedPlayers[slot])
        {
            hints.GoalZones.Add(AIHints.GoalProximity(spot.tethered, PositionAIRadius.PRECISE, PositionWeights.PRE_POSITION));
        }
    }
}

// Custom version specially for GravenImage1 to make the player avoid going to the incorrect side as the pathfinder will override everything when the cast
// has <1.0f left, so this is needed to ensure the player move to their side only (left/right depending on the role)
sealed class BlizzardIIIBlowoutGravenImage1(BossModule module) : BlizzardIIIBlowout(module)
{
    public bool? supportNorth = null;
    public bool? dpsNorth = null;
    private DateTime activation;

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        base.OnCastStarted(caster, spell);

        if (spell.Action.ID is (uint)AID.BlizzardIIIBlowout or (uint)AID.BlizzardIIIBlowout1)
        {
            supportNorth = !Casters.Exists(c => c.Check(new WPos(89.000f, 89.000f)));
            dpsNorth = !Casters.Exists(c => c.Check(new WPos(111.000f, 89.000f)));
            activation = Module.CastFinishAt(spell);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!Risky || activation == default)
        {
            return;
        }

        base.AddAIHints(slot, actor, assignment, hints);

        // Case: support players will avoid right side completely
        if (actor.Role is Role.Tank or Role.Healer)
        {
            hints.AddForbiddenZone(new SDCone(new WPos(100.0f, 100.0f), 100.0f, Angle.AnglesCardinals[2].ToDirection().OrthoR().ToAngle(), 90.0f.Degrees()),
                activation);
        }

        // Case: damage dealers will avoid left side completely
        if (actor.Role is Role.Melee or Role.Ranged)
        {
            hints.AddForbiddenZone(new SDCone(new WPos(100.0f, 100.0f), 100.0f, Angle.AnglesCardinals[2].ToDirection().OrthoL().ToAngle(), 90.0f.Degrees()),
                activation);
        }
    }
}
