# Exact stock-BMR Pyretic morph hold

This offline test links the real extracted `Plugin.BmrMechanicBlocksSubmission`,
`XaiverStockBmrActionHold`, the exact provider route and pinned game Action
identities. The supplied provider is read-only deterministic IPC, not a live
game. No action submission, movement, retarget, IPC writes or cast cancellation.

Pinned public source tables:
- https://raw.githubusercontent.com/xivapi/ffxiv-datamining/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv
  (Git blob `515b673829eedcefb61a2f1a9439393c9890ae5a`).
- https://raw.githubusercontent.com/xivapi/ffxiv-datamining/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/ClassJobCategory.csv
  (Git blob `19adb5aef7e5a5d35ae562da0cc3c8770bd63a79`).

CI runs against the checked-in minimal 25-row / 8-field subset of the pinned exact Action data (no full game table). The independently fetched original may also be supplied:
```sh
python tests/NativeStockBmrMorphHold.SmokeTests/run.py /path/to/dotnet
python tests/NativeStockBmrMorphHold.SmokeTests/run.py /path/to/dotnet /path/to/Action.csv old # exact .475 fails
python tests/NativeStockBmrMorphHold.SmokeTests/run.py /path/to/dotnet /path/to/Action.csv
```

The former gate never sampled positively verified stock Pyretic on 21
genuine classless learned rows across local-job categories, despite
ordinary player actions holding. Exact fork reason still wins; unknown,
foreign, unlearned, role/PvP or wrong-category morphs never gain stock proof.
Absent provider and non-Pyretic stock mode remain untrusted. This is a
stop-only change, not a general native classless-action admission.
