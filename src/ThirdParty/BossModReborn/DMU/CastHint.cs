namespace BossMod.Components;

// generic component that is 'active' when any actor casts specific spell

internal class CastHint(BossModule module, uint aid, string hint, bool showCastTimeLeft = false) : CastCounter(module, aid)
{
    public string Hint = hint;
    public readonly bool ShowCastTimeLeft = showCastTimeLeft; // if true, show cast time left until next instance
    public readonly List<Actor> Casters = [];

    public bool Active => Casters.Count > 0;

    public override void AddGlobalHints(Actor actor, GlobalHints hints)
    {
        if (Active && Hint.Length > 0)
        {
            hints.Add(ShowCastTimeLeft ? $"{Hint} {Casters[0].CastInfo?.NPCRemainingTime ?? 0:f1}s left" : Hint);
        }
    }

    public override void OnCastStarted(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            Casters.Add(caster);
        }
    }

    public override void OnCastFinished(Actor caster, ActorCastInfo spell)
    {
        if (spell.Action.ID == WatchedAction)
        {
            Casters.Remove(caster);
        }
    }
}
