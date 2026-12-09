# BossMod Reborn integration audit

Upstream inspected: [IPC provider](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Framework/IPCProvider.cs), [AI options](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/AI/AIConfig.cs), and [console settings parser](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Config/ConfigRoot.cs). Upstream source registration does not verify an installed client.

| Surface | Published entry points | Xaiver scope |
| --- | --- | --- |
| Radar display settings | `BossMod.Configuration` | Existing explicit, allowlisted settings edits/readback. Not a mirror of arbitrary radar drawings. |
| AI settings and its preset | `BossMod.Configuration`, `BossMod.AI.GetPreset` and `BossMod.AI.SetPreset` | Existing editable fields; read back exactly the field changed before claiming success. `MoveDelay` uses the native command because it is a double and the console setter does not support double. |
| Runtime side/rear | `BossMod.Configuration.SetTransient`, `BossMod.Hints.IsPositionSafe`, `BossMod.AI.NaviTargetPos`, `BossMod.AI.IsNavigating` | Runtime movement remains provider-owned; no file edits or broad transient clears, and do not overwrite a player's later change. |
| Damage predictions and encounter timers | `BossMod.Hints.NextRaidwideDamageIn`, `BossMod.Hints.NextTankbusterDamageIn`, `BossMod.HasActiveModule`, `BossMod.ActiveModuleName`, `BossMod.Timeline.Next*In` | Native estimates only. Filter unset/stale values; do not synthesize cast onset, phase changes, or execution from these countdowns. |
| Rotation preset / cooldown plan | `BossMod.Presets.GetActive`, `BossMod.Presets.SetActive`, `BossMod.Plan.GetUpcomingActions`, `BossMod.Plan.ActionsChanged` | Different surfaces. Do not treat rotation preset mutation as selecting a cooldown plan. Upcoming actions can be considered for a later read-only bridge, not yet connected. |
| Native-style windows and seven Ultimate modules | Native BMR windows; reference timelines are separate | Opening a native window is not synchronization; a reference timeline is not an independent module port. |

In-game acceptance: change a movement field in Xaiver and check BMR's observed value; change it from BMR and verify Xaiver refreshes; check raidwide/tankbuster predictions in combat; stop combat, change territory and unload/reload BMR to check no stale countdown, destination, or settings notices survive. Source and automated checks only until this is replayed in the game.
