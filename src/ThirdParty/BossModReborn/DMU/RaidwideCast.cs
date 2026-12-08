namespace BossMod.Components;

// generic unavoidable raidwide, started and finished by a single cast
internal abstract class RaidwideCast(BossModule module, uint aid, string hint = "Raidwide", int? arenaProjectionLayer = null, bool? restrictToArenaProjectionLayer = true) : CastHint(module, aid, hint)
{
    public int? ArenaProjectionLayer = arenaProjectionLayer;
    public bool? RestrictToArenaProjectionLayer = restrictToArenaProjectionLayer;

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (ArenaProjectionLayerParticipantApplies(actor, ArenaProjectionLayer, RestrictToArenaProjectionLayer))
        {
            base.AddGlobalHints(actor, hints);
        }
    }

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints)
    {
        if (!ArenaProjectionLayerApplies(actor, ArenaProjectionLayer, RestrictToArenaProjectionLayer))
            return;

        var affected = AffectedPlayers();
        var count = Casters.Count;
        for (var i = 0; i < count; ++i)
        {
            if (affected != default)
            {
                hints.AddPredictedDamage(affected, Module.CastFinishAt(Casters[i].CastInfo));
            }
        }
    }

    protected BitMask AffectedPlayers()
    {
        BitMask affected = default;
        var raid = Raid.WithSlot();
        var count = raid.Length;
        for (var i = 0; i < count; ++i)
        {
            var p = raid[i];
            if (ArenaProjectionLayerParticipantApplies(p.Item2, ArenaProjectionLayer, RestrictToArenaProjectionLayer))
            {
                affected.Set(p.Item1);
            }
        }
        return affected;
    }
}
