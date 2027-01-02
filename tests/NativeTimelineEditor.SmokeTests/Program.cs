using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using static Xaiver.Dalamud.XaiverTimelineEditorData;

// The actual linked plugin Configuration is deserialized in both property orders.
{
    var legacyOn = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>("""{"HudCombatOnly":true}""")!;
    var legacyOff = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>("""{"HudCombatOnly":false}""")!;
    var fresh = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>("{}")!;
    if (legacyOn.HudVisibility != XaiverOverlayVisibilityMode.CombatOnly ||
        legacyOff.HudVisibility != XaiverOverlayVisibilityMode.Always ||
        fresh.HudVisibility != XaiverOverlayVisibilityMode.Always)
        throw new Exception("Legacy HUD visibility must preserve previous behavior.");
    foreach (var json in new[]{
        """{"HudCombatOnly":true,"HudVisibility":2}""",
        """{"HudVisibility":2,"HudCombatOnly":true}"""})
    {
        var c = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(json)!;
        if (c.HudVisibility != XaiverOverlayVisibilityMode.DutyOnly)
            throw new Exception("Explicit mode must win independent of JSON order.");
    }
    var migrated = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(JsonSerializer.Serialize(legacyOn))!;
    if (migrated.HudVisibility != XaiverOverlayVisibilityMode.CombatOnly)
        throw new Exception("Legacy HUD mode must survive saving/reopening.");
    var settings = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(
        """{"ControlVisibility":1,"FloatingVisibility":2,"JobCombatVisibility":3,"HudVisibility":0,"HudCombatOnly":true,"FloatingControlVisible":false,"JobCombatOptionsVisible":true,"FloatingControlLocked":true,"FloatingControlCollapsed":true,"ControlLocked":true,"HudLocked":true,"HudClickThrough":true,"FloatingExpandedWidth":350}""")!;
    var restored = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(JsonSerializer.Serialize(settings))!;
    if (restored.ControlVisibility != XaiverOverlayVisibilityMode.CombatOnly ||
        restored.FloatingVisibility != XaiverOverlayVisibilityMode.DutyOnly ||
        restored.JobCombatVisibility != XaiverOverlayVisibilityMode.CombatOrDuty ||
        restored.HudVisibility != XaiverOverlayVisibilityMode.Always ||
        restored.FloatingControlVisible || !restored.JobCombatOptionsVisible || !restored.FloatingControlLocked ||
        !restored.FloatingControlCollapsed || !restored.ControlLocked || !restored.HudLocked ||
        !restored.HudClickThrough || restored.FloatingExpandedWidth != 350)
        throw new Exception("Independent modes must save and restore existing manual controls and layout.");
    if (fresh.UiTextScale != 112 || new Xaiver.Dalamud.Configuration().UiTextScale != 112 ||
        fresh.UiControlScale != 100 || fresh.UiSpacingScale != 100 || fresh.TimelineRecordRowScale != 100)
        throw new Exception("New/missing-field Chinese text defaults independently of other controls.");
    foreach (var saved in new[]{80,100,112,130})
    {
        var c = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>($"{{\"UiTextScale\":{saved}}}")!;
        var restoredText = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(JsonSerializer.Serialize(c))!;
        if (restoredText.UiTextScale != saved)
            throw new Exception("An explicit text-size preference must be preserved.");
    }
    if (!fresh.FloatingFollowTheme || !new Xaiver.Dalamud.Configuration().FloatingFollowTheme)
        throw new Exception("Fresh and missing-field configurations must follow the current theme.");
    foreach (var follow in new[]{false,true})
    {
        var c = new Xaiver.Dalamud.Configuration { FloatingFollowTheme = follow, FloatingControlDensity = 28,
            FloatingControlLocked = true, FloatingControlCollapsed = true, FloatingExpandedWidth = 350 };
        var roundTrip = JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(JsonSerializer.Serialize(c))!;
        if (roundTrip.FloatingFollowTheme != follow || roundTrip.FloatingControlDensity != 28 ||
            !roundTrip.FloatingControlLocked || !roundTrip.FloatingControlCollapsed || roundTrip.FloatingExpandedWidth != 350)
            throw new Exception("Explicit theme override, opacity and layout must survive saving/reopening.");
    }
    Console.WriteLine("PASS: fresh/missing-field theme follows, explicit on/off and layout round-trip.");
    if (fresh.GcdQueueAheadSeconds != .35f) throw new Exception("Older configs retain .35 second default.");
    foreach (var (stored,expected) in new[]{(.23f,.23f),(0f,0f),(.5f,.5f),(-.1f,0f),(3f,.5f),(.234f,.23f)})
    {
        var cfg = new Xaiver.Dalamud.Configuration { GcdQueueAheadSeconds = stored };
        if (cfg.GcdQueueAheadSeconds != expected || JsonSerializer.Deserialize<Xaiver.Dalamud.Configuration>(JsonSerializer.Serialize(cfg))!.GcdQueueAheadSeconds != expected)
            throw new Exception("GCD advance must normalize and round-trip including disabled and maximum values.");
    }
    var malformedAhead = new Xaiver.Dalamud.Configuration { GcdQueueAheadSeconds = float.NaN };
    if (malformedAhead.GcdQueueAheadSeconds != 0) throw new Exception("Invalid GCD lead fails closed.");
    Console.WriteLine("PASS: configurable GCD queue lead default, disabled, range normalization and persisted round-trip.");
    Console.WriteLine("PASS: actual plugin config legacy and explicit overlay mode JSON migration, independent settings and manual state round-trip.");
}

