using System.Text.Json;
using XaiverRotation.Engine;

namespace XaiverRotation.SmokeTests;

internal static class XaiverBundledUcobConsentTests
{
    public static void Run()
    {
        const string source = """
            {"Meta":{"JobId":19,"TerritoryId":733},"xaiverRaidPreview":"ucob-observed-raid-v1",
             "xaiverUcobPldStMitigation":4,"xaiverRaidBindings":[{"TriggerActionId":9964,"RequireObservedBoss":true,
                "Action":{"Type":"queueaction","ActionId":3540,"JobId":19}}]}
            """;
        const ulong player = 222;
        var digest = new string('A', 64);
        var given = new XaiverBundledUcobConsent(player, digest); // Explicit built-in button wrote the preference.
        var restored = JsonSerializer.Deserialize<XaiverBundledUcobConsent>(JsonSerializer.Serialize(given));
        var ctx = new XaiverTimelineContext(9, 19, 733);
        static void Check(bool ok, string text) { if (!ok) throw new Exception(text); }
        Check(restored == given && !default(XaiverBundledUcobConsent).Matches(player, digest, true),
            "Consent must round trip through storage but default disabled.");
        bool Can(XaiverTimelineContext c, bool inCombat = false) =>
            restored.CanRestore(player, digest, builtIn: true, c, inCombat, training: false);

        Check(!Can(ctx with { Territory = 999 }) && !Can(ctx with { Job = 31 }) && !Can(ctx with { Actor = 0 }) &&
              !Can(ctx, true) && Can(ctx), "Save may be made outside, but runtime restore requires exact idle scope.");
        Check(!restored.CanRestore(player, new string('F', 64), true, ctx, false, false) &&
            !restored.CanRestore(player + 1, digest, true, ctx, false, false) &&
            !restored.CanRestore(player, digest, false, ctx, false, false) &&
            !restored.CanRestore(player, digest, true, ctx, false, true),
            "No transfer to changed bundle, different player, external file or training.");

        var restarted = new XaiverTimelinePlayback();
        restarted.Load(XaiverTimelinePlan.Parse(source));
        if (Can(ctx, true)) restarted.EnableUcobPldStAutoMitigation(ctx, true);
        restarted.Observe(ctx, true, 100);
        Check(!restarted.InProgress, "Client restarted midfight must not catch up.");
        if (Can(ctx)) restarted.EnableUcobPldStAutoMitigation(ctx, false);
        restarted.Observe(ctx, false, 200);
        restarted.Observe(ctx, true, 220);
        Check(restarted.InProgress && restarted.IsUcobPldStAutoMitigation && restarted.Elapsed == 0,
            "Persisted exact consent should run on next fresh edge without UI state.");
        restarted.OnDutyWipe(allowAutoHintRetry: true, allowScopedMitigationRetry: true);
        restarted.Observe(ctx, true, 250);
        Check(!restarted.InProgress && restarted.IsUcobPldStAutoMitigation, "Wipe with stale combat flag cannot restart.");
        restarted.Observe(ctx, false, 300);
        restarted.Observe(ctx, true, 320);
        Check(restarted.InProgress && restarted.Elapsed == 0, "Native wipe should rearm on next real fresh edge.");

        restarted.Observe(ctx with { Job = 31 }, true, 400);
        Check(!restarted.IsAutoFollowEnabled && Can(ctx), "Job transition cancels runtime; retained grant may resume only in exact scope.");
        restored = default; // User used unload, external replacement or explicit cancellation.
        restarted.Unload();
        Check(!Can(ctx) && restarted.Plan is null && restarted.NextLiveSkill() == null,
            "Unloading with cleared consent must not restore even while eligible.");
    }
}
