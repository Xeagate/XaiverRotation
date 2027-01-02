# 0.1.479 機工士（MCH）循環審查與兩項時序候選
基準：正式 `fc83481e5f4527e214bab6bdd5775d355991d56e`。此候選尚未發布，也未操作遊戲。下列為程式路徑與離線 native mock，非實戰 DPS／伺服器回放。

## 已證明的兩個根因
1. 一般 GCD 提前佇列啟用時，常規工具優先序本來先 Air Anchor，再 Drill，但 Anchor 自己的冷卻尚未結束時，原碼直接繼續嘗試 Drill，已可用的 Drill 可能先佇列。新增僅在普通提前視窗（≤0.50 秒）且原生獨立 recast 可證在本次 GCD 之前完成、有合法目標、技能未停用、兩工具可用預測及電量≤80 時保留該 GCD；無法確認時不等待，未強行提早送技。已取得 Excavator/Chain Saw、開場排程、女王防溢出特例、既有群體行為不修改。
2. Hypercharge 開始前既有熱量、電量、工具、野火及爆發窗均沒有檢查 native combo timer。五發 1.5 秒短 GCD 會延後普通續段 7.5 秒。若活著的 Split→Slug 或 Slug→Clean 在下一 GCD 仍可合法延續，但在超荷後會過期，阻止這次超荷與其配對野火準備；若足夠時間、續段不合法、未知或已過期則不阻擋。Lv30–34 非短 GCD 超荷路徑與已啟動超荷不修改。

## 全循環檢查範圍
| 類別 | 實際原碼入口、保留限制、驗證證據 |
|---|---|
| 起手／回戰 | `Start`, `BeginOpener`, `TryOpeningTool`: non-resume 開場判斷、Air Anchor→Drill→Chain Saw→Excavator、原生接受才成功，既有回戰不重起手；不額外猜測新拉怪。 |
| 60／120s、野火 | `TryWeave`, `SelectBurstWeave` 實際 recast 與自有野火、團輔觀測、合法剩餘插技、first recurring pair 狀態；只新增經證明會切斷 combo 的前置限制，保留 BurstMedicine 及 full-metal proc。 |
| Air/Drill/Chain、變形 | `TryDamageTool`, `ReadSawForm`, `IsSawReadyForNextGcd`, `TrySawTool`: exact 狀態自有判斷、Chain→Excavator receipt、Full Metal 既有 reserve、Drill/Bioblaster native shared recast。新增 Air near-ready 同 GCD 保留；不將不同工具的冷卻提前。 |
| Heat / Battery / Queen | `ReadBatteryInputs`, `EstimateNextBatteryGain`, `TryDeployRobot`, `SubmitAction`: 實際資源、已送出等待 debit/robot receipt、上限與 burst schedule，現有 80/100 gate 及無效資訊不假設消耗。 |
| 普通連擊與 Hypercharge | `XaiverMachinistFiller.Next`, `TryHeatBridge`: native previous row/timer、只允許明示停用後退回 starter；新增普通續段防短 GCD 過期。 |
| 群體／同步 | `UseAreaTools` 3+、`UseAreaOverheat` 6+ 實際 geometrical sample 與 offensive AOE gate；Lv35 / 58 / 76 / 90 / 94 / 96 / 100 等級與 native action family；Lv30–34 獨立原生低等級超荷保留。 |
| 充能防溢與拒絕 | `XaiverMachinistToolChargeNative`, `ReadDamageCharge`, `TryBestDamageCharge`, `XaiverOrdinaryGcdQueue.Ready/TrySubmit`: exact native recast、charge count、權限與 target/range gate、動畫鎖與 weave budget，未放寬。 |
| 未宣稱 | 沒有錄到使用者實際技能拒絕、延遲、死轉及王停手，無法證明所有戰鬥完全等同 The Balance；資料另顯示離線 semantic planner Drill 順序獨立於正式 live adapter，沒有混改研究基線。Flamethrower 是可中斷引導技能，尚非本次自動循環新增範圍。 |

## 外部證據
- [官方技能說明](https://na.finalfantasyxiv.com/jobguide/machinist/)：短 GCD 1.5 秒、Air Anchor / Drill / Chain Saw 的等級與資源。
- [The Balance 基礎](https://www.thebalanceffxiv.com/jobs/ranged/machinist/basic-guide/)：Air Anchor 等不可空轉、Drill 充能彈性、5 短 GCD 的 7.5 秒；3+ Scattergun／6+ Auto Crossbow，現行原碼保留其高等級門檻。
- [The Balance 起手](https://www.thebalanceffxiv.com/jobs/ranged/machinist/openers/)：通常 Air Anchor 優先於 Drill。
- 現行 RSR `RotationSolver/Rotations/Ranged/Machinist/MCH_Reborn.cs` blob `2823525a07129deb549f0c248e9325586685df6c` L260–263：超荷前阻止 0–9 秒 combo 過期；L313/327：續段保存；L368/374 Air Anchor→Drill；L485–510 工具冷卻/充能保護。僅作獨立行為對照，不複製原碼。

## 驗證
`python tests/NativeMchToolPriority.SmokeTests/run.py` 讀取實際 production damage-tool 方法及實際 burst eligibility 表達式執行。Old baseline 方式 `--old` 需本地有正式基準提交；CI 一律跑當前版本。完整既有 RotationEngine smoke（MCH 資源與充能、爆發/7.5秒有限 replay、Queen schedule、21職業其他路徑）、NativeMchLowHeat、NativeMchToolCharges、NativeMchCleanReassemble、其實際 route harness、完整 distribution，MCH TestBench build 均另外跑。未進行遊戲實機或部署。