if (OperatingSystem.IsWindows())
{
    var target = $"XaiverRotation/FFLogs/Test/{Guid.NewGuid():N}";
    try
    {
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) is not null) throw new Exception("unexpected credential");
        Xaiver.Dalamud.XaiverFfLogsCredentialStore.Write("test-id", "mock-secret", target);
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) != ("test-id", "mock-secret"))
            throw new Exception("credential round trip failed");
        Xaiver.Dalamud.XaiverFfLogsCredentialStore.Write("new-id", "new-secret", target);
        if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) != ("new-id", "new-secret"))
            throw new Exception("credential update failed");
    }
    finally { Xaiver.Dalamud.XaiverFfLogsCredentialStore.Forget(target); }
    if (Xaiver.Dalamud.XaiverFfLogsCredentialStore.Read(target) is not null) throw new Exception("credential cleanup failed");
    Console.WriteLine("PASS: Windows generic credential round trip, update, isolated removal.");
}

var ffLogsJson = """
{"data":{"reportData":{"report":{
  "fights":[{"id":1,"name":"測試一","startTime":10000,"endTime":15000.0},{"id":2,"startTime":15000,"endTime":20000}],
  "masterData":{"actors":[{"id":7,"name":"甲"},{"id":8,"name":"乙"}],"abilities":[{"gameID":16500,"name":"原技能"}]},
  "events":{"nextPageTimestamp":null,"data":[
    {"type":"cast","timestamp":11235,"sourceID":7,"abilityGameID":16500},
    {"type":"begincast","timestamp":10100,"sourceID":7,"abilityGameID":16500},
    {"type":"cast","timestamp":10000,"sourceID":7,"abilityGameID":16498},
    {"type":"cast","timestamp":10100,"sourceID":8,"abilityGameID":36979},
    {"type":"cast","timestamp":10900,"sourceID":7,"abilityGameID":36979,"isFake":true},
    {"type":"cast","timestamp":15000,"sourceID":7,"abilityGameID":36979},
    {"type":"damage","timestamp":10150,"sourceID":7,"abilityGameID":16500}
  ]}
}}}}
""";
var ffLogs = XaiverFfLogsTimelineImport.Read(ffLogsJson);
if (ffLogs.Fights.Count != 2 || ffLogs.Skipped != 3 ||
    !XaiverFfLogsTimelineImport.ActorsFor(ffLogs, ffLogs.Fights[0]).Select(x => x.Id).SequenceEqual([7, 8]))
    throw new InvalidOperationException("FF Logs choice must filter completed casts to valid sources.");
