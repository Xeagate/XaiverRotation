# 副本機制 → 狀態與敵方技能清單

「狀態總覽」原樣保留。旁邊兩個分頁各有四欄，可拖動調整欄寬，窄視窗可水平捲動。這是觀察與編輯工具，名單本身不會執行任何操作。

- **狀態**：無敵、優先目標、可驅散負面狀態、禁詠唱關注。從遊戲狀態列查名稱、圖示與 SID；命中會標「本人」或「目標」。新增候選按遊戲可驅散旗標或負面類別篩選。
- **敵方技能**：死刑（坦克重擊）、範圍攻擊（AoE）、擊退、停詠唱關注。新增候選限定有名稱、非 PvP、非玩家、具讀條者。「目標讀條」只比對當前可攻擊目標的有效讀條 AID，不判定受擊者、傷害或實際命中時間。與同號 SID 無關。
- 各頁有一個共用篩選框。每欄可新增、複製、貼上合併、重設。新增時可依中文名稱或編號搜尋，空格分詞，完整 ID 優先。敵方技能新增需輸入查詢。每頁 20 筆。停在項目看提示，右鍵選移除或按 Delete。
- 可從 RSR 同一欄複製 JSON 數字陣列，按「貼上合併」。未知、類別不符或超出 4096 筆的輸入整批拒絕。單欄獨立儲存；重設本類需確認，只還原 Xaiver 範例。沒有改動既有設定格式。
- **完整預設**：在對應分頁按「複製預設來源」，用瀏覽器打開，複製全部原文，回來按「讀取四欄預設」。只接受下方固定版的完整檔案，驗證後只在本次視窗保留分類數字。各欄選「合併」保留自訂，或「還原」並確認取代該欄，才保存。確認過的上游表未必每列都有本機名稱；這種列保留編號，不當成可新增候選。不連網下載、不執行來源、不寫入「狀態總覽」的獨立 RSR 對照表。

## AEAssist4 1.0.2 本機預設

安裝過相符的 AEAssist4 時，在對應分頁按「讀取 AE 本機預設」。僅在按下時讀取對應的兩個快取檔：狀態分頁為無敵 32 筆、禁詠唱 25 筆；敵方技能分頁為死刑 599 筆、AoE 2,015 筆。已核對的快取為格式 1／修訂 1，並逐類驗證排序後 ID 的 SHA-256；不是 AE 所有預設、處理邏輯或 VFX 資料。快取不存在、變更或損壞時不猜資料，不改原清單。預覽後仍須逐欄選擇合併，重設或還原仍需確認。四個未有同類 AE 資料的欄位不變。

不內附、轉發或上傳第三方清單，不執行 AE，也不抓取網路資料。名字使用本機遊戲表，缺名稱保留 ID。無敵與禁詠唱使用 SID；AoE 和死刑使用 AID，同號也不混用。這些標記不代表自動停手、驅散、減傷或走位。

## RSR 7.5.8.22 行為核對（不是本頁的自動功能）

[介面](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/UI/MainWindow/MainWindow_List.cs#L104-L640)／[預設與個人差異](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Configuration/OtherConfiguration.cs#L189-L239)／[狀態表](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Data/Resources/StatusLists.cs)／[技能表](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Data/Resources/ActionLists.cs)。Xaiver 自行實作，以本機資料與編號呈現，不隨附上游程式或完整清單。此處數字為預設數量，不包含個人加入或刪除的內容。

| 欄位 | 預設筆數 | 上游如何使用 |
|---|---:|---|
| 無敵 | 33 | [狀態或圖示 15024](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/StatusHelper.cs#L575-L591)，另見[目標過濾](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Updaters/TargetUpdater.cs#L80-L100)。 |
| 優先 | 3 | [目標加權條件之一](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/ObjectHelper.PriorityAndImmunity.cs#L181-L194)，不是直接切目標。 |
| 驅散 | 29 | [危險性](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/StatusHelper.cs#L613-L630)先看能否驅散及剩餘時間，另看參數、圖示、時長、清單；[候選排序](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Updaters/TargetUpdater.cs#L348-L427)另看職業、其他需求與距離。Xaiver 原有驅散策略不消費這份名單。 |
| 禁詠唱 | 31 | [本人最短剩餘時間，零視為永久](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/NoCastingStatusHelper.cs#L7-L37)；[普攻](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Updaters/AutoAttackUpdater.cs#L51-L119)、[取消讀條](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Updaters/CancelCastUpdater.cs#L16-L66)、[略過出招](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Commands/RSCommands_Actions.cs#L96-L116)各有不同條件，並非自動跳躍指令。 |
| 死刑 | 31 | [讀條清單或施法目標與敵人目標相符](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/State/DataCenter.Combat.cs#L983-L1026)；[另有視效判讀](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/State/DataCenter.Combat.cs#L770-L796)。 |
| 範圍 | 850 | 同上，需核對敵人、不可打斷讀條與 GCD 窗口，或另有視效。 |
| 擊退 | 43 | 讀條命中名單並符合窗口；[實際擊退效果與全隊傷害紀錄](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Watcher.cs#L121-L180)另有選配收錄，Xaiver 不會用一次讀條推測並擅自收錄。 |
| 停詠唱 | 4 | [另有開關、讀條能否打斷及剩餘時間門檻](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/State/DataCenter.Combat.cs#L770-L834)。不等於本人禁詠唱狀態。 |

## 驗收

以模擬遊戲資料走實際兩個分頁入口：同號 SID/AID、逐欄搜尋、合併、重設確認、儲存失敗回滾、刪除及拒絕偽造預設。進遊戲另驗：原生圖示、不同縮放與窄視窗、右鍵、剪貼簿、前述來源數量、儲存後重開、本人與目標標籤。尚未證明任何自動反應。
