# RDM classless priority audit
Uses the actual extracted case35 GCD selector and its real helper methods,
with a deterministic native mock and the source-pinned native shared queue
admission matrix from NativeSharedQueueAudit. No actual game send.
At 0.30s shared GCD remaining, original .475 admitted Verfire/Verthunder II
while the actual next native-ready GCD should be Grand Impact/paid or free
Enchanted Riposte/Enchanted Moulinet. Candidate reserves the legal classless
priority without sending, then recomputes on actual native handoff. Existing
committed combo remains protected and Acceleration is still a distinct effect.
Run with `python3 tests/NativeRdmPriorityQueue.SmokeTests/run.py dotnet`.
To reproduce old behavior use the initial 16-case fixture in the old audit
log or run against the ffe52a34 checkout with `--baseline-root /path/to/475 --old`.
