using System.Text.Json.Nodes;
using XaiverRotation.Engine;
using Preview = XaiverRotation.Engine.XaiverMachinistTimelineGaugePreview;

namespace XaiverRotation.SmokeTests;

internal static class XaiverMachinistTimelineGaugePreviewTests
{
    public static void Run()
    {
        var gauge = new Preview.Gauge(70, 90, false, false, true, 2);
        Check(Preview.Project(17209, gauge) == new Preview.Result(70, 90, 0, 0), "free Hypercharge changes neither gauge");
        Check(Preview.Project(17209, gauge with { FreeHypercharge = false }) == new Preview.Result(20, 90, 0, 0), "normal Hypercharge spends 50 Heat only");
        Check(Preview.Project(17209, gauge with { FreeHypercharge = false, Heat = 49 }) is null, "insufficient Heat is not a result");
        Check(Preview.Project(17209, gauge with { Heat = 49 }) == new Preview.Result(49, 90, 0, 0), "free branch needs no Heat");
        Check(Preview.Project(17209, gauge with { FreeHypercharge = null }) is null, "unconfirmed proc does not pick a branch");
        Check(Preview.Project(17209, gauge with { Overheated = true }) is null, "existing Overheat prevents a second activation now");
        Check(Preview.Project(16501, gauge) == new Preview.Result(70, 0, 0, 0), "Queen spends all Battery");
        Check(Preview.Project(16501, gauge with { Battery = 49 }) is null, "Queen requires 50");
        Check(Preview.Project(16501, gauge with { RobotActive = true }) is null, "active Queen is not another deployment");
        Check(Preview.Project(16500, gauge) == new Preview.Result(70, 100, 0, 10), "Anchor caps and displays overflow");
        Check(Preview.Project(7413, gauge with { Heat = 98 }) == new Preview.Result(100, 100, 3, 0), "confirmed finisher gains both gauges");
        Check(Preview.Project(7413, gauge with { ComboStep = 0 }) == new Preview.Result(70, 90, 0, 0), "off-combo finisher earns no combo gain");
        Check(Preview.Project(7413, gauge with { ComboStep = null }) is null, "unconfirmed combo not projected");
        Check(Preview.Project(16498, gauge) == new Preview.Result(70, 90, 0, 0), "Drill does not generate Battery");
        Check(Preview.Project(999999, gauge) is null, "unknown row unavailable");
        Check(Preview.Project(16500, gauge with { Battery = 101 }) is null, "reject bad snapshot");
        JsonObject N(string source) => JsonNode.Parse(source)!.AsObject();
        Check(Preview.SingleLiveAction(N("""{"Actions":[{"Type":"joboptions","JobId":31}]}""")) == 0, "an options-only node does not invent an action");
        Check(Preview.SingleLiveAction(N("""{"Actions":[{"Type":"queueskill","ActionId":16501},{"Type":"joboptions","JobId":31}]}""")) == 0, "legacy skill hints never drive the gauge preview");
        Check(Preview.SingleLiveAction(N("""{"Actions":[{"Type":"queueaction","JobId":31,"ActionId":16501},{"Type":"joboptions","JobId":31}]}""")) == 16501, "options and one explicit skill share the node's projection");
        Check(Preview.SingleLiveAction(N("""{"Actions":[{"Type":"queueaction","JobId":31,"ActionId":16501},{"Type":"forceaction","JobId":31,"ActionId":17209}]}""")) == 0, "more than one action means no shared projection");
        Check(Preview.SingleLiveAction(N("""{"Actions":[{"Type":"queueaction","JobId":31,"ActionId":16501,"Enabled":false},{"Type":"forceaction","JobId":31,"ActionId":17209}]}""")) == 17209, "disabled actions are not the preview source");
        Check(Preview.SingleLiveAction(N("""{"Action":{"Type":"forceaction","ActionId":17209}}""")) == 0, "live bindings need an explicit job");
        Check(Preview.SingleLiveAction(N("""{"Action":{"Type":"forceaction","JobId":23,"ActionId":17209}}""")) == 0, "another job is not read as Machinist");
    }

    private static void Check(bool ok, string meaning)
    {
        if (!ok) throw new InvalidOperationException("MCH timeline gauge projection: " + meaning);
    }
}
