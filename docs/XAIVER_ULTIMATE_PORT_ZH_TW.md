# 七個絕本移植驗收

基線：BossModReborn 7.5.8.15（30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f，BSD-3-Clause）。表內成熟度是上游 ModuleInfo 資料，不是 Xaiver 遊戲內驗收。

| 優先 | 副本 | CFC | 上游模組 | Xaiver 狀態 |
| --- | --- | ---: | --- | --- |
| 1 | 絕妖星亂舞 | 1094 | Dawntrail/Ultimate/DMU，Contributed | P1 Gravitational Wave、P1 Light of Judgment、P1 Graven Image 1 擊退與特化冰錐、P1／P4 冰雷兩元件、P3 Thunder III、P4 Edge of Death 原版元件通過離線回放，未整合 |
| 2 | 絕巴哈姆特 | 280 | Stormblood/Ultimate/UCOB，Verified | P3 Quickmarch Trio 三種俯衝原版讀條回放已通過，未整合 |
| 3 | 絕神兵 | 539 | Stormblood/Ultimate/UWU，Verified | 離線回放 5 階段切換與重置；迦樓羅部分已發生讀條可提示，完整機制、時間軸及路線未移植 |
| 4 | 絕亞歷山大 | 694 | Shadowbringers/Ultimate/TEA，Verified | 核對來源，未移植 |
| 5 | 絕伊甸 | 1006 | Dawntrail/Ultimate/FRU，Verified | 核對來源，未移植 |
| 6 | 絕龍詩 | 788 | Endwalker/Ultimate/DSW1、DSW2，均 Verified | 兩份模組共用副本 ID，必須驗證兩者及中繼，不可只載入其一 |
| 7 | 絕歐米茄 | 908 | Endwalker/Ultimate/TOP，Verified | 核對來源，未移植 |

第一版絕神兵回放只吃明確戰鬥快照；不猜讀取中斷、跳過的階段、缺失角色或中途進場狀態。完整條件包含所有階段、機制提示、時間軸、既有路線功能、轉階／團滅／重進、移除 BMR 與 vnavmesh 的依賴，再以 Windows 國際服確認。開發分支不會改正式衛月更新來源，也不代表支援已完成。

絕神兵第一階段的讀條提示，僅涵蓋 Slipstream、Feather Rain、Great Whirlwind、Eye of the Storm、Gigastorm 的已觀測效果。不預測標記、狀態、連續技或安全區。回放在同一場戰鬥的資料中斷後先收起階段提示；看到同一個已識別且可選取的敵方實體才恢復，不猜跳過的機制。上述修改仍需遊戲內驗證。

絕妖星亂舞應把隊伍打法與遊戲語言分開驗證：上游第一階段提供 LPDU／Kefka Bin，第二階段有 EU／NA Forsaken。EN／JP 客戶端只影響顯示，不能用來推斷隊伍打法。未指定打法或分工時不得輸出對應的站位指令。

絕神兵開場 Mistral Song 的離線元件可從經確認的開場事件窗接收標記（圖示 16，可早於 Slipstream 讀條），依點名、副坦、其他人分流，並由同一隻迦樓羅的命中事件（11074）結束；掉事件、同窗出現衝突標記、倒轉回放或逾時均不猜指令。角色資訊不足時只保留時間估計，不猜副坦。姐妹後續同圖示與 11083 仍未移植；目前沒有實機事件來源、場地標示或自動走位。

共用離線回放入口現由同一場戰鬥的可確認進戰邊界開啟 Mistral Song 開場窗，驗證本機角色與標記在隊伍名單中。中途才開始觀測、資料斷流、更換區域或第一輪事件全部遺失時，不把後續姐妹的同圖示當開場。保守的 15 秒截止僅用來阻止誤判，不表示技能倒數或確認姐妹機制。姐妹站位與 Windows 國際服事件接線仍待驗證。

