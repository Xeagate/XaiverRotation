namespace BossMod.Components;

// Minimal isolated storage/dispatch binding. The generic stacking algorithm,
// damage prediction, assignments, and movement planning are not implemented.
internal abstract class UniformStackSpread(BossModule module, float stackRadius, float spreadRadius,
    int minStackSize, int maxStackSize) : BossComponent(module)
{
    internal readonly record struct Stack(Actor Target, DateTime Activation, int? Layer, bool? RestrictLayer);
    internal readonly record struct Spread(Actor Target, DateTime Activation, int? Layer, bool? RestrictLayer);
    internal List<Stack> Stacks { get; } = [];
    internal List<Spread> Spreads { get; } = [];
    internal (float StackRadius, float SpreadRadius, int MinStackSize, int MaxStackSize) StackInputs { get; } =
        (stackRadius, spreadRadius, minStackSize, maxStackSize);

    protected void AddStack(Actor actor, DateTime activation, int? arenaProjectionLayer, bool? restrictToArenaProjectionLayer) =>
        Stacks.Add(new(actor, activation, arenaProjectionLayer, restrictToArenaProjectionLayer));

    protected void AddSpread(Actor actor, DateTime activation, int? arenaProjectionLayer, bool? restrictToArenaProjectionLayer) =>
        Spreads.Add(new(actor, activation, arenaProjectionLayer, restrictToArenaProjectionLayer));

    protected bool IsStackTarget(Actor actor) => Stacks.Any(s => s.Target.InstanceID == actor.InstanceID);

    public override void AddAIHints(int slot, Actor actor, PartyRolesConfig.Assignment assignment, AIHints hints) =>
        hints.BaseStackHintCalls.Add((slot, actor, Stacks.Count));
}
