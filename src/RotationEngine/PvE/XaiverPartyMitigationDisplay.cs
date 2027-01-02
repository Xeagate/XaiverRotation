namespace XaiverRotation.Engine;

/// <summary>Display-only learned actions from the actual mitigation registries, not new dispatch policy.</summary>
public static class XaiverPartyMitigationDisplay
{
    public readonly record struct Skill(uint Row,uint Level,string Name);
    public static Skill[] Learned(uint job,uint level) =>
        XaiverTankDefensePolicy.Supported(job)
            ? XaiverTankDefensePolicy.Actions(job,level,XaiverTankDefenseKind.Raidwide)
                .Where(a=>a.Level<=level).Select(a=>new Skill(a.Row,a.Level,a.Name)).ToArray()
            : XaiverPartyMitigationPolicy.Actions(job)
                .Where(a=>a.Level<=level).Select(a=>new Skill(a.Row,a.Level,a.Name)).ToArray();

    public static string Label(uint job,uint level,Func<string,string> localize)
    {
        var learned=Learned(job,level);
        if(learned.Length==0)return "未習得團減";
        var name=localize(learned[0].Name);
        return learned.Length>1 ? $"{name}＋{learned.Length-1}" : name;
    }

    public static string Summary(uint job,uint level,Func<string,string> localize)
    {
        var learned=Learned(job,level);
        if(learned.Length==0)return "目前同步等級尚未習得本職受此開關管理的團隊減傷技能；既有設定保留。";
        return $"開關管理目前習得的技能：{string.Join("、",learned.Select(a=>localize(a.Name)))}。"
            + (learned.Length>1 ? "這是同一個本職團減開關，不是指定單一技能；循環仍依既有條件選擇。" : "");
    }
}