改採先移植、後整合：`src/ThirdParty/BossModReborn/UWU` 保存釘住版的原始 `P1WickedWheel.cs`、`UWUEnums.cs` 和 BSD 授權，原檔未改。獨立的 `tests/BmrUwu.Replay` 以最小型離線介面編譯並回放原版元件，驗證王與姐妹讀條、覺醒後甜甜圈、各自效果結束，以及後期的預警與提示。不引用原 BMR DLL，不接即時遊戲、不控制角色；目前仍未載入完整 UWUStates 或整合 Xaiver 主程式。

同一隔離回放已加入絕神兵的羽雨元件：從迦樓羅／姐妹的已知動作提示預覽腳下範圍，再由實際讀條覆蓋預估；驗證連續範圍依序結束與中途載入。上游來源 SHA256 為 `7aa63d11009d529fb0e90d4f5dfe877b6c2a6535c653e4de0718812137af1c83`，本地僅將兩處集合建構語法換成 .NET 10 支援的等價寫法，機制邏輯不改。原元件假設結束事件有序，正式事件來源仍須處理漏失、斷流及亂序；這輪不是實機接線或完整絕神兵。

現已在同一隔離專案編譯並回放上游原版迦樓羅開場 `P1MistralSongBoss`。從釘住版 `BossMod/Modules/Stormblood/Ultimate/UWU/P1MistralSong.cs` 擷取檔首命名空間與此類別，類別內容原樣保留；原始整檔 SHA256 為 `ce599741743f85a92cc91816361c33751150369f0459b0544621e4c48e8f4060`，BSD 授權沿用。離線回放確認正確圖示、5.2 秒提示估計、點名者與副坦各自的站位描述，以及其他隊員的迴避範圍。隔離測試只收集上游輸出的形狀描述，不執行尋路、控制角色，也未搬入 `GenericWildCharge` 的完整生命週期。原版仍註記引導寬度待核對；技能命中清理、兩隻姐妹的後續同圖示、亂序去重、Windows 國際服與 Xaiver 事件接線仍不列為完成。上段自寫開場回放維持原狀，僅供對照。

已在同一隔離回放加入釘住版 `P1MistralSong.cs` 中的 `P1MistralSongAdds` 原始類別，另存 `P1MistralSongAdds.cs`，保留原類別邏輯與同目錄 BSD 授權。測試涵蓋無關圖示、點名、雙坦分工、兩種隊伍策略、傷害提示的隊伍槽位、繪圖描述和新元件清除狀態。這些是離線資料描述，不是實際遊戲畫面或導航；姐妹之外的強風、後段 Mistral Song、原版共用生命週期與即時整合仍未完成。

絕神兵後段 Suppression 的姐妹衝鋒已另存釘住版的原始 `P4MistralSong` 類別。隔離回放確認由圖示的目標編號找隊伍槽位、排除另一側或超過 40 yalms 的對象、站位改變後重算攔截者，以及重建元件後清除點名。本輪仍只驗證原元件的提示文字及線條描述；沒有接入完整時間軸、即時事件或遊戲內走位。第一階段原版 Great Whirlwind 元件及其共用依賴仍待移植。

第一階段的原版 `P1GreatWhirlwind` 和它使用的共用 `SimpleAOEs` 類別都已納入隔離回放。原宣告不改；共用類別只由 public 改為 internal 以配合隔離宿主。共用來源是釘住版 `BossMod/Components/GenericAOEs.cs`（整檔 SHA256：`73f77c4507a0208e7a998983ce90a9c0b657dc7247bda56831315a9daa5e7853`）。驗證半徑 8 yalms、依實際讀條位置與完成時刻顯示，以及兩個相同落點的讀條亂序結束時各自移除。共用類別的顯示數與投影層、延後危險判定另有離線用例；不代表完整 `GenericAOEs`、畫面顯示、尋路、時間軸或國際服事件已接通。

