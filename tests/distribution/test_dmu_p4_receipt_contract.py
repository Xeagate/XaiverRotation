"""Synthetic DMU P4 evidence contract. Not part of either plugin or a live receiver."""
from dataclasses import dataclass, replace
import unittest


@dataclass(frozen=True)
class Edge:
    seq: int
    ms: int
    event: str
    target: int
    row: int
    source: int = 0
    token: int = 0
    expires: int = 0
    param: int = 0
    batch: int = 1
    instance: int = 77
    trusted_fixture: bool = False


def complete(edges, now, *, me=1, roster=tuple(range(1, 9)), manual_override=False):
    """Would a single purported batch pass? Only a verdict on evidence, never a command.

    Actors 10/11/12 represent one independently identified P4 Kefka, Neo and
    encounter helper. Tokens/instance/batch IDs are hypothetical provider facts,
    never generated from a timer, target ID or the index of a status row.
    """
    if not edges or manual_override or len(set(roster)) != 8 or me not in roster or len(roster) != 8:
        return False
    if any(p <= 0 or p in (10, 11, 12) for p in roster):
        return False
    phase = finished = False
    truth = None
    assignments = {}
    removed, effects, sequences, tokens = set(), set(), set(), set()
    seq, ms, deadline, last_truth, grace_start = 0, 0, None, None, None
    for e in edges:
        if (not e.trusted_fixture or e.instance != 77 or e.batch != 1
                or e.seq <= seq or not ms <= e.ms <= now):
            return False
        seq, ms = e.seq, e.ms
        if e.event == "phase":
            if phase or (e.target, e.source, e.row) != (10, 10, 49884):
                return False
            phase = True
        elif not phase:
            return False
        elif e.event == "truth":
            if e.target != 11 or e.source not in (0, 11) or e.row != 2056 or e.param not in (1121, 1122) or last_truth is not None:
                return False
            truth, last_truth = e.param == 1122, ms
        elif e.event == "cast_finish":
            if (finished or last_truth is None or ms <= last_truth or removed or effects
                    or (e.target, e.source, e.row) != (11, 11, 47892)):
                return False
            finished = True
        elif e.event == "assignment":
            if (last_truth is None or not last_truth < ms <= last_truth + 11000 or e.target not in roster
                    or e.target in assignments or e.token <= 0 or e.token in tokens or e.expires <= ms
                    or e.row not in (5544, 5545, 5546) or e.source not in (0, 11)
                    or removed or effects):
                return False
            # A bounded expiry spread checks consistency, never proves identity.
            tokens.add(e.token)
            assignments[e.target] = e
            deadline = min(x.expires for x in assignments.values())
            if max(x.expires for x in assignments.values()) - deadline > 500:
                return False
        elif e.event in ("normal_loss", "primary_effect"):
            if not finished or len(assignments) != 8 or e.target not in assignments:
                return False
            a = assignments[e.target]
            if not a.expires - 1000 <= ms <= deadline + 1500:
                return False
            if e.event == "normal_loss":
                if (a.row != 5546 or e.row != a.row or e.token != a.token
                        or e.source != a.source or e.target in removed):
                    return False
                removed.add(e.target)
            else:
                expected = {5544: 47896 if truth else 47897, 5545: 47898 if truth else 47899}
                if (e.source != 12 or e.row != expected.get(a.row) or e.param != 0
                        or e.token <= 0 or e.token in sequences or e.target in effects):
                    return False
                sequences.add(e.token)
                effects.add(e.target)
            if len(removed) == len(effects) == 4:
                grace_start = ms
        else:
            # Includes actor loss, overwritten status, death, manual change and timeout.
            return False
    return bool(truth and me in removed and grace_start is not None
                and grace_start + 120 <= now <= deadline + 1500)