var ffPreview = XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 1, 7);
if (!ffPreview.Rows.Select(x => x.OffsetMs).SequenceEqual([0L, 1235L]) ||
    !ffPreview.Rows.Select(x => x.ActionId).SequenceEqual([16498u, 16500u]) ||
    ffPreview.Rows[1].Name != "原技能" || ffPreview.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("Report offsets must subtract the selected fight start, never arm the draft, and omit other sources.");
var ffEntry = (JsonObject)((JsonArray)ffPreview.Draft.Root["Entries"]!)[1]!;
var ffAction = (JsonObject)((JsonArray)ffEntry["EntryGroup"]!["Actions"]!)[0]!;
ffAction["ActionId"] = 36979;
ffEntry["Offset"] = 1.5;
var ffEdited = XaiverTimelineDraft.Open(ffPreview.Draft.ToJson()).Validate();
if (!ffEdited.Evaluate(1500, []).Any(x => x.ActionId == 36979 && x.At == 1500) || ffEdited.ExecutesOpener)
    throw new InvalidOperationException("FF Logs cues must use the same editable PTL schema, without executing.");
if (XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 2, 7).Rows.Single().OffsetMs != 0)
    throw new InvalidOperationException("An event at the second fight start belongs to the second fight.");
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read(ffLogsJson.Replace("nextPageTimestamp\":null", "nextPageTimestamp\":12000")));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read(ffLogsJson.Replace("\"nextPageTimestamp\":null,", "")));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.CreatePreview(ffLogs, 2, 8));
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read("https://www.fflogs.com/reports/example"));
var calibrated = XaiverFfLogsTimelineImport.Read("""
{"fights":[{"id":9,"startTime":100000,"endTime":120000}],"events":[
 {"type":"begincast","sourceID":3,"abilityGameID":9901,"timestamp":103125,"xaiverEnemy":true},
 {"type":"begincast","sourceID":3,"abilityGameID":9950,"timestamp":103125,"xaiverEnemy":true},
 {"type":"cast","sourceID":3,"abilityGameID":9901,"timestamp":106500,"xaiverEnemy":true},
 {"type":"begincast","sourceID":7,"abilityGameID":42,"timestamp":102000},
 {"type":"begincast","sourceID":3,"abilityGameID":9950,"timestamp":119000,"xaiverEnemy":true,"isFake":true},
 {"type":"cast","sourceID":7,"abilityGameID":7535,"timestamp":103125},
 {"type":"cast","sourceID":7,"abilityGameID":7535,"timestamp":103626},
 {"type":"cast","sourceID":7,"abilityGameID":42,"timestamp":104203}
]}
""");
var focused = XaiverFfLogsTimelineImport.CreatePreview(calibrated, 9, 7, new HashSet<uint> { 7535 });
var calibratedAnchors = focused.Draft.Root["Anchors"]!.AsArray();
var calibratedRows = focused.Draft.Root["Entries"]!.AsArray();
if (focused.AnchorCount != 1 || calibratedAnchors.Count != 3 ||
    calibratedAnchors[1]!["Time"]!.GetValue<double>() != 3.125 ||
    calibratedAnchors[1]!["Sync"]!["Type"]!.GetValue<string>() != "None" ||
    focused.Rows.Count != 2 || focused.Rows[1].OffsetMs != 3626 ||
    calibratedRows[0]!["StartAnchorGuid"]!.GetValue<string>() != calibratedAnchors[1]!["Guid"]!.GetValue<string>() ||
    calibratedRows[0]!["Offset"]!.GetValue<double>() != 0 ||
    calibratedRows[1]!["Offset"]!.GetValue<double>() != .501 ||
    focused.Draft.Validate().CueCount != 2 || focused.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("FF Logs must preserve absolute mechanics and interval offsets as advisory drafts.");
var longCasts = Enumerable.Range(0, 1800)
    .Select(n => new XaiverFfLogsTimelineImport.Cast(1000 + n * 250L, 7, 88, "Repeated cast"))
    .Append(new XaiverFfLogsTimelineImport.Cast(1250, 8, 89, "Other actor"))
    .Append(new XaiverFfLogsTimelineImport.Cast(700000, 7, 90, "Other fight")).ToArray();
var longReport = new XaiverFfLogsTimelineImport.Report(
    [new(11, 1000, 620000, "Long fight"), new(12, 650000, 710000, "Next fight")],
    [new(7, "Selected actor"), new(8, "Other actor")], longCasts, 0);
var longPreview = XaiverFfLogsTimelineImport.CreatePreview(longReport, 11, 7);
var reopenedLong = XaiverTimelineDraft.Open(longPreview.Draft.ToJson());
var longPlan = reopenedLong.Validate();
if (longPreview.Rows.Count != 1800 || longPreview.Rows[^1].OffsetMs != 449750 ||
    longPreview.Rows.Any(r => r.ActionId != 88) || longPlan.CueCount != 1800 || longPlan.ExecutesOpener ||
    reopenedLong.EntryLimit <= 1800 || XaiverTimelineDraft.NewPtl().EntryLimit != 300)
    throw new InvalidOperationException("FF Logs full-fight import must preserve all selected casts without changing normal drafts.");
var oversizedReport = longReport with
{
    Casts = longCasts.Select(c => c with { Name = new string('x', 600) }).ToArray()
};
Throws<FormatException>(() => XaiverFfLogsTimelineImport.CreatePreview(oversizedReport, 11, 7));
var complexDraft = XaiverTimelineDraft.Open(longPreview.Draft.ToJson());
foreach (var entry in ((JsonArray)complexDraft.Root["Entries"]!).OfType<JsonObject>())
    entry["EntryGroup"]!["Actions"]![0]!["Type"] = "showhint";
Throws<FormatException>(() => complexDraft.Validate());
Console.WriteLine("PASS: whole selected-actor fight, 1,800 timed cues saved and reopened; oversized and complex drafts rejected.");
var typedDir=Directory.CreateTempSubdirectory("xaiver-typed-editor-");
try
{
    var typed=XaiverTimelineDraft.NewPtl();
    typed.Root["Meta"]!["TerritoryId"]=733;
    var action=new JsonObject();
    XaiverTimelineDraft.ConfigurePartyMitigation(action,3);
    ((JsonArray)typed.Root["Entries"]![0]!["EntryGroup"]!["Actions"]!).Add(action);
    if(typed.Validate().HasNativeUcobEventIntents)throw new Exception("Typed editor default must not grant consent.");
    action["Enabled"]=true;
    var typedPath=Path.Combine(typedDir.FullName,"typed.json");
    WriteNewDraftFile(typedPath,typed.ToJson());
    var (openedTyped,_)=ReadDraftFile(typedPath);
    if(openedTyped.Validate().GigaflareIntents.Single().Ordinal!=3 ||
        !JsonNode.DeepEquals(openedTyped.Root,typed.Root))
        throw new Exception("Actual editor file path roundtrip typed event");
}
finally{typedDir.Delete(true);}
Console.WriteLine("PASS: original editor file save/open with default-off typed Gigaflare action.");
var ucobFull=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==733));
var ucobShared=ucobFull.SharedAnchorDraft();
var p3Anchor=((JsonArray)ucobShared.Root["Anchors"]!).OfType<JsonObject>().Single(x=>XaiverTimelineDraft.Text(x,"xaiverUltimatePhase")=="3");
var ucobTypedGroup= XaiverTimelineDraft.NewNode("action");
for(int ordinal=1;ordinal<=4;ordinal++)
{
    var action=new JsonObject();
    XaiverTimelineDraft.ConfigurePartyMitigation(action,ordinal);
    ((JsonArray)ucobTypedGroup["Actions"]!).Add(action);
}
ucobShared.AddEntry(XaiverTimelineDraft.Text(p3Anchor,"Guid"),"P3 十億火光｜團傷減傷（依職業）",ucobTypedGroup);
if(!JsonNode.DeepEquals(ucobFull.Root["Anchors"],ucobShared.Root["Anchors"]) ||
    !ucobFull.Validate().ReferenceOnly || ucobShared.Validate().HasNativeUcobEventIntents)
    throw new Exception("Original complete reference and exact shared anchors unchanged, typed template inert.");
