namespace BossMod.Stormblood.Ultimate.UWU;

// each sister charges at the closest player; tanks intercept, everyone else keeps away from the sisters
sealed class P1MistralSongAdds : Components.CastCounter
{
    public bool EnableHints;
    private readonly DateTime _activation;
    private readonly List<Actor> _sisters;
    private readonly List<Actor> _targets = [];
    private readonly UWUConfig _config = Service.Config.Get<UWUConfig>();

    public P1MistralSongAdds(BossModule module) : base(module, (uint)AID.MistralSongAdds)
    {
        _activation = WorldState.FutureTime(6.9d);
        _sisters = [.. module.Enemies((uint)OID.GarudaSister)];
        _sisters.Sort(static (a, b) => a.InstanceID.CompareTo(b.InstanceID));
    }

    public override void AddHints(int slot, Actor actor, TextHints hints)
    {
        if (_targets.Count == 0 || !EnableHints)
        {
            return;
        }

        var party = Raid.WithoutSlot();
        var count = _sisters.Count;
        for (var i = 0; i < count; ++i)
        {
            if (party.ClosestTo(_sisters[i].Position) is { } target)
            {
                if (target == actor && actor.Role != Role.Tank)
                {
                    hints.Add("GTFO from add!");
                }
                else if (target.Role != Role.Tank && actor.Role == Role.Tank)
                {
                    hints.Add("Intercept add!");
                }
            }
        }
    }

    public override PlayerPriority CalcPriority(int pcSlot, Actor pc, int playerSlot, Actor player, ref uint customColor)
        => _targets.Contains(player) ? PlayerPriority.Interesting : PlayerPriority.Irrelevant;

    public override void DrawArenaForeground(int pcSlot, Actor pc)
    {
        var party = Raid.WithoutSlot();
        var count = _sisters.Count;
        for (var i = 0; i < count; ++i)
        {
            var sister = _sisters[i];
            Arena.Actor(sister, Colors.Object, true);
            if (party.ClosestTo(sister.Position) is { } target)
            {
                Arena.AddLine(sister.Position, target.Position, Colors.Danger);
            }
        }

        if (_config.P1MistralSongFixedLocation && pc.Role != Role.Tank)
        {
            var loc = new WPos(107f, 107f);
            Arena.AddCircleUnfilled(loc, 2f, pc.Position.InCircle(loc, 2f) ? Colors.Safe : Colors.Danger);
        }
    }

    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.MistralSong)
        {
            _targets.Add(actor);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        var count = _sisters.Count;
        if (assignment is PartyRolesConfig.Assignment.MT or PartyRolesConfig.Assignment.OT)
        {
            if (count == 2 && EnableHints)
            {
                var mtIndex = ClockwiseFromNorth(_sisters[0]) <= ClockwiseFromNorth(_sisters[1]) ? 0 : 1;
                var mine = _sisters[assignment == PartyRolesConfig.Assignment.MT ? mtIndex : 1 - mtIndex];
                var toCenter = Arena.Center - mine.Position;
                hints.AddForbiddenZone(new SDInvertedRect(mine.Position, toCenter.Normalized(), Math.Min(6f, toCenter.Length()), default, 2f), _activation);
            }
        }
        else if (_config.P1MistralSong2 == UWUConfig.MistralSong2Strategy.NA)
        {
            hints.AddForbiddenZone(new SDInvertedCircle(new(107f, 107f), 1.5f), _activation);
        }
        else
        {
            for (var i = 0; i < count; ++i)
            {
                hints.AddForbiddenZone(new SDCircle(_sisters[i].Position, 19.5f), _activation);
            }
        }

        BitMask tanks = default;
        var party = Raid.WithSlot();
        for (var i = 0; i < count; ++i)
        {
            var closest = ClosestSlot(party, _sisters[i].Position);
            if (closest >= 0)
            {
                tanks.Set(closest);
            }
        }

        hints.AddPredictedDamage(tanks, _activation, AIHints.PredictedDamageType.Tankbuster);
        hints.AddPredictedDamage(new BitMask(0xFFu & ~tanks.Raw), _activation, AIHints.PredictedDamageType.Raidwide);
    }

    private float ClockwiseFromNorth(Actor sister)
    {
        var deg = 190f - (sister.Position - Arena.Center).ToAngle().Deg;
        deg %= 360f;
        return deg < 0f ? deg + 360f : deg;
    }

    private static int ClosestSlot((int, Actor)[] party, WPos origin)
    {
        var res = -1;
        var minDistSq = float.MaxValue;
        var len = party.Length;
        for (var i = 0; i < len; ++i)
        {
            ref readonly var p = ref party[i];
            var distSq = (p.Item2.Position - origin).LengthSq();
            if (distSq < minDistSq)
            {
                minDistSq = distSq;
                res = p.Item1;
            }
        }
        return res;
    }
}
