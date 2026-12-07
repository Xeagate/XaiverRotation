namespace BossMod.Stormblood.Ultimate.UWU;

// P1 opener: icon target hides behind the off-tank east of garuda, everyone else avoids the east half
// TODO: verify width
sealed class P1MistralSongBoss(BossModule module) : Components.GenericWildCharge(module, 5f, (uint)AID.MistralSongBoss, 40f)
{
    public override void OnEventIcon(Actor actor, uint iconID, ulong targetID)
    {
        if (iconID == (uint)IconID.MistralSong)
        {
            Source = Module.PrimaryActor;
            Activation = WorldState.FutureTime(5.2d);
            var party = Raid.WithSlot(true, true, true);
            var len = party.Length;
            for (var i = 0; i < len; ++i)
            {
                var (slot, p) = party[i];
                PlayerRoles[slot] = p == actor ? PlayerRole.TargetNotFirst : p.Role == Role.Tank && Module.PrimaryActor.TargetID != p.InstanceID ? PlayerRole.Share : PlayerRole.Avoid;
            }
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (Source == null)
        {
            return;
        }

        switch (PlayerRoles[slot])
        {
            case PlayerRole.TargetNotFirst:
                hints.AddForbiddenZone(new SDPrecisePosition(new(107.2f, 100f), new(0f, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f), Activation);
                break;
            case PlayerRole.Share:
                hints.AddForbiddenZone(new SDPrecisePosition(new(106.2f, 100f), new(0f, 1f), Arena.Bounds.MapResolution, actor.Position, 0.1f), Activation);
                break;
            case PlayerRole.Avoid:
                hints.AddForbiddenZone(new SDRect(Source.Position, new WDir(1f, default), 100f, default, 50f), Activation);
                break;
        }
    }
}
