# 副本機制 → 狀態與敵方技能清單

這是獨立觀察清單，不是技能開關或 BMR 預測。只在展開清單時比對本人狀態，以及目前可攻擊敵方目標的狀態和讀條 ID。顯示「本人」、「目標」或「目標讀條」只表示同 ID，不能推論機制來源、命中或處理方式。沒有 BMR、RSR 也可以用。

- 狀態分成無敵、優先關注、可驅散負面狀態、禁詠唱關注；敵方技能分成重擊、範圍、擊退與停詠唱關注。
- 選擇分類，輸入遊戲語言的名稱或 ID 可篩選已存清單。按「查表新增」才查遊戲表格，數字會精確查 ID。每頁列十筆。查表只列可加入項目，敵方限有讀條的非玩家 PvE 技能；可驅散狀態須有遊戲資料標記。
- 與 [RSR 7.5.8.22 清單](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/UI/MainWindow/MainWindow_List.cs#L169-L207) 以單類別數字陣列互通，例如優先關注：[1384,5546]。複製一類，再選對應類別「貼上合併」。格式不包含分類資訊，若同 ID 在兩種表都存在，無法自動分出來源。「貼上合併」只接受可查得的 ID；缺列、格式錯或超過限制時整批不改。重設需再確認，僅還原這個分類。清單存入 Xaiver 的設定，不改其他插件。
- 本版不是 RSR 全庫。Xaiver 提供少量可編輯範例，非全副本保證；不直接讀 RSR 本機檔案，不擷取其清單或變更技能／移動邏輯。

示例依據：[遊戲狀態表](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv)、[O4N](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Stormblood/Raid/O4NExdeath/O4NExdeath.cs) 及 [UCoB](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBEnums.cs) 的狀態、讀條與機制分類。加速度炸彈只放在優先關注，絕妖星的 5546 本身不是動／靜判定。
