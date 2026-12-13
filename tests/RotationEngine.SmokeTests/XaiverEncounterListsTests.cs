using static XaiverRotation.Engine.XaiverEncounterLists;

namespace XaiverRotation.SmokeTests;

internal static class XaiverEncounterListsTests
{
    internal static void Run()
    {
        static void Check(bool valid, string check)
        {
            if (!valid) throw new InvalidOperationException("Encounter lists: " + check);
        }
        var all = Enum.GetValues<Category>();
        Check(all.Length == 8 && all.Count(IsStatus) == 4, "eight independent categories");
        foreach (var kind in all)
        {
            var ids = Defaults(kind);
            Check(ids.Length > 0 && ids.All(x => x != 0) && ids.Distinct().Count() == ids.Length, "starter set");
            ids[0] = 0;
            Check(Defaults(kind)[0] > 0, "reset isolates edits");
        }
        Check(Defaults(Category.Priority).SequenceEqual(new uint[] { 1384, 5546 }), "bomb IDs not instructions");
        Check(IsStatus(Category.Dispellable) && !IsStatus(Category.StopCast), "domains");
        Check(Matches(" 炸彈 ", 5546, "加速度炸彈") && Matches("546", 5546, "測試") &&
            Matches("bomb", 1, "Bomb") && !Matches("2", 1, "Bomb"), "search");
        var idsBefore = new uint[] { 1384 };
        var idsAfter = Merge(idsBefore, "[ 5546, 1384, 5546 ]", id => id is 1384 or 5546);
        Check(idsAfter != null && idsAfter.SequenceEqual(new uint[] { 1384, 5546 }), "dedup");
        foreach (var invalid in new string?[] { null, "", "[]", "null", "{}", "[[1]]", "[0]", "[-1]",
            "[1.5]", "[true]", "[4294967296]", "[\"1\"]", "[1,2,]", "url", "[1,2,3]", new string(' ', 65537) })
            Check(Merge(idsBefore, invalid, id => id != 3) == null, "invalid ID or format");
        Check(Merge(Enumerable.Range(1, Limit).Select(i => (uint)i), "[8192]", _ => true) == null, "bound");
        Check(Merge(idsBefore, "[5546, 999]", id => id == 5546) == null && idsBefore.Length == 1 &&
            idsBefore[0] == 1384, "unknown row leaves saved IDs intact");
        Console.WriteLine("PASS: status and hostile cast watch lists, bounded clipboard IDs, search and reset.");
    }
}
