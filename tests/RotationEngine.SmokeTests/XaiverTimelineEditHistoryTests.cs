using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverTimelineEditHistoryTests
{
    internal static void Run()
    {
        var history = new XaiverTimelineEditHistory();
        history.Record("a");
        history.Record("ab", 42);
        history.Record("abc", 42);
        history.EndGroup();
        history.Record("draft replacement");
        if (history.Undo() != "abc" || history.Undo() != "a" || history.CanUndo ||
            history.Redo() != "abc" || history.Redo() != "draft replacement" || history.CanRedo)
            throw new Exception("Undo must group a field edit and preserve document replacements.");

        history.Undo();
        history.Record("new branch");
        if (history.CanRedo || history.Undo() != "abc")
            throw new Exception("A new edit must drop the old redo branch.");

        history.Record(new string('x', XaiverTimelinePlan.MaxJsonChars + 1));
        if (!history.CanUndo || history.Undo() != "abc" || history.CanRedo)
            throw new Exception("An oversized draft must not erase the previous recoverable snapshot.");

        var recent = Guid.NewGuid();
        var binding = new XaiverTimelineEditHistory();
        binding.Record("existing draft");
        binding.Record("opened recent", recentId: recent);
        binding.Record("edited recent", recentId: recent);
        if (binding.Undo() != "opened recent" || binding.CurrentRecentId != recent ||
            binding.Undo() != "existing draft" || binding.CurrentRecentId.HasValue ||
            binding.Redo() != "opened recent" || binding.CurrentRecentId != recent)
            throw new Exception("Undo/redo must restore the association of a recent-list draft, not overwrite another row.");

        for (var i = 0; i < 70; i++) history.Record($"step {i}");
        var count = 0;
        while (history.Undo() is not null) count++;
        if (count != 50) throw new Exception("Timeline undo must retain only the last 50 changes.");
    }
}
