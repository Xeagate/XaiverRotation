namespace XaiverRotation.Engine;

/// <summary>Player-facing explanation, derived from the same PvE action rows as the switch.</summary>
public static class XaiverJobBurstTooltip
{
    public static string Describe(uint job, uint level, Func<string, string> localize,
        Func<uint, bool>? visibleAtLevel = null)
    {
        var rows = XaiverJobCombatOptions.BurstActionRows(job, level);
        if (rows.Count == 0)
            return job switch
            {
                19 => "亮：允許 120 秒配對用藥。暗：禁止自動用藥。戰逃反應屬於 60 秒循環，不受影響。",
                21 => "亮：允許 120 秒配對用藥。暗：禁止自動用藥。原初的解放屬於 60 秒循環，不受影響。",
                37 => "亮：允許 120 秒配對用藥。暗：禁止自動用藥。無情與血壤屬於 60 秒循環，不受影響。",
                40 => "亮：允許 120 秒配對用藥。暗：禁止自動用藥。心神風息屬於 60 秒循環，不受影響。",
                _ => "切換至支援的戰鬥職業後，可查看該職業的爆發技能。",
            };

        var names = rows.Where(row => visibleAtLevel?.Invoke(row) ?? true)
            .Select(XaiverPveActionIdentity.Key)
            .OfType<string>().Select(localize).Distinct(StringComparer.Ordinal).ToArray();
        if (names.Length == 0)
            return "目前等級尚無可用的 120 秒爆發技能。變更等級同步後會更新此說明。";
        var skills = string.Join("、", names);
        var note = job switch
        {
            20 => "只控制隊伍增傷；紅蓮極意不受影響。",
            22 => "控制隊伍增傷與兩分鐘龍炎衝；猛槍不受影響。",
            23 => "包含個人爆發、隊伍增傷及配合歌軸的最終樂章；不關閉唱歌。",
            24 => "控制白魔的個人加速爆發，不限制一般治療。",
            25 when level is >= 30 and < 84 => "此同步等級的魔泉也是 120 秒，因此一併控制。",
            25 => "控制黑魔紋及詳述；不關閉一般元素循環。",
            27 => "控制隊伍增傷，不關閉龍神或三神召喚。",
            28 => "控制連環計；已觸發的後續可繼續使用。",
            30 => "控制兩分鐘起手與配套；攻其不備／百雷銃仍可使用。",
            31 => "控制爆發準備及野火；已觸發的全金屬爆發仍可打完。",
            32 => "控制掠影示現；不關閉血亂或已開始的血量表技能。",
            33 => "控制占卜；已觸發的後續可繼續使用。",
            34 when level is >= 70 and < 94 => "此同步等級的閃影／紅蓮也是 120 秒，因此一併控制。",
            34 => "控制意氣衝天；已觸發的奧義、回返可以打完。",
            35 => "控制隊伍增傷；不阻止已開始的魔法劍連段。",
            38 => "控制大舞起手及個人增傷；已開始的大舞會正常完成。",
            39 => "控制神秘環，不關閉附體或打斷已開始的附體連段。",
            41 => "控制蛇靈氣；已開始的祖靈降臨會繼續完成。",
            42 => "控制星空構想；不關閉畫畫或已觸發的構想後續。",
            _ => "",
        };
        return $"亮：允許自動施放{skills}。\n暗：不自動開上述技能，也不自動用藥。\n{note}";
    }
}