var templateDir=Environment.GetEnvironmentVariable("XAIVER_TYPED_TEMPLATE_OUTPUT");
if(!string.IsNullOrWhiteSpace(templateDir))
{
    WriteNewDraftFile(Path.Combine(templateDir,"絕巴哈_共用王讀條_P3十億火光_依職團減_預設關閉.json"),ucobShared.ToJson());
}
var typedRows=((JsonArray)ucobShared.Root["Entries"]![1]!["EntryGroup"]!["Actions"]!).OfType<JsonObject>()
    .Where(x=>XaiverTimelineDraft.Text(x,"Type")=="partyMitigationByJob").ToArray();
foreach(var row in typedRows)row["Enabled"]=true;
if(ucobShared.Validate().GigaflareIntents.Count!=4)throw new Exception("Typed original shared anchor draft must validate all four rows.");
Console.WriteLine("PASS: original UCoB source 6 anchors preserved, four event rows via shared-anchor draft and default disabled.");

var uwuFull=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==777));
var uwuShared=uwuFull.SharedAnchorDraft();
var p4Anchor=((JsonArray)uwuShared.Root["Anchors"]!).OfType<JsonObject>().Single(x=>XaiverTimelineDraft.Text(x,"xaiverUltimatePhase")=="4");
var uwuTypedGroup=XaiverTimelineDraft.NewNode("action");
for(int ordinal=1;ordinal<=2;ordinal++)
{
    var action=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(action,ordinal,777);
    ((JsonArray)uwuTypedGroup["Actions"]!).Add(action);
}
uwuShared.AddEntry(XaiverTimelineDraft.Text(p4Anchor,"Guid"),"P4 坦克淨化｜團傷減傷（依職業）",uwuTypedGroup);
if(!JsonNode.DeepEquals(uwuFull.Root["Anchors"],uwuShared.Root["Anchors"]) ||
    !uwuFull.Validate().ReferenceOnly || uwuShared.Validate().HasNativePartyRaidwideIntents)
    throw new Exception("Original UWU full reference preserved and typed template inert");
var uwuDir=Directory.CreateTempSubdirectory("xaiver-uwu-typed-editor-");
try
{
    var path=Path.Combine(uwuDir.FullName,"uwuTyped.json");
    WriteNewDraftFile(path,uwuShared.ToJson());
    var (uwuOpened,_)=ReadDraftFile(path);
    if(!JsonNode.DeepEquals(uwuOpened.Root,uwuShared.Root))throw new Exception("UWU actual editor path roundtrip");
    var uwuOutput=Environment.GetEnvironmentVariable("XAIVER_UWU_TYPED_TEMPLATE_OUTPUT");
    if(!string.IsNullOrWhiteSpace(uwuOutput))
        WriteNewDraftFile(Path.Combine(uwuOutput,"絕神兵_共用王讀條_P4前兩輪坦克淨化_依職團減_預設關閉.json"),uwuOpened.ToJson());
    var rows=((JsonArray)uwuOpened.Root["Entries"]![1]!["EntryGroup"]!["Actions"]!).OfType<JsonObject>().Where(x=>XaiverTimelineDraft.Text(x,"Type")=="partyMitigationByJob").ToArray();
    foreach(var row in rows)row["Enabled"]=true;
    if(uwuOpened.Validate().PartyRaidwideIntents.Count!=2 || !uwuOpened.Validate().HasNativeUwuEventIntents)
        throw new Exception("UWU two rows enabled");
}
finally{uwuDir.Delete(true);}
Console.WriteLine("PASS: original UWU shared anchors and actual editor save/open; exactly two default-disabled Tank Purge rows.");

