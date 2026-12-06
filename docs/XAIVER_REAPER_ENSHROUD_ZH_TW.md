# 狩魂者附體爆發核對

對照 [RSR 7.58 的狩魂者循環](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee/Reaper/RPR_Reborn.cs#L179-L240) 的施放決策與[附體終結分支](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee/Reaper/RPR_Reborn.cs#L419-L499)，以 Xaiver 的原生技能確認與設定為準。

| 階段 | Xaiver 條件 |
| --- | --- |
| 進入附體 | 沒有待完成的靈魂／處刑者技能或 Perfectio；準備好虛無前置資源，或持有免費附體狀態。若啟用 120 爆發，可在神秘環就緒附近先開附體，並在附體中補神秘環。 |
| 5 → 3 層 | 單體走已增強的收割技，無增強時由 Cross 起手；群體走可用的 Grim Reaping。原生量譜減層後才繼續，不重複送同一層。 |
| 3 層與 1 層 | 兩格虛無量譜時先檢查 Lemure's Slice／Scythe。原生技能列必須已就緒；短暫等量譜同步後，仍不合法就讓循環繼續，不無限等待。 |
| 插技 | 有應消耗的虛無量譜時不先塞 Sacrificium。沒有應消耗的量譜，再安排神秘環與 Sacrificium；保持原生短 GCD 插技限制。 |
| 終結 | 1 層時優先完成應打的虛無技，再用 Communio；等級同步未解鎖或時間迫近時保留收割技備案。只有實際取得對應狀態才接 Perfectio。 |

附體判定間隔由 16 ms 縮至 8 ms（受客戶端更新頻率限制）。量譜同步等待上限由 320 ms 縮至 120 ms，Communio 自己採較短的站定觀察，其他讀條條件不受影響。仍遵守原生 GCD、動畫鎖和既有插技限制。

離線回歸可重播量譜延遲、技能禁用和同步等級；未在國際服實戰驗收。