第一階段的原版 `P1Plumes` 已從釘住版 `BossMod/Modules/Stormblood/Ultimate/UWU/P1Plumes.cs` 原樣擷取（上游整檔 SHA256：`f799dc74b5c1d96d9f95b69b1dd7b16e1a96f8a00011bb96910e38f4a43f05d2`）。隔離回放驗證三類羽毛出現、移除與標示，Spiny 的副坦分工及 15% 血量／兩層 Thermal Low 判定，以及 Satin 在預估睡眠前五秒內提高優先順序。測試只記錄上游提示，不切換遊戲目標、執行技能或接上即時事件。本輪不含同檔的 `P1Friction`、`P1SpinyShield`、後續羽毛機制及整場時間軸。

同一上游檔案的 `P1SpinyShield` 已原樣保存並通過隔離回放。核對 Gigastorm 預告與實際護罩位置、Thermal Low／High 狀態、三個指定槽位依序進場、兩秒延遲及護罩消失後清除提示。回放只接收測試事件並記錄畫面／區域描述；同檔的 `P1Friction` 與完整時間軸仍未接入。上游原註記保留：部分清除用固定延遲估計，可能偏早，國際服實測前不視為已驗收。

第一階段 `P1Friction` 與原版 `StackWithCastTargets`／`CastStackSpread` 已納入隔離回放。共用類別只調整可見性，來源為釘住版 `BossMod/Components/StackSpread.cs`（整檔 SHA256：`dfa026fe59432c1e35d1344ef6fe3f00415447f9d5e16838a9bccbcec5531058`）。已驗證真實讀條目標資料進入及結束、護罩生成後才給站位提示、被點名者的範圍與期限，以及護罩消失後撤回提示。一般隊員只驗證交給上游共用邏輯的分支，隔離宿主未實作完整 `UniformStackSpread`、隊伍尋路或遊戲時間軸。

原版 `Mesohigh` 基底及 `P1Mesohigh` 同步納入隔離回放，來源為釘住版 `P1Mesohigh.cs`（整檔 SHA256：`5fde64038f490b1648f0c3051d3a82eba867ebb4ae697fa1edfef2a704bcc042`）。驗證兩隻姐妹的東西分工、兩層 Thermal Low 的坦克、指定 DPS 與缺位備援、首次牽線的 5.1 秒時點，以及重建元件不帶入先前計時。只驗證提示與範圍描述，未接入遊戲移動、時間軸或同檔 `P4Mesohigh`。


## 優先適配：絕妖星亂舞，再絕巴哈

保留絕神兵既有測試。釘住版的 DMU 定義 P1–P5，但上游仍在 TODO 明列 P5 待完成；不能以複製模組視為整場完成。UCOB 定義雙塔尼亞（含三個血量區段）、奈爾、巴哈姆特與小怪，以及金巴哈；上游 Verified 不是本專案驗收結果。

本輪以相同隔離宿主編譯原版原始碼，採用已移植的共用 SimpleAOEs。DMU 取自 Phase3.cs 的 ThunderIII、Phase4.cs 的 EdgeOfDeath；UCOB 取自 P3QuickmarchTrio.cs 的 P3TwistingDive、P3LunarDive 和 P3MegaflareDive。兩份 enum 檔、類別宣告與 BSD 授權保留上游內容。每個用例驗證忽略不相符技能、保留原本的範圍以及觀測到的落點／角度／完成時間、重疊區域依施法者獨立清理、重建元件清空狀態。

這是五個已觀測讀條的離線元件，不是接好副本階段、完整機制、時間軸、提示畫面或安全路線。尚未接遊戲、未在 Windows 國際服實測、未上架。下一步先補絕妖星亂舞 P1 狀態與機制依賴，再拓展絕巴哈雙塔尼亞起手及轉階。兩者均未達整場驗收。

