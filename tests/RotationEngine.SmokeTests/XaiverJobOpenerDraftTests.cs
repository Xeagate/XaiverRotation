using System.Text.Json;
using System.Text.Json.Nodes;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverJobOpenerDraftTests
{
    internal static void Run()
    {
        var selection = new XaiverJobWorkspaceSelection();
        selection.Observe(21);
        Require(selection.Selected == 21, "Opening this page follows the live Warrior.");
        selection.Browse(19);
        selection.Observe(21);
        Require(selection.Selected == 19, "Browsing Paladin stays possible until a genuine job change.");
        selection.Observe(0);
        selection.Observe(8);
        Require(selection.Selected == 19, "Temporary absence or an unsupported job cannot replace a read-only job selection.");
        selection.Observe(30);
        Require(selection.Selected == 30, "Actually switching to Ninja updates the selected job at once.");
        selection.Browse(19);
        selection.FollowOnNextView();
        selection.Observe(0);
        selection.Observe(30);
        Require(selection.Selected == 30, "Re-entry picks the live job once the actor is available.");
        foreach (var entry in XaiverRoleLab.Jobs)
        {
            selection.Observe(entry.Row);
            Require(selection.Selected == entry.Row, "All supported jobs follow live job switches.");
        }

        foreach (var job in XaiverRoleLab.Jobs)
        {
            var draft = XaiverJobOpenerDraft.Create(job.Row, job.Code);
            var plan = draft.Validate();
            Require(plan.Job == job.Row && !plan.ExecutesOpener, "A supported job needs its own inactive opener draft.");
        }

        // Picker writes a numeric row even when the displayed name is translated or reused.
        var pickerDraft = XaiverJobOpenerDraft.Create(19, "騎士");
        AddGcd(pickerDraft, "舊名稱", 9);
        var pickerGcd = (JsonObject)((JsonArray)pickerDraft.Root["opener"]!)[0]!;
        pickerGcd["self"] = false;
        var pickerWeave = new JsonObject { ["name"] = "舊插技", ["offsetSeconds"] = .7, ["self"] = true };
        pickerGcd["weaves"] = new JsonArray(pickerWeave);
        var pickerCountdown = new JsonObject { ["name"] = "物品", ["secondsRemaining"] = 4, ["itemId"] = 100, ["hq"] = true };
        ((JsonArray)pickerDraft.Root["countdown"]!).Add(pickerCountdown);
        Require(XaiverJobOpenerDraft.ApplySkillSelection(pickerGcd, XaiverOpenerSkillSlot.Gcd, 9, "快速劍") &&
            XaiverJobOpenerDraft.ApplySkillSelection(pickerWeave, XaiverOpenerSkillSlot.Weave, 20, "戰逃反應") &&
            XaiverJobOpenerDraft.ApplySkillSelection(pickerCountdown, XaiverOpenerSkillSlot.Countdown, 7384, "Holy Spirit"),
            "A selection writes the localized cue and numeric action identity.");
        Require(!XaiverJobOpenerDraft.ApplySkillSelection(pickerGcd, XaiverOpenerSkillSlot.Gcd, 1_000_000, "Invalid") &&
            !XaiverJobOpenerDraft.ApplySkillSelection(pickerGcd, XaiverOpenerSkillSlot.Gcd, 15, " "),
            "Invalid choices must not overwrite a valid selection.");
        var roundTrip = XaiverJobOpenerDraft.Open(19, XaiverJobOpenerDraft.Serialize(19, pickerDraft));
        var roundGcd = roundTrip.Root["opener"]![0]!;
        var roundWeave = roundGcd["weaves"]![0]!;
        var roundCountdown = roundTrip.Root["countdown"]![0]!;
        Require(roundGcd["actionId"]!.GetValue<uint>() == 9 && roundGcd["gcd"]!.GetValue<string>() == "快速劍" &&
            roundGcd["gcdSeconds"]!.GetValue<double>() == 2.5 && !roundGcd["self"]!.GetValue<bool>() &&
            roundWeave["actionId"]!.GetValue<uint>() == 20 && roundWeave["offsetSeconds"]!.GetValue<double>() == .7 &&
            roundWeave["self"]!.GetValue<bool>() && roundCountdown["actionId"]!.GetValue<uint>() == 7384 &&
            roundCountdown["itemId"] is null && roundCountdown["hq"] is null && !roundTrip.Validate().ExecutesOpener,
            "Selecting a skill preserves timing, targeting, and inactive drafts; a countdown cannot also be an item.");
        Require(XaiverJobOpenerDraft.ApplySkillSelection(pickerWeave, XaiverOpenerSkillSlot.Weave, 0, "") &&
            pickerWeave["actionId"] is null && pickerWeave["offsetSeconds"]!.GetValue<double>() == .7,
            "Clearing a skill leaves the draft row and timing intact.");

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
        foreach (var job in XaiverRoleLab.Jobs)
            Require(XaiverJobOpenerProfiles.Get(null, job.Row) == XaiverJobOpenerProfile.BuiltIn &&
                XaiverJobOpenerProfiles.Get(new Dictionary<uint, XaiverJobOpenerProfile>(), job.Row) == XaiverJobOpenerProfile.BuiltIn,
                "Every supported job must initially use exactly its built-in rotation.");

        var config = new JsonObject
        {
            ["SelectedOpenerProfileByJob"] = new JsonObject { ["19"] = 1, ["30"] = 0 },
            ["OpenerDraftsByJob"] = new JsonObject { ["30"] = saved[nin] },
            ["AlternateOpenerDraftsByJob"] = new JsonObject { ["19"] = XaiverJobOpenerDraft.Serialize(pld, reopened) },
        };
        var durable = JsonNode.Parse(config.ToJsonString())!.AsObject();
        var current = durable["PreferredJobOpenerProfileByJob"]?.Deserialize<Dictionary<uint, XaiverJobOpenerProfile>>();
        Require(XaiverJobOpenerProfiles.Get(current, pld) == XaiverJobOpenerProfile.BuiltIn &&
            XaiverJobOpenerProfiles.Get(current, nin) == XaiverJobOpenerProfile.BuiltIn &&
            Gcd(XaiverJobOpenerDraft.Open(nin, durable["OpenerDraftsByJob"]!["30"]!.GetValue<string>())) == "雙刃旋" &&
            XaiverJobOpenerDraft.Preferences(XaiverJobOpenerDraft.Open(pld, durable["AlternateOpenerDraftsByJob"]!["19"]!.GetValue<string>())) == (true, 1750),
            "Legacy selection indices should not override the built-in default or destroy either saved draft and its preferences.");

        durable["PreferredJobOpenerProfileByJob"] = JsonSerializer.SerializeToNode(new Dictionary<uint, XaiverJobOpenerProfile>
        {
            [nin] = XaiverJobOpenerProfile.Main,
            [pld] = XaiverJobOpenerProfile.Alternate,
            [mch] = (XaiverJobOpenerProfile)99,
        });
        current = JsonNode.Parse(durable.ToJsonString())!["PreferredJobOpenerProfileByJob"]!.Deserialize<Dictionary<uint, XaiverJobOpenerProfile>>();
        Require(XaiverJobOpenerProfiles.Get(current, nin) == XaiverJobOpenerProfile.Main &&
            XaiverJobOpenerProfiles.Get(current, pld) == XaiverJobOpenerProfile.Alternate &&
            XaiverJobOpenerProfiles.Get(current, mch) == XaiverJobOpenerProfile.BuiltIn,
            "Explicit per-job choices must survive reloading; invalid preferences fall back to built-in.");
        current![pld] = XaiverJobOpenerProfile.BuiltIn;
        Require(XaiverJobOpenerProfiles.Get(current, pld) == XaiverJobOpenerProfile.BuiltIn &&
            XaiverJobOpenerProfiles.Get(current, nin) == XaiverJobOpenerProfile.Main &&
            durable["AlternateOpenerDraftsByJob"]!["19"]!.GetValue<string>() == config["AlternateOpenerDraftsByJob"]!["19"]!.GetValue<string>(),
            "Returning one job to built-in must not overwrite its draft or another job's selection.");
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
