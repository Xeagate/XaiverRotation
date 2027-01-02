# Native ranged GCD queue audit
Source-extract the live adapter's actual ordinary candidate calls and window
order, use its actual readiness/proc/window helpers and the real engine
selector and ordinary native shared queue implementation. Minimal pinned row
metadata is from the same source-pinned Action table used by
NativeSharedQueueAudit (no full sheet is redistributed). Native game responses,
gauge scenarios, actor/target, and timers are deterministic mocks, not game
observations.

Run the candidate regression with the .NET 10 SDK:

```sh
python3 tests/NativeRangedGcdQueue.SmokeTests/run.py dotnet
```

For the old-state reproduction supply a separate clean ffe52a34 (.475) checkout:

```sh
python3 tests/NativeRangedGcdQueue.SmokeTests/run.py dotnet --baseline-root /path/to/475 --old
```

At 0.30s shared recast remaining and a 0.35s prequeue preference, the old
ordinary candidate calls sample before the native queue opens, selecting
nothing for all seven fixtures even though their normal native-ready frame
chooses a legal GCD. The six ordinary cases now retain their exact expected
action under the shared queue; the Standard Step case retains priority without
native early submission or filler replacement. Committed dance steps/finish
are separately extracted and remain on their exact native-ready route.

## Persistent observed-GCD sequence (.483)
The existing CI command also runs 36 added checks over nine explicitly
advanced GCD observations (BRD Burst Shot → Refulgent Arrow → Burst Shot →
Refulgent Arrow; DNC Cascade → Fountain → Reverse Cascade → Cascade →
Fountain). It reuses the same mock actor, target, ActionManager and actual
`XaiverOrdinaryGcdQueueReceipt`, rather than constructing a new receipt
for each asserted GCD. A new mocked recast observation must clear the old
receipt, the actual selector must choose the expected exact row, native
preflight must permit it, and a second poll during the same GCD must not
submit again.

The test exercises the actual extracted ordinary/proc selection and real
shared queue/receipt methods. Native observations, proc availability and
combo advancement are supplied by the mock; the test does not send a game
action, observe hit effects, emulate every job gauge, or prove an entire
opening-to-120s combat timeline. The combined .483 route result is 292/292
(previous route/scope coverage 256 plus 36 new sequence checks). No new CI
step is required or added.