絕妖星亂舞 P1 的原版 `GravitationalWave` 已原樣擷取自 `P1Gravitas.cs`（整檔 SHA256：`ac01ac104efa8e15651107fcf171381ab49807a8b4029accd7a928e4df1c87a8`）。離線回放核對兩種球體動畫、左右範圍與量化後的場地中心、預告切為危險後的顯示、兩種結算事件依序移除範圍，以及新元件清空狀態。原版未提供這個預告的結算時間，本輪未補造時間；回放只注入原時間軸設定的危險開關，沒有移植或測通完整 P1 時間軸、Gravitas 分組、場地移動、重複事件去重、即時世界接線或 Windows 國際服。

絕妖星亂舞 P1／P4 共用的 `BlizzardIIIBlowout`、`LightningSafeSpots` 原版類別已納入隔離回放，出自 `P1Common.cs`（整檔 SHA256：`41f747f5381a28c361e8eaf33f1a5bfde239673ef4d8f1dd2e17be4ff47fc400`）；共用 `SimpleAOEGroups` 取自 `GenericAOEs.cs`（整檔 SHA256：`a495a607ac2fb4b0a012174d019364d0287b11442ecbae300017f2645f26f945`），本地僅縮小類別可見度。驗證兩套原始讀條 ID、實際落點和朝向、預告危險開關、命中計數及分別結束，另驗證達到施法者數量後依結算時間排序。排序宿主只對比時間；未移植通用畫面、完整時間軸、真假詠唱辨識、Graven Image 1 特化走位與隊伍分工。這輪不含同檔的 Light of Judgment，也不視為 P1／P4 完成或可上架。

絕妖星亂舞 P1 團傷 `LightOfJudgment` 現已保留在原版 `P1Common.cs` 切片。其依賴 `CastHint` 與 `RaidwideCast` 擷取自同一釘版 `CastHint.cs`（整檔 SHA256：`dc3c3a0f94c43a6816b41ec8608abd42bae295124d5ae630431ba9196b078f43`）與 `UnavoidableDamage.cs`（整檔 SHA256：`70e1e714c721fbbded5134994dc718419ad353d119bec0bf7c35352dc657df46`），只調整相容可見性。離線單層回放驗證正式讀條的全隊警示、已觀測的小隊席位及讀條結束時間、同名狂暴不誤觸、結算後清除及重開重置；未接實機事件、介面、減傷執行或 P1 時間軸。全隊預測為回放紀錄，並不觸發任何遊戲操作。


絕妖星亂舞 P1 Graven Image 1 新增上游 `PulseWave` 與 `BlizzardIIIBlowoutGravenImage1`。類別原樣取自 `P1GravenImage1.cs`（整檔 SHA256：`95c054193099abb03d052de31ba35f3106278859bbf05584dab4a73961a46342`）；角色預站座標與半徑、權重常數取自 `P1Data.cs`（整檔 SHA256：`5782bbd86af58ad6a4c32c971b5791ad8b4f90d130932437628a7bcb2f1be0fc`）。離線回放驗證了有效／無關／非隊員連線、四條結算、原版角色預站提示、兩種冰錐的安全側辨識以及啟用危險後的角色半場描述。這些描述不會移動角色；宿主只回放單層場地，尚未驗證擊退撞牆、路徑、`FlagrantFire` 或真實時間軸交接。重新核對上游主要分支及同系列最新版本皆為釘住的 7.5.8.15，該版 TODO 仍將 P5 列為未完成。七本整場驗收仍為 0／7。

絕妖星亂舞 P2 新增隔離回放候選：依上游釘版 `DMUStates.cs` 與 `DMUEnums.cs`，以可選取的 P2 王（`0x4C32`）鎖定提示基準，僅顯示同一實體的 `UltimateEmbrace`（49740，共享死刑）與 `Forsaken`（47804，團傷）。時間戳為合成測試資料，不是實戰時間軸。不依賴正式事件接線，不含 Forsaken 塔、爆發窗口、走位、自動施放或整場驗收；此提交的驗證結果以 CI 為準。