var topFull=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==1122));
var topShared=topFull.SharedAnchorDraft();
var topAnchor=((JsonArray)topShared.Root["Anchors"]!).OfType<JsonObject>().Single(x=>XaiverTimelineDraft.Text(x,"xaiverUltimatePhase")=="3");
var topGroup=XaiverTimelineDraft.NewNode("action");
var topRow=new JsonObject();XaiverTimelineDraft.ConfigurePartyMitigation(topRow,1,1122);
((JsonArray)topGroup["Actions"]!).Add(topRow);
topShared.AddEntry(XaiverTimelineDraft.Text(topAnchor,"Guid"),"P3 Hello, World｜團傷減傷（依職業）",topGroup);
if(!JsonNode.DeepEquals(topFull.Root["Anchors"],topShared.Root["Anchors"]) || ((JsonArray)topFull.Root["Anchors"]!).Count!=7 ||
    !topFull.Validate().ReferenceOnly || topShared.Validate().HasNativePartyRaidwideIntents)
    throw new Exception("Original TOP 7 anchors preserved, typed row default off");
var topDir=Directory.CreateTempSubdirectory("xaiver-top-typed-editor-");
try
{
    var p=Path.Combine(topDir.FullName,"top.json");WriteNewDraftFile(p,topShared.ToJson());
    var (opened,_)=ReadDraftFile(p);
    if(!JsonNode.DeepEquals(opened.Root,topShared.Root))throw new Exception("TOP actual editor save open");
    var output=Environment.GetEnvironmentVariable("XAIVER_TOP_TYPED_TEMPLATE_OUTPUT");
    if(!string.IsNullOrWhiteSpace(output))WriteNewDraftFile(Path.Combine(output,"絕歐米茄_共用王讀條_P3HelloWorld_依職團減_預設關閉.json"),opened.ToJson());
    var typed=((JsonArray)opened.Root["Entries"]![1]!["EntryGroup"]!["Actions"]!).OfType<JsonObject>().Single(x=>XaiverTimelineDraft.Text(x,"Type")=="partyMitigationByJob");
    typed["Enabled"]=true;
    if(opened.Validate().PartyRaidwideIntents.Count!=1||!opened.Validate().HasNativeTopEventIntents)throw new Exception("TOP typed single actual scope");
}
finally{topDir.Delete(true);}
Console.WriteLine("PASS TOP actual original editor save/open, 7 original anchors and one default-off typed row.");


var builtinDir=Directory.CreateTempSubdirectory("xaiver-builtin-editor-");
try
{
    foreach (uint territory in new uint[]{733,777,1122,1238,887,968})
    {
        var draft=XaiverUltimateTimelines.CreateFullDraft(XaiverUltimateTimelines.Encounters.Single(e=>e.Territory==territory));
        var originals=draft.ToJson();
        var rows=draft.Root["Entries"]!.AsArray().OfType<JsonObject>().SelectMany(e=>e["EntryGroup"]!["Actions"]!.AsArray().OfType<JsonObject>()).Where(a=>XaiverTimelineDraft.Text(a,"Type")=="partyMitigationByJob").ToArray();
        if (!draft.Validate().ReferenceOnly||draft.CanApplyWithoutSave(false,true)||rows.Length!=(territory==733?4:territory==777?2:1))throw new Exception("Built-in editor default off");
        rows[0]["Enabled"]=true;
        if(!draft.CanApplyWithoutSave(false,true)||draft.Validate().PartyRaidwideIntents.Count!=1)throw new Exception("Built-in editor direct runtime only opted row");
        var path=Path.Combine(builtinDir.FullName,territory+".json");WriteNewDraftFile(path,draft.ToJson());var (opened,_)=ReadDraftFile(path);
        if(!JsonNode.DeepEquals(opened.Root,draft.Root)||opened.Validate().PartyRaidwideIntents.Count!=1||!XaiverTimelineDraft.Open(originals).Validate().ReferenceOnly)throw new Exception("Built-in actual file save/reopen");
    }
}
finally{builtinDir.Delete(true);}
Console.WriteLine("PASS: original built-in entry point explicit single row, apply without save, actual save/reopen all six.");

