namespace XaiverRotation.Engine;

/// <summary>Presentation only. Never predicts unsynchronized mechanics or submits an action.</summary>
public static class XaiverTimelineNotice
{
    public const long LifetimeMs = 4500;
    public const int MaxRows = 4;
    private static readonly string[] DefenseLabels = ["減傷","雪仇","布道","鐵壁","黑盾","無敵","赤黑之夜","黑暗之心"];
    public enum Effect { Edge, Gold, Stardust, Clock }
    public readonly record struct Motion(float Progress,float Entry,float Exit,float Orbit)
    {
        public static Motion At(long remaining,float speed)
        {
            var r=(float)Math.Clamp(remaining,0,LifetimeMs);
            speed=float.IsFinite(speed)?Math.Clamp(speed,.5f,2):1;
            var entry=Math.Clamp((LifetimeMs-r)*speed/360f,0,1);
            var exit=Math.Clamp(r*speed/300f,0,1);
            return new(r/LifetimeMs,entry,exit,MathF.Floor((LifetimeMs-r)/1000f)*MathF.PI/2);
        }
    }
    public enum Tone { Mechanic, Defense, Target }
    public readonly record struct Row(string Key, string Title, string Detail, Tone Style, uint IconAction, long RemainingMs);
    public readonly record struct Layout(float X, float Y, float Width, float Scale)
    {
        public static Layout Normalize(float x,float y,float width,float scale) => new(
            Clamp(x,.5f,0,1),Clamp(y,.18f,0,1),Clamp(width,520,300,860),Clamp(scale,1,.75f,1.4f));
        private static float Clamp(float input,float fallback,float min,float max) =>
            float.IsFinite(input) ? Math.Clamp(input,min,max) : fallback;
    }

    public static IReadOnlyList<Row> Read(IReadOnlyList<XaiverTimelineCue> cues,long elapsed,int rows=MaxRows)
    {
        var result = new List<Row>();
        foreach(var cue in cues)
        {
            if (cue.At<0 || cue.At>elapsed || elapsed-cue.At>=LifetimeMs ||
                cue.BurstControl.HasValue || cue.JobOptions is {Count:>0} ||
                cue.SongDurations.HasValue || cue.HudVisible.HasValue) continue;
            if (string.IsNullOrWhiteSpace(cue.Label)) continue;
            var label=cue.Label.Replace('\r',' ').Replace('\n',' ');
            var colon=label.IndexOf('：');
            if(colon<0) colon=label.IndexOf(": ",StringComparison.Ordinal);
            var title=colon>0 ? label[..colon] : label;
            var detail=colon>0 ? label[(colon+1)..].Trim() : cue.LiveSkill ?
                "時間軸技能節點｜不代表施放成功" : "時間軸提示";
            var target=cue.ActionId==7533 || title.Contains("挑釁",StringComparison.Ordinal);
            var defense=XaiverFfLogsSkillCategories.Classify(cue.ActionId,cue.Job!=0,false) is
                XaiverFfLogsSkillCategory.Mitigation or XaiverFfLogsSkillCategory.Invulnerability ||
                DefenseLabels.Any(s=>title.Contains(s,StringComparison.Ordinal));
            // Preserve the precise authored boss, not the readbar source. Keep the
            // short Chinese target in the heading; full original text remains in existing HUD.
            if(target && title.Contains("｜挑釁｜",StringComparison.Ordinal))
            {
                var shortTitle=title[(title.IndexOf("｜挑釁｜",StringComparison.Ordinal)+1)..];
                var suffix=shortTitle.IndexOf('（');
                if(suffix>0) shortTitle=shortTitle[..suffix];
                title=shortTitle;
            }
            var icon=target?7533u:cue.ActionId!=0?cue.ActionId:title.Contains("雪仇",StringComparison.Ordinal)?7535u:
                title.Contains("布道",StringComparison.Ordinal)?16471u:0u;
            result.Add(new(cue.Key,title,detail,target?Tone.Target:defense?Tone.Defense:Tone.Mechanic,icon,LifetimeMs-(elapsed-cue.At)));
        }
        return result.OrderByDescending(x=>x.Style==Tone.Target).Take(Math.Clamp(rows,0,MaxRows)).ToArray();
    }
}
