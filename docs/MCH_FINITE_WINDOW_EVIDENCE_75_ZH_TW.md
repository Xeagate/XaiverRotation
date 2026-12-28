# 機工 Lv70、7.5：有限攻擊窗的來源核對

本次是 .410 正式來源 `fb9cb0a65bcc70b161f3897123e2b8ab24bccfb0`、tree `f27f135b34a183bdb455bfb900a487a9b521e71e` 的離線研究；不改技能施放、原本時間軸、開關、職業循環、原生遊戲接線或外部插件相依。先前測試的合成分數**不是威力**，本次額外顯示可實際核對的直接技能威力，缺項明確列出。

## 可核對的七列

主要來源：[Square Enix 7.5 PvE 機工指南](https://na.finalfantasyxiv.com/jobguide/machinist/)（官方頁說明技能描述按 Lv100）；[7.3 版調整](https://na.finalfantasyxiv.com/lodestone/topics/detail/c04405c6cbe8519a0b6c8aa5e4d88a5d447419c9)、[7.4 版調整](https://na.finalfantasyxiv.com/lodestone/topics/detail/06944d892fd98cc00b2a28ff77edbafa4f7eef54)（鑽頭後者明列 Lv94 Marksman's Mastery II）。遊戲資料實際列取自 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv) blob `515b673829eedcefb61a2f1a9439393c9890ae5a`；[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ActionTransient.csv) blob `a89cfb6dd8cd998931a7c04b0e813a5c01c7d049`；[Trait](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Trait.csv) blob `06f0c0f34308383e296f92a74c1b8be6e50bb0e5`、[TraitTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/TraitTransient.csv) blob `24abfbece8744c9a6c449b7465dcfee136e4d06f`（blob SHA 是檔案內容身分，不是 repository commit）。Action/ActionTransient 現有檔案再次計算 Git blob SHA，並逐列核對；Trait/TraitTransient 直接查取。只記錄必要欄位，不搬運整張資料表。

| 原生列 | 等級／任務 UnlockLink | 原生 combo／保留 | Lv70 名義冷卻與充能 | 直接威力：Lv70 |
|---|---|---|---|---|
| 7411 Heated Split Shot | 54／67243 | 首段，不保留 | 2.5s 共通 GCD | **未知**；Lv100 220；Lv84/94 特性會變更 |
| 7412 Heated Slug Shot | 60／67248 | ActionCombo 2866，不保留 | 2.5s 共通 GCD | **未知**；Lv100 320 連技；Lv84/94 特性會變更 |
| 7413 Heated Clean Shot | 64／0 | ActionCombo 2868，不保留 | 2.5s 共通 GCD | **未知**；Lv100 420 連技；Lv84/94 特性會變更 |
| 16498 Drill | 58／67246 | 保留 | 20s，未取得 Lv94 雙充能 | **未知**；Lv100 660 不能套 Lv70 |
| 2872 Hot Shot | 4／0 | 保留 | 40s，普通獨立 CD | 240 |
| 2874 Gauss Round | 15／0 | 保留 | 30s，Lv70 兩充能 | 130 |
| 2890 Ricochet | 50／67240 | 保留 | 30s，Lv70 兩充能 | 130（僅主目標） |

七列 Action 均屬 PvE job31/category96、瞬發、敵對目標；加熱三連原生 predecessor 使用原始 Split/Slug 根列，現有 `XaiverMachinistFiller` 亦承認原始和加熱前置，現有 `XaiverMachinistActionRows`、`MachinistAutoRotation` 核對原生身分與實際路徑。不把等級當作解鎖任務證明。加熱三連合法連技五 Heat，Clean 額外十 Battery；Hot Shot 二十 Battery，其他列不增加兩種資源。資料表名義 cooldown 不包含角色實際技速。Trait292 Lv74 追加第三充能；Trait605 Lv94 追加鑽頭充能；Trait517/658 Lv84/94 變更特定技能威力。Hot Shot Lv76 升級、Gauss/Ricochet Lv92 升級是另一列；目前只使用原版直接威力。被動傷害倍率、暴擊、直擊、團輔、機械砲塔、超荷和野火均非此試算內容。AE 的全等級類型常數包含其他 rank，不可把它的 Basic/Tool potency 當成本版 Lv70 來源。

## 攻擊窗／時間證據
* 既有 [XaiverUcobRaidPreview.cs](../src/RotationEngine/XaiverUcobRaidPreview.cs)、`XaiverUcobP3Downtime` 以 P3 同一 Bahamut OID 0x1FE8、原生 9954–9959 讀條族及約 4 秒讀條為 scope；只有實際同一物件觀測證明不可選取才允許保留停手期間狀態。
* [PR 固定來源](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/StormbloodUltimate/BozjaEncounter.UCOB.cs#L415-L470) 使用實際臨場 Boss、死亡與可選取狀態判斷；不是戰報秒數預知。對照本方已包含的 [UCoB reference timeline](../src/RotationEngine/Ultimates/unending_coil_ultimate.txt) Grand Octet 1298.5、不可選取 1300.5 只為來源相對事件標記，不是本場實際攻擊/命中期限，尤其與原生讀條起點定義不同。不可硬湊成 3/5/10 秒。
* 已有三份 FFLogs DRK ST 防禦資料僅保存防禦實際事件和各階段首末技能；並非連續 Boss 可攻擊快照、不含這個 Lv70 MCH 的技能命中或動作鎖。不能據此確定這次實際的 last-safe-hit timestamp。沒有下載或執行未知外部實戰日誌。
* [AE 固定 20c775dd 的 BLM bounded rollout](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/acr/src/AEAssist.ACR.BlackMageAI/BlackMageMicroRollout.cs#L395-L455) 只參考有限視野比較。未移植程式或需要 AE/PR/BMR 作執行相依；沿用自己的 Simulation、原生讀條觀測與時間軸資料。
* 待補的真實來源：同版本 Lv70 角色 tooltip（4 個未知值，連技威力須在合法 combo 條件下）、實際任務／替換列／資源／技能開關快照、調整後 GCD、技能從按下到命中 timestamp 上限，以及實際 animation-lock＋伺服器確認時段。原生連續 Boss instance、讀條 onset、可選取、可傷害、距離、禁止停手與最後正面樣本，需從同一戰鬥捕捉；現有 `MchReplayFrame` 的 synthetic 標記只是測試資料，不可自稱錄製來源。本次不開遊戲、不收集新本機資料。

## 離線比較方法及限制
保留先前 3/5/10 秒合成模型的測試輸出，但額外以實際可確認的 3 個直接威力來源，逐招重新計數；不讀合成 Score 做威力計分。其他 4 列以符號次數保留；若兩條候選使用同一未知列的次數相同，兩者差可能抵銷該未知數；若任何未知列次數不同，精確差額為「未知」，不宣稱優化成功。這不是尋找真正威力最佳路線，而是審計既有合成候選是否足以有證據支持其差額。即使已知直接威力差也僅對這兩條假設路徑、非針對遊戲實際輸出。對任何把 Synthetic 改為 false 的既有輸入，現在一律拒絕計分，直到有可驗證的真正錄製匯入流程；不將附上一個字串或 flag 當作錄製證明。

執行既有 `dotnet run --project tests/RotationEngine.SmokeTests -- --mch-finite-window-replay`，比較結果將印出已知分數小計、缺失列及次數、精確差額或 UNKNOWN。缺乏實戰錄製、未知 Lv70 威力，不得發布為正式自動循環或宣稱實測 DPS。


本次離線實際執行：

| 合成窗口 | 已知威力小計：基線／候選 | 未知威力列（基線→候選） | 可證差額 |
|---|---:|---|---|
| 3 秒 | 130／130 | 16498：1→1 | 0（同一未知列抵銷） |
| 5 秒 | 500／260 | 7413：0→1、16498：1→1 | **未知**；等於 Lv70 合法 Heated Clean Shot 連技威力減 240 |
| 10 秒 | 630／390 | 7411、7412、16498：各 1→1；7413：0→1 | **未知**；同上 |

測試展示，之前 5/10 秒合成 +120 分不是已證實的實際提升。5/10 秒的候選改用一個加熱第三段取代一個熱彈；沒有當前等級真實連技威力就不宣稱百分比。3 秒的差額 0 只說兩條假設路徑在本模型的直接威力沒有差別，不代表真實副本傷害完全相同。
