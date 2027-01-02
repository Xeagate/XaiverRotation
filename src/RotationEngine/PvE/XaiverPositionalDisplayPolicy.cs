namespace XaiverRotation.Engine;

/// <summary>Read-only positional captions are persistent UI, never an action or movement permission.</summary>
public static class XaiverPositionalDisplayPolicy
{
    // Earliest positional action by synced job level. Official job guides:
    // monk Snap Punch 6, dragoon Chaos Thrust 50, ninja Trick Attack 18,
    // samurai Gekko 30, reaper Gibbet/Gallows 70, viper Flanksting/Hindsting 30.
    public static int MinimumLevel(uint job) => job switch
    {
        20 => 6, 22 => 50, 30 => 18, 34 => 30, 39 => 70, 41 => 30,
        _ => int.MaxValue,
    };

    public static bool CanDisplay(uint job, int level, bool loggedIn, bool pvp, bool alive,
        bool transitioning, bool cutscene) =>
        loggedIn && !pvp && alive && !transitioning && !cutscene &&
        level is >= 1 and <= 100 && level >= MinimumLevel(job);
}
