using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverJobOpenerDraftTests
{
    internal static void Run()
    {
        foreach (var job in XaiverRoleLab.Jobs)
        {
            var draft = XaiverJobOpenerDraft.Create(job.Row, job.Code);
            var plan = draft.Validate();
            Require(plan.Job == job.Row && !plan.ExecutesOpener, "A supported job needs its own inactive opener draft.");
        }

        const uint nin = 30, mch = 31;
        var ninja = XaiverJobOpenerDraft.Create(nin, "忍者");
        var machinist = XaiverJobOpenerDraft.Create(mch, "機工士");
        AddGcd(ninja, "雙刃旋", 2240);
        AddGcd(machinist, "分裂彈", 2866);
        var saved = new Dictionary<uint, string>
        {
            [nin] = XaiverJobOpenerDraft.Serialize(nin, ninja),
            [mch] = XaiverJobOpenerDraft.Serialize(mch, machinist),
        };
        var ninRow = (JsonObject)((JsonArray)ninja.Root["opener"]!)[0]!;
        ninRow["gcd"] = "未儲存的修改";
        Require(Gcd(XaiverJobOpenerDraft.Open(nin, saved[nin])) == "雙刃旋" &&
            Gcd(XaiverJobOpenerDraft.Open(mch, saved[mch])) == "分裂彈",
            "Switching professions or editing an unsaved draft must not alter saved copies.");
        Throws(() => XaiverJobOpenerDraft.Open(nin, saved[mch]));
        Throws(() => XaiverJobOpenerDraft.Open(nin, XaiverTimelineDraft.NewPtl().ToJson()));
        Throws(() => XaiverJobOpenerDraft.Open(nin, XaiverTimelineDraft.NewOpener().ToJson()));
        Throws(() => XaiverJobOpenerDraft.Create(0, "登出"));
        Throws(() => XaiverJobOpenerDraft.Create(8, "工匠"));

        ninja.Root["executeOpener"] = true;
        Throws(() => XaiverJobOpenerDraft.Serialize(nin, ninja));
        ninja.Root["executeOpener"] = false;
        ninRow["gcdSeconds"] = 0;
        Throws(() => XaiverJobOpenerDraft.Serialize(nin, ninja));
        Require(!XaiverJobOpenerDraft.Open(mch, saved[mch]).Validate().ExecutesOpener,
            "A valid saved draft must not become executable after another draft fails validation.");
        const uint pld = 19;
        var main = XaiverJobOpenerDraft.Create(pld, "騎士");
        var alternate = XaiverJobOpenerDraft.Create(pld, "騎士");
        Require(XaiverJobOpenerDraft.Preferences(main) == (false, 1500), "Legacy drafts must default to inactive and 1500 ms.");
        XaiverJobOpenerDraft.SetPreferences(main, true, 1750);
        var potion = XaiverJobOpenerDraft.AddQuickCountdown(main, potion: true);
        potion["itemId"] = 100; // Test fixture, not a default potion ID.
        potion["hq"] = true;
        var skill = XaiverJobOpenerDraft.AddQuickCountdown(main, potion: false);
        skill["name"] = "神聖幕簾";
        skill["actionId"] = 3540;
        Require(ReferenceEquals(skill, XaiverJobOpenerDraft.AddQuickCountdown(main, potion: false)),
            "Revisiting a quick control must not duplicate countdown entries.");
        XaiverJobOpenerDraft.ApplyPrecastLead(main);
        var reopened = XaiverJobOpenerDraft.Open(pld, XaiverJobOpenerDraft.Serialize(pld, main));
        Require(XaiverJobOpenerDraft.Preferences(reopened) == (true, 1750),
            "Explicitly saved opener options must round-trip.");
        Require(XaiverTimelineDraft.Seconds(XaiverJobOpenerDraft.QuickCountdown(reopened, false), "secondsRemaining") == 1.75 &&
            XaiverTimelineDraft.Text(XaiverJobOpenerDraft.QuickCountdown(reopened, true), "itemId") == "100" &&
            reopened.Validate().Countdown.Count == 2 && !reopened.Validate().ExecutesOpener,
            "Quick controls edit real countdown rows without enabling execution.");
        Require(XaiverJobOpenerDraft.Preferences(alternate) == (false, 1500) &&
            XaiverJobOpenerDraft.QuickCountdown(alternate, false) is null,
            "Changing the primary profile must not modify a fresh alternate profile.");
        XaiverJobOpenerDraft.SetPreferences(main, false, -1);
        Require(XaiverJobOpenerDraft.Preferences(main) == (false, 51), "Invalid leading time is clamped above the safe minimum.");
        Console.WriteLine("PASS: 21 job-scoped opener drafts; isolated save/load, scope and validation.");
    }

    private static void AddGcd(XaiverTimelineDraft draft, string name, uint id) =>
        ((JsonArray)draft.Root["opener"]!).Add(new JsonObject
        {
            ["gcd"] = name, ["gcdSeconds"] = 2.5, ["actionId"] = id,
        });

    private static string Gcd(XaiverTimelineDraft draft) =>
        XaiverTimelineDraft.Text(((JsonArray)draft.Root["opener"]!)[0] as JsonObject, "gcd");

    private static void Throws(Action run)
    {
        try { run(); }
        catch (FormatException) { return; }
        throw new InvalidOperationException("Expected the editable opener to reject invalid or unsafe input.");
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
