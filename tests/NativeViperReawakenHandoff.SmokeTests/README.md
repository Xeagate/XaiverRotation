# Viper Reawaken and committed native Generation sequence

The exact .483 `ViperBeforeBasic` and live fallthrough use the shared ordinary queue. Its actual `OrdinaryKey` explicitly excludes Reawaken, so native-recast-not-ready causes the legal start to disappear during the early window. An ordinary starter can take every true-ready opportunity despite a verified 50+ Offering or Ready to Reawaken when native buffs and combo duration permit. Exact Action 34626 (job41/category196, Lv90, self-target, PvE native GCD and player action) is pinned in `XaiverPveActionIdentity` from Action sheet `5d45773d35a859bf2ea25c20616554cb508bc5ae`.

The candidate projects this specific action read-only into the **existing** selection order only if the original whole Generation route is allowed, existing buff/resource/combo policy admits it, native exact root/status/range/footprint are positive and no recent native rejection exists. If it wins, explicitly reserve the true-ready GCD and do not submit. No change to global queue, priorities, normal full-GCD dispatch, or other actions. The exact committed Generation block remains unmodified and is exercised sequentially at levels90,95,96,100; each stage checks native readiness and exact adjusted parent, and accepted state decreases tribute once. These are mocked native samples, not live gameplay.

Upstream comparisons: AEAssist `ee97472ec1d6634453877d11a0565208fbd605e1` `ViperGcdRules.cs` ReawakenWindow and committed Reawakened; RSR `e02e7bb69403d176d42e29382df847e0eb1a7ea7` `VPR_Reborn.cs` native Reawaken `CanUse` and Generation sequence. No import of movement/combat framework.

`python tests/NativeViperReawakenHandoff.SmokeTests/run.py` (use `XAIVER_MELEE_SOURCE` for exact released old source).