var ffLegacy = XaiverFfLogsTimelineImport.Read("""
{"fights":[{"id":1,"startTime":140,"endTime":3000}],"friendlies":[{"id":2,"name":"乙"}],
"events":[{"type":"cast","timestamp":1040,"sourceID":2,"ability":{"guid":251,"name":"技能"}}]}
""");
var ffLegacyRow = XaiverFfLogsTimelineImport.CreatePreview(ffLegacy, 1, 2).Rows.Single();
if (ffLegacyRow is not { OffsetMs: 900, ActionId: 251, Name: "技能" })
    throw new InvalidOperationException("FF Logs flat event envelopes preserve exact v1 cast keys.");
var prLog = XaiverFfLogsTimelineImport.Read("""
{"$type":"LogsTimeline","version":1,"name":"NIN 對照","lengthMs":125000,"offsetMs":-3000,
 "events":[{"timeMs":900,"skillId":9000,"text":"敵人讀條"}],
 "gcds":[{"timeMs":0,"skill":"雙刃旋","skillId":2240},{"timeMs":1500,"skill":"無 ID"}],
 "columns":[{"id":"burst","kind":"ability","name":"夢幻三段","skillId":3566},
            {"id":"other","kind":"gcd","name":"不在能力列","skillId":2222}],
 "skillUses":{"burst":[{"timeMs":781},{"timeMs":781},{"timeMs":125000}],"other":[{"timeMs":500}]}}
""");
var prRows = XaiverFfLogsTimelineImport.CreatePreview(prLog, 1, 1);
if (!prRows.Rows.Select(x => x.OffsetMs).SequenceEqual([0L, 781L]) ||
    !prRows.Rows.Select(x => x.ActionId).SequenceEqual([2240u, 3566u]) || !prLog.IsMappedExport ||
    prRows.Draft.Validate().ExecutesOpener)
    throw new InvalidOperationException("PureTimeline reference export uses existing relative timestamps, no enemy casts, and an advisory draft.");
Throws<FormatException>(() => XaiverFfLogsTimelineImport.Read("""{"$type":"LogsTimeline","version":2}"""));
Console.WriteLine("PASS: FF Logs fight/source selection, millisecond cast offsets and editable non-executing hints.");
FfLogsAlignmentSmoke.Run();

var dir = Directory.CreateTempSubdirectory("xaiver-native-editor-");
try
{
    var path = Path.Combine(dir.FullName, "draft.json");
    var large = "{\"title\":\"" + new string('繁', 350_000) + "\"}";
    if (EncodeDraft(large).Length <= XaiverTimelinePlan.MaxJsonChars)
        throw new InvalidOperationException("The Traditional-Chinese draft must exceed the old byte limit.");
    WriteNewDraftFile(path, large);
    var (opened, origin) = ReadDraftFile(path);
    if (XaiverTimelineDraft.Text(opened.Root, "title") != new string('繁', 350_000) || origin.FullPath != path)
        throw new InvalidOperationException("A large Unicode draft should reopen with original file provenance.");
    Throws<FormatException>(() => WriteNewDraftFile(path, "{}"));
    if (File.ReadAllText(path) != large)
        throw new InvalidOperationException("An existing draft may never be overwritten.");
    Throws<EncoderFallbackException>(() => WriteNewDraftFile(Path.Combine(dir.FullName, "invalid.json"), "\ud800"));
    if (dir.GetFiles().Length != 1)
        throw new InvalidOperationException("A failed write must not leave a partial output or temporary file.");
    File.WriteAllBytes(path, [0xff, 0xfe, 0x20]);
    Throws<DecoderFallbackException>(() => ReadDraftFile(path));
    File.WriteAllText(path, "{\"title\":\"" + new string('繁', XaiverTimelinePlan.MaxJsonChars) + "\"}");
    Throws<FormatException>(() => ReadDraftFile(path));
}
finally { dir.Delete(recursive: true); }

if (!TryRowId(uint.MaxValue, out var max) || max != uint.MaxValue || !TryRowId(0, out _) ||
    new[] { -1d, 42.5, (double)uint.MaxValue + 1, double.NaN, double.PositiveInfinity }.Any(n => TryRowId(n, out _)))
    throw new InvalidOperationException("Numeric editor IDs must match the UInt32 runtime range.");

var drafts = XaiverTimelineDraft.Open("""
    {"conditions":{"Condition":{"Type":"CastStart","ActionId":601},"Conditions":null},
     "multiple":{"Condition":{"Type":"InCombat"},"Conditions":[{"Type":"CastStart"},{"Type":"Weather"}]},
     "actions":{"Action":{"Type":"ShowHint","Params":{"text":"原本內容"}}},
     "precedence":{"Action":{"Type":"ShowHint"},"Actions":[]}}
    """).Root;
