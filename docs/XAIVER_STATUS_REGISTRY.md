# 狀態總覽：判斷資料從哪裡來，不把名單當成操作授權

開啟「副本機制 → 狀態與敵方技能清單 → 狀態總覽」。不必另裝 BMR、RSR、ACT 或 AE。只有畫面開著時才讀取狀態；不會施放、取消詠唱、選人、轉向、移動或恢復攻擊。

## 使用

- **目前狀態**：本人、隊伍中能讀取的玩家（最多八個小隊欄位）、目前戰鬥角色目標。以角色 ID 去重，不顯示姓名。顯示遊戲編號、名稱、來源 ID、原始 16 位參數、倒數。無來源仍顯示「未知」；未查到列仍能按 ID 查。不是歷史事件記錄。
- **遊戲全表**：現有客戶端非零 Status 列，包含無名稱的列。按 ID 或遊戲名稱搜尋、翻頁；「更新資料表」重讀。不是固定翻譯包，也不受某個自訂分類的 4096 筆上限限制。資料表與角色身上的實際狀態是兩回事，資料表中可能包含 PvP、舊版或保留資料。
- **Xaiver 清單**：對照既有四個狀態分類（範例或自己保存的清單），不混用敵方技能 ID。原本「狀態」分頁的單類 JSON 匯入仍可使用。
- **BMR 七絕**：七個絕本模組宣告過的狀態編號。相同編號會列多個副本；不表示正在該副本、不代表知道施放者或應對法。不是所有 BMR 模組或完整七絕攻略。
- **RSR 四類**：選「複製來源網址」→ 在瀏覽器開啟固定版本的純文字 → 全選、複製 → 回來按「貼入四類對照」。僅解析原始資料並核對指紋，不執行內容、不連網、不讀取 RSR 本地設定。只有驗證過的 96 個數字寫入獨立設定；「清除 RSR 對照」不會修改 Xaiver 既有清單。不是預裝 RSR。
- **提示規則／既有驅散候選**：前者是原有 O4S 本人 1384、絕妖星本人 5546 倒數，以及 Neo 2056 讀條對照；後者是可能符合既有驅散規則的資料列。標籤不表示本次提示已觸發或驅散已啟用。實際本人或隊友的狀態仍需遊戲 CanDispel、剩餘時間大於 1.25 秒，且另由既有職業、使用者選擇、距離、冷卻與二次讀取等檢查。此頁不參與決策。

## 事件與範圍

單次畫面以受影響角色、狀態、來源分組。不同來源分列、相同來源多筆顯示筆數而不自行合成倒數。本人同種炸彈多筆、錯人、錯副本或倒數無效均不標為當前個人提示。2056 也用於其他副本；當前標記須看另一路「Xaiver 內建機制提示」核對角色及詠唱。對未命中的資料只觀察；離開、死亡、過場、換區、失去狀態和讀取失敗都不沿用上一幀。資料消失不等於收到移除，也不保證處理成功。沒有把不同資料源的同號狀態結成一個實例。

## 核對來源