def fixture():
    rows = [Edge(1, 100, "phase", 10, 49884, 10), Edge(2, 200, "truth", 11, 2056, param=1122)]
    for i, row in enumerate((5546, 5546, 5546, 5546, 5544, 5545, 5544, 5545)):
        rows.append(Edge(3+i, 300+i, "assignment", i+1, row, 0, 101+i, 10000))
    for i in range(4):
        rows.append(Edge(11+i, 9990+i, "normal_loss", i+1, 5546, 0, 101+i))
    for i in range(4):
        rows.append(Edge(15+i, 10000+i, "primary_effect", i+5, (47896, 47898)[i%2], 12, 301+i))
    rows.insert(10, Edge(11, 9210, "cast_finish", 11, 47892, 11))
    return [replace(e, seq=i, trusted_fixture=True) for i, e in enumerate(rows, 1)]


class DmuP4ReceiptContract(unittest.TestCase):
    def test_only_complete_fixture_after_guard_period(self):
        f = fixture()
        self.assertTrue(complete(f, 10123))
        self.assertFalse(complete(f, 10122))
        self.assertFalse(complete(f, 11501))
        for i in range(len(f)):
            with self.subTest(missing=i):
                self.assertFalse(complete(f[:i] + f[i+1:], 10400))

    def test_wrong_player_order_source_and_overlapping_batches(self):
        f = fixture()
        for i, changes in [
            (0, dict(source=11)), (1, dict(target=10)), (1, dict(source=10)), (1, dict(param=1121)), (1, dict(param=97)),
            (2, dict(ms=200)), (2, dict(ms=400)), (3, dict(token=101)), (3, dict(target=1)),
            (4, dict(expires=10501)), (5, dict(source=77)), (10, dict(source=10)), (10, dict(row=49884)), (11, dict(seq=10)),
            (11, dict(event="status_disappeared")), (11, dict(event="overwritten")),
            (11, dict(batch=2)), (11, dict(instance=78)), (11, dict(token=201)),
            (11, dict(target=2)), (11, dict(source=11)), (11, dict(ms=7000)),
            (11, dict(trusted_fixture=False)), (15, dict(source=10)), (15, dict(row=47897)),
            (15, dict(param=1)), (16, dict(token=301)), (17, dict(target=5)),
        ]:
            with self.subTest(index=i, values=changes):
                self.assertFalse(complete(f[:i] + [replace(f[i], **changes)] + f[i+1:], 10400))
        self.assertFalse(complete(f, 10400, me=5))
        self.assertFalse(complete(f, 10400, roster=(1, 1, 2, 3, 4, 5, 6, 7)))
        overlap = replace(f[2], seq=11, ms=312, batch=2, token=110, expires=30000)
        tail = [replace(e, seq=e.seq + 1) for e in f[10:]]
        self.assertFalse(complete(f[:10] + [overlap] + tail, 10400))

    def test_same_public_observation_can_hide_a_different_status_lifecycle(self):
        # A target and a status ID cannot distinguish replacement from a true
        # expiration, even if the caller also knows the original source/time.
        def observed_loss(edge):
            return edge.ms, edge.row, edge.source, edge.target

        f = fixture()
        original = f[11]
        for other in (replace(original, token=999), replace(original, event="overwritten"),
                      replace(original, batch=2), replace(original, instance=78)):
            self.assertEqual(observed_loss(original), observed_loss(other))
            self.assertTrue(complete(f, 10400))
            self.assertFalse(complete(f[:11] + [other] + f[12:], 10400))

    def test_no_recovery_from_timeout_or_loss_of_authority(self):
        f = fixture()
        for event in ("death", "timeout", "target_override", "phase_exit", "source_lost", "wipe"):
            with self.subTest(event=event):
                self.assertFalse(complete(f + [Edge(20, 10100, event, 1, 0, trusted_fixture=True)], 10400))
        self.assertFalse(complete(f, 10400, manual_override=True))
        self.assertFalse(complete(f[:11], 11500))