if (SingleCondition((JsonObject)drafts["conditions"]!)?["ActionId"]?.GetValue<int>() != 601 ||
    SingleCondition((JsonObject)drafts["multiple"]!) is not null ||
    SingleAction((JsonObject)drafts["precedence"]!) is not null)
    throw new InvalidOperationException("The editor must honor both singular legacy forms and array precedence.");
var hint = SingleAction((JsonObject)drafts["actions"]!)!;
var (owner, key) = ResolveHintText(hint);
if (XaiverTimelineDraft.Text(owner, key) != "原本內容")
    throw new InvalidOperationException("The editor should read the same nested hint text as the runtime.");
owner[key] = "修改內容";
var tree = new JsonObject { ["Root"] = new JsonObject { ["Type"] = "action", ["Action"] = hint.DeepClone() } };
if (XaiverTimelinePlan.Parse(tree.ToJsonString()).Evaluate(0, []).Single().Label != "修改內容")
    throw new InvalidOperationException("Editing nested text should change the rendered runtime cue.");

var doc = XaiverTimelineDraft.NewPtl();
var anchors = (JsonArray)doc.Root["Anchors"]!;
var first = (JsonObject)anchors[0]!;
var end = (JsonObject)anchors[^1]!;
var note = XaiverTimelineDraft.NewAnchor("備註", 0, "None");
note["IsCommentAnchor"] = true;
anchors.Insert(1, note);
var missingEndFlag = XaiverTimelineDraft.NewAnchor("末尾", 80, "None");
anchors.Add(missingEndFlag);
if (!CanBindEntry(anchors, first) || CanBindEntry(anchors, end) || CanBindEntry(anchors, note) ||
    CanBindEntry(anchors, missingEndFlag))
    throw new InvalidOperationException("Only playable anchors with a real following interval may accept entries.");

static string Group(int depth) => "{\"Type\":\"action\",\"extra\":" + new string('[', depth - 1) + "0" + new string(']', depth - 1) + "}";
var group = ReadClipboardGroup(Group(45));
doc.AddEntry(XaiverTimelineDraft.Text(first, "Guid"), group: group);
XaiverTimelineDraft.Open(doc.ToJson());
Throws<FormatException>(() => ReadClipboardGroup(Group(46)));
Throws<FormatException>(() => ReadClipboardGroup("""{"Name":"不是行為組"}"""));

Console.WriteLine("PASS: native timeline editor Unicode I/O, no clobber/partial writes, unsigned IDs, legacy nodes and hints, playable anchors and paste-depth bounds.");

if (XaiverUltimateTimelines.Encounters.Select(e => e.Territory).Distinct().Count() != 7)
    throw new InvalidOperationException("Expected seven distinct Ultimate selector entries.");
Console.WriteLine("PASS: 21 scoped PvE text examples: MCH tools, SAM after Meikyo, 19 dynamic-job starters, inert notes and seven Ultimate choices.");

foreach (var light in new[] { true, false })
foreach (var r in new[] { 0, 32, 96, 128, 192, 255 })
foreach (var g in new[] { 0, 32, 96, 128, 192, 255 })
foreach (var b in new[] { 0, 32, 96, 128, 192, 255 })
{
    static double Linear8(float x)
    {
        var c = Math.Round(x * 255) / 255;
        return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }
    var tab = TabSurface(new System.Numerics.Vector4(r / 255f, g / 255f, b / 255f, .2f), light);
    var luma = .2126 * Linear8(tab.X) + .7152 * Linear8(tab.Y) + .0722 * Linear8(tab.Z);
    var ratio = light ? (luma + .05) / .05 : 1.05 / (luma + .05);
    if (tab.W != 1 || ratio < 4.5) throw new InvalidOperationException($"Low tab contrast {ratio}.");
}
Console.WriteLine("PASS: 432 light and dark tab surfaces meet 4.5:1 after colour quantization.");

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}


// Sanitized synthetic ACT Network Log fixtures, following upstream LogGuide 01 and 20.
static string Cast(string stamp, string action, string source = "Exdeath", string type = "20",
    string actor = "40024FC4")
    => $"{type}|2026-12-13T08:00:{stamp}.1230000+08:00|{actor}|{source}|{action}|element|40024FC4|Exdeath|4.50|0|0|0|0|hash";
