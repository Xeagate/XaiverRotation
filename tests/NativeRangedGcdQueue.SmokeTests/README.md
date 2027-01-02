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
