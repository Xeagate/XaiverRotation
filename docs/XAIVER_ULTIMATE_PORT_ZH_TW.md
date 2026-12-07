# 七個絕本移植驗收

基線：BossModReborn 7.5.8.15（30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f，BSD-3-Clause）。表內成熟度是上游 ModuleInfo 資料，不是 Xaiver 遊戲內驗收。

| 優先 | 副本 | CFC | 上游模組 | Xaiver 狀態 |
| --- | --- | ---: | --- | --- |
| 1 | 絕神兵 | 539 | Stormblood/Ultimate/UWU，Verified | 已回放 5 個階段的切換與重置；機制、提示、時間軸及路線尚未移植 |
| 2 | 絕亞歷山大 | 694 | Shadowbringers/Ultimate/TEA，Verified | 核對來源，未移植 |
| 3 | 絕巴哈姆特 | 280 | Stormblood/Ultimate/UCOB，Verified | 核對來源，未移植 |
| 4 | 絕伊甸 | 1006 | Dawntrail/Ultimate/FRU，Verified | 核對來源，未移植 |
| 5 | 絕龍詩 | 788 | Endwalker/Ultimate/DSW1、DSW2，均 Verified | 兩份模組共用副本 ID，必須驗證兩者及中繼，不可只載入其一 |
| 6 | 絕歐米茄 | 908 | Endwalker/Ultimate/TOP，Verified | 核對來源，未移植 |
| 7 | 絕妖星亂舞 | 1094 | Dawntrail/Ultimate/DMU，Contributed | 核對來源；需逐階段驗證上游覆蓋，不沿用其他難度資料 |

第一版絕神兵回放只吃明確戰鬥快照；不猜讀取中斷、跳過的階段、缺失角色或中途進場狀態。完整條件包含所有階段、機制提示、時間軸、既有路線功能、轉階／團滅／重進、移除 BMR 與 vnavmesh 的依賴，再以 Windows 國際服確認。開發分支不會改正式衛月更新來源，也不代表支援已完成。
