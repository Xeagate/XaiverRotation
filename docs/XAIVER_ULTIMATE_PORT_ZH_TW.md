# 七個絕本移植驗收

基線：BossModReborn 7.5.8.15（30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f，BSD-3-Clause）。表內成熟度是上游 ModuleInfo 資料，不是 Xaiver 遊戲內驗收。

| 優先 | 副本 | CFC | 上游模組 | Xaiver 狀態 |
| --- | --- | ---: | --- | --- |
| 1 | 絕神兵 | 539 | Stormblood/Ultimate/UWU，Verified | 離線回放 5 階段切換與重置；迦樓羅部分已發生讀條可提示，完整機制、時間軸及路線未移植 |
| 2 | 絕亞歷山大 | 694 | Shadowbringers/Ultimate/TEA，Verified | 核對來源，未移植 |
| 3 | 絕巴哈姆特 | 280 | Stormblood/Ultimate/UCOB，Verified | 核對來源，未移植 |
| 4 | 絕伊甸 | 1006 | Dawntrail/Ultimate/FRU，Verified | 核對來源，未移植 |
| 5 | 絕龍詩 | 788 | Endwalker/Ultimate/DSW1、DSW2，均 Verified | 兩份模組共用副本 ID，必須驗證兩者及中繼，不可只載入其一 |
| 6 | 絕歐米茄 | 908 | Endwalker/Ultimate/TOP，Verified | 核對來源，未移植 |
| 7 | 絕妖星亂舞 | 1094 | Dawntrail/Ultimate/DMU，Contributed | 核對來源；需逐階段驗證上游覆蓋，不沿用其他難度資料 |

第一版絕神兵回放只吃明確戰鬥快照；不猜讀取中斷、跳過的階段、缺失角色或中途進場狀態。完整條件包含所有階段、機制提示、時間軸、既有路線功能、轉階／團滅／重進、移除 BMR 與 vnavmesh 的依賴，再以 Windows 國際服確認。開發分支不會改正式衛月更新來源，也不代表支援已完成。

絕神兵第一階段的讀條提示，僅涵蓋 Slipstream、Feather Rain、Great Whirlwind、Eye of the Storm、Gigastorm 的已觀測效果。不預測標記、狀態、連續技或安全區。回放在同一場戰鬥的資料中斷後先收起階段提示；看到同一個已識別且可選取的敵方實體才恢復，不猜跳過的機制。上述修改仍需遊戲內驗證。

絕妖星亂舞應把隊伍打法與遊戲語言分開驗證：上游第一階段提供 LPDU／Kefka Bin，第二階段有 EU／NA Forsaken。EN／JP 客戶端只影響顯示，不能用來推斷隊伍打法。未指定打法或分工時不得輸出對應的站位指令。

絕神兵開場 Mistral Song 的離線元件可從經確認的開場事件窗接收標記（圖示 16，可早於 Slipstream 讀條），依點名、副坦、其他人分流，並由同一隻迦樓羅的命中事件（11074）結束；掉事件、同窗出現衝突標記、倒轉回放或逾時均不猜指令。角色資訊不足時只保留時間估計，不猜副坦。姐妹後續同圖示與 11083 仍未移植；目前沒有實機事件來源、場地標示或自動走位。

共用離線回放入口現由同一場戰鬥的可確認進戰邊界開啟 Mistral Song 開場窗，驗證本機角色與標記在隊伍名單中。中途才開始觀測、資料斷流、更換區域或第一輪事件全部遺失時，不把後續姐妹的同圖示當開場。保守的 15 秒截止僅用來阻止誤判，不表示技能倒數或確認姐妹機制。姐妹站位與 Windows 國際服事件接線仍待驗證。

改採先移植、後整合：`src/ThirdParty/BossModReborn/UWU` 保存釘住版的原始 `P1WickedWheel.cs`、`UWUEnums.cs` 和 BSD 授權，原檔未改。獨立的 `tests/BmrUwu.Replay` 以最小型離線介面編譯並回放原版元件，驗證王與姐妹讀條、覺醒後甜甜圈、各自效果結束，以及後期的預警與提示。不引用原 BMR DLL，不接即時遊戲、不控制角色；目前仍未載入完整 UWUStates 或整合 Xaiver 主程式。
