// BossModReborn 7.5.8.15 (30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f); BSD-3-Clause, see LICENSE.
// Unchanged class from BossMod/Modules/Stormblood/Ultimate/UWU/P1Plumes.cs.
namespace BossMod.Stormblood.Ultimate.UWU;

// in at least 1 pull, bubble lasts 23 seconds
// thermal low stacks are cleansed by stepping into the bubble; the configured order decides who cleanses when
// TODO: rewrite to use status gain/lose event, we can occasionally cleanse too early here
sealed class P1SpinyShield : BossComponent
{
    public BitMask Forbidden;
    public DateTime Deadline = DateTime.MaxValue;

    private int _numFrictions;
    private int _numStorm1s;
    private int _numStorm2s;
    private WPos? _pending;
    private Actor? _bubble;
    private DateTime _nextCleanse;
    private int _nextCleanseSlot = -1;
    private readonly int[] _cleanseOrder = [-1, -1, -1];
    private readonly UWUConfig _config = Service.Config.Get<UWUConfig>();

    private const float Radius = 6f;

    public P1SpinyShield(BossModule module) : base(module)
    {
        var assignments = _config.P1Friction.Resolve(Raid);
        var count = assignments.Count;
        for (var i = 0; i < count; ++i)
        {
            var (slot, group) = assignments[i];
            if (group >= 0)
            {
                _cleanseOrder[group] = slot;
            }
        }
    }

    private WPos? Bubble => _bubble?.Position ?? _pending;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        if (Bubble is { } e && !Forbidden[pcSlot])
        {
            Arena.AddCircleUnfilled(e, Radius, pc.Position.InCircle(e, Radius) ? Colors.Safe : Colors.Danger, 2f);
        }
    }

    public override void DrawArenaBackground(int pcSlot, Actor pc)
    {
        if (Bubble is { } e && Forbidden[pcSlot])
        {
            Arena.ZoneCircle(e, Radius, Colors.AOE);
        }
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (Bubble is not { } e)
        {
            return;
        }

        var forbidden = Forbidden[slot];
        if (forbidden == actor.Position.InCircle(e, Radius))
        {
            hints.Add(forbidden ? "GTFO from bubble!" : "Go to bubble!");
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Bubble is not { } e)
        {
            return;
        }

        if (Forbidden[slot])
        {
            hints.AddForbiddenZone(new SDCircle(e, Radius));
        }
        else
        {
            hints.AddForbiddenZone(new SDInvertedCircle(e, Radius), Deadline);
        }
    }

    public override void OnEventCast(Actor caster, ActorCastEvent spell)
    {
        switch (spell.Action.ID)
        {
            case (uint)AID.Gigastorm:
                // gigastorm = spiny plume spawn; everyone with thermal low (probably OT) should stay out
                _pending = caster.Position;
                Forbidden = default;
                var party = Raid.WithSlot();
                var len = party.Length;
                for (var i = 0; i < len; ++i)
                {
                    ref readonly var p = ref party[i];
                    if (p.Item2.FindStatus((uint)SID.ThermalLow, DateTime.MaxValue) != null)
                    {
                        Forbidden.Set(p.Item1);
                    }
                }
                break;
            case (uint)AID.SuperCyclone2:
                ++_numStorm2s;
                if (_numStorm2s == 1)
                {
                    // first cyclone2 cast: predetermined soakers should move back out of the bubble
                    for (var i = 0; i < 3; ++i)
                    {
                        if (_cleanseOrder[i] >= 0)
                        {
                            Forbidden.Set(_cleanseOrder[i]);
                        }
                    }
                }
                else if (_numStorm2s < 3 || _config.P1FastAwaken)
                {
                    _nextCleanse = WorldState.FutureTime(2d);
                    var ix = _numStorm2s - 1;
                    _nextCleanseSlot = ix < 3 ? _cleanseOrder[ix] : -1;
                }
                break;
            case (uint)AID.SuperCyclone1:
                // immediate party cleanse is triggered after friction 1, at this point everyone should step out to keep their next stack
                if (++_numStorm1s == 5)
                {
                    Forbidden = new(0xFF);
                }
                break;
            case (uint)AID.Friction:
                ++_numFrictions;
                break;
        }
    }

    public override void OnStatusGain(Actor actor, ref ActorStatus status)
    {
        // don't do anything for status gain triggered on OT when component activates
        if (_numFrictions == 0)
        {
            return;
        }

        // friction 2: first cleanse pops as soon as they gain the status; the other two pop on a fixed delay
        if (status.ID == (uint)SID.ThermalLow && status.Extra == 2 && _cleanseOrder[0] >= 0 && Raid.FindSlot(actor.InstanceID) == _cleanseOrder[0])
        {
            Forbidden.Clear(_cleanseOrder[0]);
        }
    }

    public override void OnActorCreated(Actor actor)
    {
        if (actor.OID == (uint)OID.SpinyShield)
        {
            _bubble = actor;
            _pending = null;
        }
    }

    public override void Update()
    {
        if (_bubble?.EventState == 7)
        {
            _bubble = null;
        }

        // first target cleanses as soon as whole party is safe
        if (_numFrictions == 0 && Forbidden.NumSetBits() == 1 && AllAllowedHaveThermalHigh())
        {
            Forbidden.Reset();
        }

        if (_nextCleanse != default && WorldState.CurrentTime >= _nextCleanse)
        {
            if (_nextCleanseSlot >= 0)
            {
                Forbidden.Clear(_nextCleanseSlot);
            }
            _nextCleanse = default;
            _nextCleanseSlot = -1;
        }
    }

    private bool AllAllowedHaveThermalHigh()
    {
        var party = Raid.WithSlot();
        var len = party.Length;
        for (var i = 0; i < len; ++i)
        {
            ref readonly var p = ref party[i];
            if (!Forbidden[p.Item1] && p.Item2.FindStatus((uint)SID.ThermalHigh) == null)
            {
                return false;
            }
        }
        return true;
    }
}
