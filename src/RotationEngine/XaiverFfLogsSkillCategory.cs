namespace XaiverRotation.Engine;

/// <summary>Display-only functional grouping; never grants action execution or changes an imported ID.</summary>
public enum XaiverFfLogsSkillCategory
{
    Invulnerability, Mitigation, Healing, Burst, Utility, Hostile, Other
}

public static class XaiverFfLogsSkillCategories
{
    // IDs cross-checked with AEAssist game-facts snapshot (exact PvE action names),
    // and official job-guide functions. Unknown actions are not guessed as defensive.
    public static XaiverFfLogsSkillCategory Classify(uint id, bool nativePvePlayer, bool nativeHostile)
    {
        if (!nativePvePlayer) return XaiverFfLogsSkillCategory.Other;
        return id switch
        {
            30 or 43 or 3638 or 16152 => XaiverFfLogsSkillCategory.Invulnerability,
            7531 or 17 or 36920 or 44 or 36923 or 3636 or 36927 or 16148 or 36935 or
            3542 or 25746 or 7382 or 27 or 22 or 7385 or 3540 or 3551 or 25751 or 16464 or 7388 or
            25754 or 7393 or 3634 or 16471 or 16161 or 25758 or 16160 or 16140 or
            7535 or 7549 or 7560 or 7405 or 16889 or 16012 or 25857 or 16536 or 37011 or 188 or 25868 or
            16538 or 16546 or 3613 or 25873 or 16559 or 37031 or 24298 or 24303 or 24310 or 24311 or 24305 or
            24291 or 24292 or 37034 or 24404 or 7498 or 36962 or 2241 or 7394 or 7432 or 25861 =>
                XaiverFfLogsSkillCategory.Mitigation,
            40 or 3552 or 16151 or 65 or 37014 or 24302 or 24300 or 7408 or 25867 or 24317 or 24294 or
            7541 or 7542 or 16015 or 120 or 135 or 131 or 124 or 133 or 37010 or 16531 or 16534 or 140 or
            3570 or 189 or 3583 or 7434 or 3614 or 3595 or 3600 or 3601 or 37030 or 24284 or 24286 or
            24296 or 24299 or 24301 or 24318 or 125 or 173 or 3603 or 24287 or 3569 or 25862 =>
                XaiverFfLogsSkillCategory.Healing,
            20 or 7389 or 38 or 7390 or 3625 or 16472 or 16138 or 118 or 25785 or 15998 or 16011 or
            7436 or 16552 or 3557 or 24405 or 7396 or 25801 or 7520 or 2248 or 36957 or 101 or 85 or 3573 or
            7521 or 34675 or 7427 or 25831 or 36992 or 7499 or 16482 or 69 or 7395 or 25766 or 2878 or 2876 or
            17209 or 2258 or 36958 => XaiverFfLogsSkillCategory.Burst,
            7548 or 7559 or 7533 or 7537 or 7538 or 7540 or 7561 or 7562 or 7568 or 7546 or 7557 or
            28 or 48 or 3629 or 16142 or 155 or 37008 => XaiverFfLogsSkillCategory.Utility,
            _ => nativeHostile ? XaiverFfLogsSkillCategory.Hostile : XaiverFfLogsSkillCategory.Other
        };
    }

    public static string Label(XaiverFfLogsSkillCategory category) => category switch
    {
        XaiverFfLogsSkillCategory.Invulnerability => "無敵／不死",
        XaiverFfLogsSkillCategory.Mitigation => "減傷／護盾",
        XaiverFfLogsSkillCategory.Healing => "治療／復活",
        XaiverFfLogsSkillCategory.Burst => "爆發／增傷",
        XaiverFfLogsSkillCategory.Utility => "職能／輔助",
        XaiverFfLogsSkillCategory.Hostile => "攻擊／敵方效果",
        _ => "其他／未辨識"
    };
}