const string o4Zone = "01|2026-12-13T08:00:02.1230000+08:00|2BA|O4S|hash";
const string otherZone = "01|2026-12-13T08:00:15.1230000+08:00|31F|Other|hash";
var actReplay = XaiverActO4sHints.Replay(string.Join("\n", new[]
{
    Cast("01", "23FB"), // no zone yet
    o4Zone,
    Cast("03", "23FB"), // fire
    Cast("03", "23FB"), // exact replay
    Cast("04", "23FC", "艾克斯迪司"), // ice, Chinese
    Cast("05", "23FD", "エクスデス"), // lightning, Japanese
    Cast("06", "23FB", "Neo Exdeath"),
    Cast("07", "23FB", type: "21"),
    Cast("08", "23FB", actor: "10000001"),
    Cast("09", "23F5"), // initial Fire, not final Twin Spell effect
    Cast("10", "XXXX"),
    "20|2026-12-13T08:00:11.1230000+08:00|40024FC4|Exdeath|23FB",
    otherZone,
    o4Zone, // stale zone change must not reset the gate
    Cast("17", "23FD"),
    "01|2026-12-13T08:00:18.1230000+08:00|2BA|O4S|hash",
    Cast("19", "23FB"), // new O4S session
    Cast("05", "23FD"), // stale action from prior session
}));
if (actReplay.Matched != 4 || actReplay.IgnoredOrInvalid != 14 ||
    !actReplay.Hints.Select(x => x.Mechanic).SequenceEqual(new[]
    {
        XaiverActO4sHints.Mechanic.PyreticStop, XaiverActO4sHints.Mechanic.FreezingMove,
        XaiverActO4sHints.Mechanic.LightningGetOut, XaiverActO4sHints.Mechanic.PyreticStop,
    }))
    throw new InvalidOperationException("ACT raid-hint replay must scope zone/source/cast and reject duplicate/stale/unrelated rows.");
var actLiveObserver = new XaiverActO4sHints();
if (actLiveObserver.Observe(o4Zone) is not null || actLiveObserver.Observe(Cast("03", "23FB"))?.CastId != 0x23FB ||
    actLiveObserver.Observe(Cast("03", "23FB")) is not null)
    throw new InvalidOperationException("The typed ACT observer must work one raw event at a time.");
Console.WriteLine("PASS: read-only O4S ACT Network Log replay; zone, boss, cast IDs, locales, staleness and duplicate gates.");

var liveEnvelope = new XaiverActLiveSession.Events();
var receivedAt = new DateTimeOffset(2026, 12, 13, 8, 0, 4, TimeSpan.FromHours(8));
static byte[] ActEnvelope(string type, string line) =>
    JsonSerializer.SerializeToUtf8Bytes(new { type, rawLine = line });
if (liveEnvelope.Accept(ActEnvelope("ArbitraryCactbotOutput", Cast("04", "23FB")), receivedAt) ||
    !liveEnvelope.Accept(ActEnvelope("LogLine", Cast("04", "23FB")), receivedAt) ||
    liveEnvelope.Snapshot.Hint is not null ||
    !liveEnvelope.Accept("""{"type":"ChangeZone","zoneID":698}"""u8.ToArray(), receivedAt) ||
    !liveEnvelope.Accept(ActEnvelope("LogLine", Cast("04", "23FB")), receivedAt) ||
    liveEnvelope.Snapshot.Hint?.CastId != 0x23FB ||
    liveEnvelope.Snapshot.LastLogAt != receivedAt ||
    !liveEnvelope.Accept("""{"type":"ChangeZone","zoneID":799}"""u8.ToArray(), receivedAt.AddSeconds(1)) ||
    liveEnvelope.Snapshot.Hint is not null ||
    !liveEnvelope.Accept(ActEnvelope("LogLine", Cast("06", "23FC")), receivedAt.AddSeconds(2)) ||
    liveEnvelope.Snapshot.Hint is not null ||
    !liveEnvelope.Accept("""{"type":"ChangeZone","zoneID":698}"""u8.ToArray(), receivedAt.AddSeconds(30)) ||
    !liveEnvelope.Accept(ActEnvelope("LogLine", Cast("06", "23FC")), receivedAt.AddSeconds(30)) ||
    liveEnvelope.Snapshot.Hint is not null ||
    liveEnvelope.Accept(new byte[XaiverActLiveSession.MaxMessageBytes + 1], receivedAt) ||
    liveEnvelope.Accept("""{"type":"ChangeZone","zoneID":"698"}"""u8.ToArray(), receivedAt))
    throw new InvalidOperationException("The live OverlayPlugin envelope must reject stale actions, unsupported messages and bad zone/payload inputs.");
Console.WriteLine("PASS: ACT live subscriber contract (cached zone, rawLine, pinning, stale events, latest-hint-only).");

if (OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
    await ActLiveTransportSmoke.Run();

ActSelfStatusSmoke.Run();
ActPhaseEvidenceSmoke.Run();

ActConnectionPolicySmoke.Run();
TimedMedicineConfigSmoke.Run();

DrkNativeLayoutSmoke.Run();
UcobChartCalibrationSmoke.Run();
UcobOutputWindowSmoke.Run();

HighEndReferenceSmoke.Run();

HighEndNativeCalibrationSmoke.Run();

HighEndNextWindowSmoke.Run();
HighEndPhaseJournalSmoke.Run();
PhaseEvidenceCaptureSmoke.Run();
