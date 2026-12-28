using XaiverRotation.Engine;

internal static class FfLogsAlignmentSmoke
{
    public static void Run()
    {
        var original=XaiverTimelineDraft.Open("""
          {"Version":1,"Meta":{"Name":"PR 原格式","JobId":32,"TerritoryId":733},"Anchors":[
          {"Guid":"a","Time":0,"Name":"開戰","Sync":{"Type":"InCombat"}},
          {"Guid":"b","Time":10,"Name":"P1","Sync":{"Type":"CastStart","Params":{"ActionId":"601"},"NpcNameId":700,"CastOccurrence":1}},
          {"Guid":"c","Time":20,"Name":"P1判定","Sync":{"Type":"ActionEffect","Params":{"ActionId":"601"}}},
          {"Guid":"d","Time":30,"Name":"P2","IsPhaseAnchor":true,"xaiverFfLogsPhaseId":2,"Sync":{"Type":"CastStart","ActionId":601,"NpcNameId":700}},
          {"Guid":"end","Time":40,"Name":"結束","IsEndAnchor":true,"Sync":{"Type":"None"}}],
          "Entries":[{"Guid":"e","Name":"原行為","StartAnchorGuid":"a","Offset":1,"EntryGroup":{"Id":1,"Type":"action","Actions":[{"Type":"enqueueskill","ActionId":123}]}}]}
          """);
        var snapshot=original.ToJson();
        var report=XaiverFfLogsTimelineImport.Read("""
          {"fights":[{"id":1,"startTime":1000,"endTime":41000,"phaseTransitions":[{"id":1,"startTime":1000},{"id":2,"startTime":25000}]}],
           "friendlies":[{"id":2,"name":"玩家"}],"enemies":[{"id":9,"name":"Boss"},{"id":10,"name":"Other"}],
           "events":[
             {"type":"begincast","timestamp":5000,"sourceID":9,"sourceInstance":1,"targetID":2,"abilityGameID":601},
             {"type":"begincast","timestamp":6000,"sourceID":10,"sourceInstance":1,"targetID":2,"abilityGameID":601},
             {"type":"cast","timestamp":8000,"sourceID":9,"targetID":2,"abilityGameID":601},
             {"type":"actioneffect","timestamp":9000,"sourceID":9,"targetID":2,"abilityGameID":601},
             {"type":"cast","timestamp":7000,"sourceID":2,"abilityGameID":123},
             {"type":"begincast","timestamp":28000,"sourceID":9,"sourceInstance":2,"abilityGameID":601},
             {"type":"cast","timestamp":30000,"sourceID":2,"abilityGameID":123},
             {"type":"begincast","timestamp":29000,"sourceID":9,"isFake":true,"abilityGameID":601}]}
          """);
        var r=XaiverFfLogsSegmentAlignment.Compare(original,report,1,2,new HashSet<uint>{123});
        Check(r.Anchors[1].Kind==XaiverFfLogsSegmentAlignment.MatchKind.Ambiguous&&r.Anchors[1].Candidates.Count==3,
            "Repeating skill IDs from different report actors must not choose the nearest event.");
        Check(r.Anchors[2].Candidates.Single().Kind==XaiverFfLogsTimelineImport.BossEventKind.ActionEffect&&r.Anchors[2].LogMs==8000,
            "Actual effect timestamp must not be substituted with completed cast timestamp.");
        Check(r.Anchors[3].Candidates.Single().SourceInstance==2&&r.Anchors[3].LogMs==27000,
            "Explicit phase and source instance remain visible and fake event excluded.");
        var pin=r.Anchors[1].Candidates.First();
        var mapped=XaiverFfLogsSegmentAlignment.Compare(original,report,1,2,new HashSet<uint>{123},
            new Dictionary<string,XaiverFfLogsTimelineImport.BossEvent>{{"b",pin}});
        Check(mapped.Anchors[1].Kind==XaiverFfLogsSegmentAlignment.MatchKind.UserMapped&&mapped.Anchors[1].LogMs==4000&&
            mapped.Anchors[1].NpcNameId==700&&mapped.Anchors[1].Occurrence==1&&
            mapped.Placements[0].AnchorGuid=="b"&&mapped.Placements[0].OffsetSeconds==5,
            "Fast segment maps report offset proportionally without replacing original skill or anchor.");
        Check(mapped.Placements[1].AnchorGuid=="d"&&Math.Abs(mapped.Placements[1].OffsetSeconds-1.538)<.001,
            "Slow later segment maps relative to its actual phase boundary.");
        Check(original.ToJson()==snapshot,"A comparison, pin or estimate must never mutate the original draft.");
        var castOnly=report with {BossEvents=report.BossEvents!.Where(x=>x.Kind!=XaiverFfLogsTimelineImport.BossEventKind.ActionEffect).ToArray()};
        var noEffect=XaiverFfLogsSegmentAlignment.Compare(original,castOnly,1,2,new HashSet<uint>{123});
        Check(noEffect.Anchors[2].Kind==XaiverFfLogsSegmentAlignment.MatchKind.Unsupported&&noEffect.Anchors[2].Candidates.Count==0,
            "Ordinary cast endpoint cannot prove an ActionEffect; estimate stays unsupported.");
        var prExport=XaiverFfLogsTimelineImport.Read("""
          {"$type":"LogsTimeline","version":1,"lengthMs":40000,"events":[{"timeMs":6000,"durationMs":2000,"skillId":601,"text":"讀條"}],
           "gcds":[{"timeMs":5000,"skillId":123}],"columns":[],"skillUses":{}}
          """);
        Check(prExport.BossEvents!.Any(e=>e.Kind==XaiverFfLogsTimelineImport.BossEventKind.MappedCastStart&&e.ReportTimeMs==4000&&e.SourceId==0)&&
            prExport.BossEvents!.Any(e=>e.Kind==XaiverFfLogsTimelineImport.BossEventKind.MappedJudgement&&e.ReportTimeMs==6000),
            "PR export cast start and judgement remain advisory and cannot acquire imaginary actor ID.");
        var derived=XaiverFfLogsSegmentAlignment.Compare(original,prExport,1,1,new HashSet<uint>{123});
        Check(derived.Anchors[1].Kind==XaiverFfLogsSegmentAlignment.MatchKind.Derived&&
            derived.Anchors[2].Kind==XaiverFfLogsSegmentAlignment.MatchKind.Derived&&derived.Placements.Single().Estimated,
            "Mapped cast and judgement are only derived estimates even when the candidate is unique.");
        var pinnedDerived=XaiverFfLogsSegmentAlignment.Compare(original,prExport,1,1,new HashSet<uint>{123},
            new Dictionary<string,XaiverFfLogsTimelineImport.BossEvent>{{"b",derived.Anchors[1].Candidates.Single()}});
        Check(pinnedDerived.Anchors[1].Kind==XaiverFfLogsSegmentAlignment.MatchKind.Derived&&
            pinnedDerived.Placements.Single().Estimated,"User pin must never upgrade derived event evidence.");
        Console.WriteLine("PASS: original PTL FFLogs alignment preview, repeated actor/phase/effect distinction, fast/slow segments, manual pin, no draft mutation.");
    }
    private static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
}
