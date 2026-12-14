# Xaiver 內建機制提示：O4S、絕妖星亂舞 P4

在「副本機制 → Xaiver 內建機制提示」看遊戲中的讀條。倒數是離讀條結束還有幾秒，不是命中時間。此處不需 ACT、RSR、PR 或 BMR，與下方 BMR 預測、手動清單、ACT 本人狀態紀錄分離。未新增任何操作或自動反應。

|區域／副本|階段的現場依據|此版提示|
|---|---|---|
|698／259|O4S P1，BNpcName 6052|9211 火停止移動、9212 冰保持移動、9213 雷遠離。不是所有火冰雷。|
|698／259|O4S P2，BNpcName 6055|9259、9260、9261 為大十字 Alpha、Delta、Omega。|
|1363／1094|絕妖星 P4，BaseId 0x4C36／0x482B|Neo 47892 大十字及 Kefka 49738 全隊傷害。只在 Neo 該次讀條期間、同一角色唯一有效 2056 才另標當下真（1122）或假（1121）。|

- 原有框架觀察器每 125 毫秒以純數值取樣，區分 NPC 的詠唱與角色狀態，不留遊戲物件參照。以區域、副本、本人、角色與技能共同確認；不依賴本地化名字、選中目標或時間猜階段。不能選中的機制角色仍可能詠唱。
- 只保留本次讀條。重複取樣不延後原倒數；兩個不同來源可並列，同類角色不唯一、O4S 跨階衝突則不猜。缺失讀條立即清除，超過 400 毫秒未更新不顯示。換人、換區、團滅、完成、死亡、脫戰、轉場、讀取失敗、時間倒退均清除，沒有補發。
- 2056 是 Neo 當下的狀態，不代表該次判定、更不是本人的加速度炸彈指派。不同批次可能交錯；不把角色狀態和 5546 自行配對，不把消失判定為成功或恢復。未涵蓋完整副本，沒有對應資料就等待。

### 絕妖星 P4：本人 5546 的連續觀察

- 上方原始狀態回答「我現在有沒有這個狀態」。這裡另標「本人 5546 連續觀察」，只表示看到同一名本人的取樣從無到有，且倒數有持續減少。區分最後 7 秒內外，並非短／長批次。沒有這行時仍可看原始狀態。
- 僅限 1363／1094、進戰、本人存活、Neo 和 P4 Kefka 各一位且不見 P5。至少兩幀無此狀態，再兩幀同來源單筆、參數為 0、計時有效且遞減。缺幀超過 400 ms、凍結、重掛、預計終點漂移逾 250 ms、重複、死亡、換人、換角色情境、轉場或讀取中斷均不續用舊資料。畫面重讀只可否決當前觀察。
- 無來源或空來源標記只顯示「遊戲未提供來源」。只有來源明確為同一 Neo，且前後兩次取樣都在同一段持續推進的 47892 讀條，唯一有效 2056 標記相同，才附註當時看見的標記。與後續讀條混淆時隱藏該附註。沒有把同期讀條轉成本人的真假或動靜指派。
- [讀條分組與狀態目標](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/Phase4.cs#L26-L141)、[元素事件](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/Phase4.cs#L475-L489)、[炸彈提示](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/Phase4.cs#L643-L694)、[團隊階段](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/DMUStates.cs#L378-L422)、[狀態編號與來源](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/DMUEnums.cs#L339-L350) 只作參照。遊戲可能不提供來源，並非每次都能標記。8 人中的四次狀態消失、四次元素事件不能證明本人的單次機制結果。
- 取樣不等於事件，無法辨認兩幀間覆掛且參數、來源與預計期限完全相同的情況。狀態消失或倒數歸零只清除該行。ACT 本人的取得／移除事件、BMR 同期模式仍在各自入口，不互相代替，不會自動操作。僅完成離線模擬，不代表遊戲實測。

## 參考與權利界線

僅比對可觀察規則、公開介面、數字與作用域。獨立實作，不內嵌第三方程式碼、規則庫或腳本，不增加套件。下列授權說明限於核對的版本與檔案。

- [BMR 模組管理](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/BossModule/BossModuleManager.cs#L72-L185)、[元件生命週期](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/BossModule/BossModule.cs#L113-L185)、[DMU 階段角色](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/DMU.cs)、[編號](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/DMUEnums.cs)、[P4](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Dawntrail/Ultimate/DMU/Phase4.cs#L1-L92)：[BSD 3-Clause](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/LICENSE)。參考分階段與觀察者的邊界，不把 IPC 的最近提示當作個人指派。
- [RSR 7.5.8.22 清單](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/UI/MainWindow/MainWindow_List.cs#L87-L207)、[敵方技能](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/UI/MainWindow/MainWindow_List.cs#L372-L433)、[適用範圍](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/RotationSolver.json)：[LGPL v3](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/COPYING.LESSER)。分類不是高難副本的判定依據；自訂 ID 不賦予執行或預測能力。
- [PR 狀態事件](https://github.com/PromeRotation/PromeRotation-Docs/blob/63349994ef854326e3863facfa3bc047877e8a82/API/11-事件与网络-Events-and-Network/事件订阅-EventSubscription.md#L172-L212)、[MasterPlayer P4](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/DawntrailUltimate/BozjaEncounter.DMUP4.cs#L143-L166) 與使用者提供的 Miruku PTL v1.0.2 第四段 P4 停手腳本：觀察到來源配對與按時間分批，但移除訊號不能唯一核對每個實例。本版不執行腳本或移植程式；未確認有通用再利用授權。
- [O4S 元素及大十字對照](https://github.com/quisquous/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/ui/raidboss/data/04-sb/raid/o4s.ts#L156-L235)，cactbot [Apache 2.0](https://github.com/quisquous/cactbot/blob/8d12b650896aed42e56bcfe07c8580426ab2b9f8/LICENSE)。另比對 [遊戲資料](https://github.com/xivapi/ffxiv-datamining/tree/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en) ContentFinderCondition、BNpcName、Action；只核對 ID、名稱、讀條欄位，不重發表格。使用既有 [Dalamud API](https://github.com/goatcorp/Dalamud/tree/ccac3bfac84ca2538148ede23ff390c1bf1197e9/Dalamud/Game/ClientState) 公開介面，不內嵌其實作。

## 驗證

執行 dotnet run --project tests/RotationEngine.SmokeTests。以替身資料驅動實際的 XaiverEncounterObservation.Observe → XaiverBossModEncounterPanel.DrawRaidMechanics，攔截顯示文字。另以 API 15 建置驗證接線。不代表遊戲內已驗證角色、實際狀態持續時間、延遲或顯示效果。
