using System;
using System.Linq;
using System.Collections.Generic;
using Xaiver.VisualCompanions;
using DebuffBand.Reading;

namespace DebuffBand;

// Isolated presentation lane. Never passed into the actual status reader, registry or log.
internal sealed class TimelineCueRows
{
    private readonly Dictionary<string,(DebuffRow row,DebuffInfo info)> entries = new(StringComparer.Ordinal);
    internal IReadOnlyList<DebuffRow> Rows=>entries.Values.Select(v=>v.row).ToArray();
    internal DebuffInfo? Find(uint id)=>entries.Values.Select(v=>v.info).FirstOrDefault(v=>v.Id==id);
    internal void Clear()=>entries.Clear();
    internal void Update(VisualFrame frame,double now,Func<uint,uint> icon)
    {
        if(!frame.Timeline){Clear();return;}
        var keys=frame.Cues.Select(c=>c.Key).ToHashSet(StringComparer.Ordinal);
        foreach(var key in entries.Keys.Where(k=>!keys.Contains(k)).ToArray())entries.Remove(key);
        foreach(var c in frame.Cues)
        {
            if(!entries.TryGetValue(c.Key,out var e))
            {
                var id=Enumerable.Range(0,4).Select(i=>0xF0000000u+(uint)i).First(i=>entries.Values.All(v=>v.row.Id!=i));
                var row=new DebuffRow{Id=id,BornMs=now,ShownMs=now,AppliedMs=now,Total=4.5f};
                e=(row,new DebuffInfo(id,"時間軸｜"+c.Title,"提示剩餘｜"+c.Detail,icon(c.IconAction),0,false));
            }
            e.row.Remaining=c.RemainingMs/1000f;
            entries[c.Key]=e;
        }
    }
}
