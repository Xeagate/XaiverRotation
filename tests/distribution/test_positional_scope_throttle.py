from pathlib import Path
import unittest

PVE = Path(__file__).resolve().parents[2] / "src/DalamudPlugin/PvE"


class PositionalScopeThrottle(unittest.TestCase):
    def test_new_target_releases_old_ownership_then_rechecks_safety_before_write(self):
        s = (PVE / "XaiverBossModPositionBridge.cs").read_text()
        offer = s.split("internal void Offer(", 1)[1].split("private long? ReadProviderHeadStart", 1)[0]
        order = [
            "if (owned is not null && ownedTarget != target)",
            "MayPollGoal(now, providerRetryAt, nextPoll",
            "lastPolledTarget = target;",
            "ConfigurationBlock()",
            "isSafe.InvokeFunc(actorPosition)",
            "Set(goal)",
        ]
        # Select the target-side branch after the separate idle-return path.
        targeted = offer[offer.index(order[0]):]
        self.assertEqual(sorted(targeted.index(term) for term in order), [targeted.index(term) for term in order])
        self.assertIn("providerRetryAt = now + 1000", targeted)

    def test_fallback_change_clears_old_path_and_retry_but_keeps_provider_head_start(self):
        s = (PVE / "XaiverVnavPositionalFallback.cs").read_text()
        change = s.split("if (key != nextKey)", 1)[1].split("if (manual.InvokeFunc()", 1)[0]
        self.assertIn("Clear();", change)
        self.assertIn("retryAt = 0;", change)
        self.assertIn("goalAge < providerHeadStart || now < retryAt || !safe(destination)", s)
