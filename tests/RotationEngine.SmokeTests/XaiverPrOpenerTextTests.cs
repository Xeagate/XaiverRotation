using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverPrOpenerTextTests
{
    internal static void Run()
    {
        const string sample = """
            using System.Collections.Generic;
            using PromeRotation.Core;
            namespace Demo;
            public class Mch : IOpener
            {
                public string OpenerName => "測試起手";
                public List<PAction> InCombatSequence => new()
                {
                    new PAction(16500, ActionType.Gcd, ActionTargetType.Target) { RequiresVerification = true },
                    new PAction(36979, ActionType.OffGcd, ActionTargetType.Target),
                    new PAction(7414, ActionType.OffGcd, ActionTargetType.Self),
                    new PAction(16498, ActionType.Gcd, ActionTargetType.Target),
                };
                public void InitializeCountdown(CountDownHandler countdownHandler)
                {
                    var 整備 = new PAction(2876, ActionType.OffGcd, ActionTargetType.Self);
                    countdownHandler.AddAction(4500, 整備);
                    countdownHandler.AddAction(400, new PAction(25788, ActionType.Gcd, ActionTargetType.Target));
                }
            }
            """;
        var result = XaiverPrOpenerText.Parse(sample, 2.5);
        var draft = result.Draft;
        if (result.GcdCount != 2 || result.WeaveCount != 2 || result.CountdownCount != 2 ||
            result.VerificationCount != 1 || draft.Validate().ExecutesOpener)
            throw new Exception("The text importer must generate hints-only typed data and retain foreign verification metadata.");
        var rows = (JsonArray)draft.Root["opener"]!;
        var expected = new uint[] { 16500, 16498 };
        if (!rows.Select(row => row!["actionId"]!.GetValue<uint>()).SequenceEqual(expected) ||
            rows[0]!["weaves"]![1]!["self"]!.GetValue<bool>() != true ||
            rows[0]!["importRequiresVerification"]!.GetValue<bool>() != true)
            throw new Exception("The text importer changed GCD or insertion order, target, or verification marker.");
        var countdown = draft.Validate().Countdown;
        if (!countdown.Select(row => row.RemainingMs).SequenceEqual(new long[] { 4500, 400 }))
            throw new Exception("Countdown timestamps changed during text import.");

        Reject(() => XaiverPrOpenerText.Parse(sample, 1.5), "最多容納");
        Reject(() => XaiverPrOpenerText.Parse(sample.Replace("4500", "0"), 2.5), "倒數毫秒");
        Reject(() => XaiverPrOpenerText.Parse(sample.Replace("2876, ActionType.OffGcd, ActionTargetType.Self",
            "2876, ActionType.OffGcd, ActionTargetType.Target"), 2.5), "倒數只接受");
        Reject(() => XaiverPrOpenerText.Parse("new PAction(36979, ActionType.OffGcd, ActionTargetType.Target),", 2.5), "0G");
        Reject(() => XaiverPrOpenerText.Parse(sample.Replace("new PAction(16500", "new PAction(FindSkill()"), 2.5), "整數常值");
        Reject(() => XaiverPrOpenerText.Parse(sample.Replace("RequiresVerification", "Priority"), 2.5), "RequiresVerification");
        Reject(() => XaiverPrOpenerText.Parse(sample + "\nSystem.Console.WriteLine(1);", 2.5), "未支援");
        Console.WriteLine("PASS: static PR-style opener read, ordered GCD/weave and exact countdown data, explicitly blocked unsupported statements.");
    }

    private static void Reject(Action run, string message)
    {
        try { run(); }
        catch (FormatException ex) when (ex.Message.Contains(message, StringComparison.Ordinal)) { return; }
        throw new Exception($"Expected a static opener validation error containing '{message}'.");
    }
}
