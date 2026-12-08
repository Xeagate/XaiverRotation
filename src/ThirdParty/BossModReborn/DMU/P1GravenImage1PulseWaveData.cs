namespace BossMod.Dawntrail.Ultimate.DMU;

// Used for weights for the pathfinder
internal static class PositionWeights
{
    public const float PRE_POSITION = 5.0f; // 1.5f to make the player move to the spot, but allow for positionals still
    public const float MECHANIC = 100.0f;
}

// Used for the radius the player can stand around that point given
internal static class PositionAIRadius
{
    public const float SUPER_PRECISE = 0.75f;
    public const float PRECISE = 1.0f;
    public const float SEMI_PRECISE = 1.5f;
    public const float NORMAL = 2.0f;
    public const float GENERAL = 5.0f;
}

internal class P1GravenImage1Data
{
    public static IReadOnlyDictionary<Role, (WPos tethered, WPos normal)> PulseWavePrePositions => pulseWavePrePositions;
    private static readonly Dictionary<Role, (WPos tethered, WPos normal)> pulseWavePrePositions = new()
    {
        // Melee stand slightly inside the hitbox
        [Role.Melee] = (new WPos(104.000f, 93.000f), new WPos(104.000f, 100.000f)),
        [Role.Tank] = (new WPos(96.000f, 93.000f), new WPos(96.000f, 100.000f)),

        // Range stand on the hitbox
        [Role.Ranged] = (new WPos(106.000f, 93.000f), new WPos(106.000f, 100.000f)),
        [Role.Healer] = (new WPos(94.000f, 93.000f), new WPos(94.000f, 100.000f)),
    };
}