- [遊戲資料快照](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv)：5851 列含 ID 0，4791 有名稱，264 列可驅散。僅作核對，未複製表格。現場使用遊戲自己的列，數量隨版本不同。
- [RSR 四類預設](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Data/Resources/StatusLists.cs)、[規則](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/StatusHelper.cs#L575-L647)、[禁詠唱](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Helpers/NoCastingStatusHelper.cs)、[授權](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/COPYING.LESSER)。高風險候選 29、優先 3、無敵 33、禁詠唱 31。預設資料中 29 筆高風險在上述遊戲表均可驅散；1384 和 5546 只在禁詠唱，兩者均不可驅散。圖示 15024 的補充比對與貼入的分類分開。未內嵌 RSR 程式或預設表。匯入對應 BOM + LF 的 UTF-8 SHA-256 9096b88e71f7d4c481c5ed3249c4580d62deb368eb1030754596185d9591476a。Windows 換行及瀏覽器省略 BOM 可正規化；其他版本拒絕。
- [AE 角色快照](https://github.com/AEAssistDev/AEAssist/blob/96651da9f578d01132079a4302f9580825f2c1c8/src/AEAssist4.CombatRoutine.Contracts/CombatFrame/HeaderAndSnapshots.cs#L193-L209)、[來源查詢](https://github.com/AEAssistDev/AEAssist/blob/96651da9f578d01132079a4302f9580825f2c1c8/src/AEAssist4.CombatRoutine.Contracts/CombatFrame/FrameQuery.cs#L95-L120)、[事件契約](https://github.com/AEAssistDev/AEAssist/blob/96651da9f578d01132079a4302f9580825f2c1c8/src/AEAssist4.CombatRoutine.Contracts/CombatFrame/Events.cs)、[取樣來源](https://github.com/AEAssistDev/AEAssist/blob/96651da9f578d01132079a4302f9580825f2c1c8/src/AEAssist4/Framework/MemApi/MemApiCombatFrameSnapshotSource.cs#L250-L359)。事件契約有狀態新增／移除及來源序號，但核對的 CopyEvents 是動作請求序列，不把它視為可取用的逐狀態移除事件。該取樣器把參數限制到位元組，不能用以區分 1121／1122。僅參考資料欄位界線；未找到可援引的根授權，不移植 AE 原始碼或記憶體讀取。
- [BMR 角色狀態生命週期](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Data/ActorState.cs#L810-L844)：來源替換等也會產生移除。七絕 SID 來源見 [BSD 授權及各檔案](../THIRD-PARTY-NOTICES.txt)：絕妖星 61、絕伊甸 28、絕龍詩兩模組聯集 21、絕歐米茄 38、絕亞歷山大 30、絕巴哈 10、絕神兵 8；合併跨本重複後 188 個，均在上述表格，8 個無名。
- [cactbot O4S](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts) 用十六進位 568 即十進位 1384；單獨一筆不能代表 Omega 階段或目前朝向。僅辨識編號，不引入其腳本。

### O4S 補充對照

遊戲全表列出來源，現場只在 O4S（區域 698、內容 259）本人資料列附上相同標籤。下列說明是外部檔案的觸發條件，不是 Xaiver 收到的事件、目前階段或分工。名稱以本機遊戲為準。這八個補充編號不加入 ACT 清單、不改提示、驅散或任何操作。

- [本人取得及解除](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L242-L296)：0x564、565、566、1C6（1380、1381、1382、454），無階段條件。[1382 另有 Delta 分職責提示](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L905-L950)。
- [本人取得](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L792-L798)：0x24B（587）未限階段。[0x1C4（452）](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L848-L864)與 [0x569（1385）](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L953-L965) 限 Omega。
- [0x3FF（1023）](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L866-L884)：記錄取得者；只有本人提示分 Delta、Omega，不因變數名稱便認定該人一定是治療。
- [階段追蹤](https://github.com/OverlayPlugin/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L205-L234)依指定王讀條，不從上述狀態推斷。後四種只有取得觸發；前四種也沒有唯一實例或解除理由。本機只讀遊戲快照，未複製外部腳本。

## 驗收

離線測試把正式清單入口、狀態取樣和繪製接到模擬遊戲資料與 ImGui，測試超過 4096 列、不同來源、同狀態多筆、錯區、無名欄位、永久與部隊狀態、未知 ID、剪貼簿拒絕及儲存失敗。遊戲內需另驗本機資料表、實際顯示及剪貼簿。未證明新增控制能力，亦未更動既有處理。

## 來源整合（僅辨識）

在「狀態總覽 → 來源整合」以同一 SID 查看 Xaiver 自訂／範例、BMR 七絕、已貼入的 RSR 四類、已驗證的本機 AE 無敵／禁詠唱和 O4S 來源標籤。按「讀取 AE 狀態來源」才讀本機兩個固定快取，只保存在當次檢視；不更動四欄已儲存清單。不讀取 AE AoE 或死刑技能 AID。若某個 ID 不在客戶端表，仍留原編號以利核對；可依名稱、ID 或來源篩選。同一 ID 的多個分類同時列出，沒有以某個來源覆蓋其他來源。

來源整合頁可跨一般副本與高難作為查表基礎，但不是副本規則、判定完成或自動動作許可。技能讀條以及各副本自身的事件順序，仍走獨立的觀察入口。不改既有驅散、停手或移動流程。
