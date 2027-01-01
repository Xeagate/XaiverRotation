# 四坦克自動減傷候選
基於 075e0a95，與獨立敵方 AID 目錄及 BMR 合併；並未發行。RSR 7.5.8.30 的概念分離為本人死刑、團傷、一般承傷，不移植原始程式碼。ID 原始來源/衝突排除詳見 [XAIVER_RSR_DEFENSIVE_AID_ZH_TW.md](XAIVER_RSR_DEFENSIVE_AID_ZH_TW.md)。

## 一般副本亦可用（預設關閉）
- 四職「自動坦克減傷」獨立儲存。僅本機 PvE 副本內、正常戰鬥循環有合法插技、沒有手動讀條/待確認技能、未處於訓練/教學/時間軸武裝/自動追隨/起手時間軸（即使僅觀察但已武裝，第一版也保守讓位）。留原本職能打斷、自保優先，絕槍續劍與已承諾彈藥連段不搶插技。
- 本人死刑：讀正在施放、不可打斷且剩 0.6–3.5 秒的可信非衝突 AID，原生 CastTargetObjectId 必須精確等於本人；隊友死刑不觸發單體減傷。BMR 的無受擊者死刑倒數不作判據；新的有對象配對第二來源見文末。未知目標、不確定共同分攤、一般選敵、只看 BMR 倒數一律不猜。
- 團傷：可信 BMR active-module raidwide（剩 0.6–5 秒） 可使用同隊群減；不要求 BMR 才有功能。RSR area 候選仍須實際敵方不可打斷讀條（剩 0.6–5 秒）、非地板技、以來源為中心（self/無顯式目標）、施法距離 0 且範圍至少 30，且已辨識的附近存活隊友皆在該範圍內；窄範圍/目標指向或不明形狀不猜全隊。也不把 AID 候選本身當已確認全隊。Reprisal 只在已確認團傷來源在本人 5 公尺內、不已有該 debuff 時備選；裸 BMR 提示不對任意敵人使用。
- 多怪日常承傷：至少 3 個存活、已交戰、可攻擊、距本人至怪物碰撞邊緣 8 公尺內且敵方 TargetObjectId 確認攻擊本人，且本人 HP≤70%；已有個人減傷或無敵不重複套用。不自動開怪。
- 只在原生等級、職業、PvE Action、實際技能變招、開關、任務解鎖、原生可用與 CD/充能全部合格時送出。接受後至少 5 秒不連續疊減傷。每個確認施放以來源/AID/受擊者/讀條預計結束識別，等待有效狀態並阻止相同事件重複；BMR 單獨提示接受後鎖住直至觀察提示離開危險範圍或消失，避免停在同一倒數時重複施放。已有減傷若在預計命中前過期，不算有效覆蓋；不能保證高難度僅一顆減傷足夠。低等級技能降階按等級與原生變招驗證，TBN 需要 3000 MP，騎士盾陣需要 50 忠義。既有時間軸保留；不加入自動挑釁、退避、無敵、位移或治療。
- 自身互相重疊減傷／無敵由已觀察的本人狀態拒絕；團減已有群減狀態或讀條來源已有 Reprisal 則保留下一次。戰士群盾不消耗仍在身上的已知個人減傷。

## 技能與狀態核對
固定 [Action 表](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv)、[Status 表](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv)，配合 Square Enix 官方 [騎士](https://na.finalfantasyxiv.com/jobguide/paladin/)、[戰士](https://na.finalfantasyxiv.com/jobguide/warrior/)、[暗黑騎士](https://na.finalfantasyxiv.com/jobguide/darkknight/)、[絕槍戰士](https://na.finalfantasyxiv.com/jobguide/gunbreaker/) 技能說明：
- 騎士：3542/25746 盾陣、17/36920 哨兵/守禦、3540 Divine Veil 群盾；728/2674/2675、74/3829、1174、726/727。
- 戰士：3551/25751 原初直覺/血氣、44/36923 復仇/升級、7388 群盾；735/2678/2679/2680、89/3832、1857/1858、1457。
- 暗黑：7393 至黑之夜、3636/36927 暗影牆/升級、16471 群減；1178、2682、747/3835、1894。
- 絕槍：16161/25758 Heart of Stone/Corundum、16148/36935 星雲系列、16160 群減；1840/2683/2684、1834/3838、1839。
- 共通：7531 Rampart/71；7535 Reprisal/1193；其他已存在的團減 1826/1934/1951。任何候選不會選擇無敵，已見無敵狀態 82、88、409、810、811、1836、3255 亦保護。英文資料名稱是內部核對，不額外硬寫未核實的 UI 譯名。

這是保守版本，範圍不足/未被 AID 目錄收錄的讀條、無明確受擊者的死刑、幾何不足且無可靠 BMR 的團傷均不保證。如果使用者想手動疊強減、無敵或特定絕本流程，依原時間軸或手動操作。僅離線測試，不宣稱真實遊戲內完成施放。

離線驗證：C# 核心完整 suite 53 個 PASS 標記（含四坦政策、AID 目錄、BMR bridge）；Python distribution 539/539；Dalamud API15 Release 完整插件建置 0 警告/0 錯誤。未發布、未進遊戲實測。

12/24 文文調整：取消隊友單體減傷路徑。僅本人作為死刑對象才觸發自保；TBN 和石之心系列明確只對自己送出。團傷群體技能保留，隊友僅用於判斷群減覆蓋。

## 獨立雪仇（Reprisal）開關
- 四坦分職保存 `AutoReprisalJobs`，全新設定預設關閉。舊設定僅在首次遷移時，把已勾選自動坦克減傷的職業複製至雪仇集合（維持舊版含雪仇備援的同意範圍），之後兩個開關獨立，不再連動或重覆遷移。
- 僅雪仇開啟時，不使用自身死刑減傷、日常承傷減傷或各職群減。兩個皆開啟，符合原先精確團傷來源條件的雪仇優先於各職群減；仍保留本人死刑優先次序。沒有可靠原生讀條/敵方 AID/來源與 5 公尺範圍，或只有 BMR 團傷倒數，不使用雪仇。
- 保留原有確認讀條、合法插技、技能開關、等級 22、原生 PvE 角色職能 Action 7535、native CD/可用狀態、既有群減與有效雪仇 debuff 1193、時間軸/訓練/手動保護。同一次傷害以共用減傷收據及 5 秒等待去重，雪仇成功不再為同事件另開職業群減。未啟用戰鬥循環不會主動開怪或代放雪仇。

## 第二來源：BMR 本人死刑配對，以及四坦團減獨立開關（新候選）
- 保留原生 593 個可信非歧義死刑 AID、精確受擊者、敵方不可打斷讀條的第一來源。另接 BMR 同一筆即時預測：`Hints.NextDamageType`、`Hints.NextDamageIn`、`Hints.PredictedDamagePlayers` 都是排序後的 `PredictedDamage[0]`；只有該筆型別確定為 Tankbuster (1)，兩次取樣的型別、完整受擊者遮罩與時間一致誤差不超過 0.05 秒，且 `Hints.NextTankbusterDamageIn` 時間匹配，才確認第二來源。若團傷/其他機制在第一筆，絕不把其遮罩套給後續死刑；只有無對象倒數、遮罩缺失、資料跳變或雙插件衝突一律停用此來源。原生仍可獨立作業。
- 本機受擊者不是 MT/ST 或 Dalamud 隊伍列表順序推測：BMR [PartyState.PlayerSlot=0](https://github.com/Xeagate/BossmodReborn/blob/6fcd0576781cf70ad785f50789ba33ed73dc7437/BossMod/World/PartyState.cs) 是其已核實契約；[WorldStateGameSync.Party](https://github.com/Xeagate/BossmodReborn/blob/6fcd0576781cf70ad785f50789ba33ed73dc7437/BossMod/Game/WorldStateGameSync.Party.cs) 由本機 `PlayerState` 更新該 slot。以該 bit 確認後才綁本機 actor ID。端點定義核對 [IPCProvider.Hints](https://github.com/Xeagate/BossmodReborn/blob/6fcd0576781cf70ad785f50789ba33ed73dc7437/BossMod/Integrations/IPCProvider.Hints.cs)，亦核對本機獨立 BMR 7.5.8.3700 候選相同契約；不改 BMR 套件。未在真實戰鬥重放測試，亦不宣稱所有 BMR 模組具備受擊者預測。
- 仍保留自動坦克減傷 opt-in、原本 0.6 至 3.5 秒提前量、合法插技、已存在減傷、技能資源、時間軸優先等。原生同一事件優先；收據把同一 recipient、預估命中時間 1.5 秒內的原生/BMR 候選視為同事件。持續卡住的 BMR 倒數不重複觸發；不同來源和時序不明時保守漏發而非重交。團傷收據及雪仇獨立。
- 四坦「自動團減」為獨立開關 `AutoTankRaidwideJobs`。舊版含團減的 `AutoTankDefenseJobs` 只在第一次遷移時把已啟用四坦複製過來，之後各自保存。新設定兩者皆預設關閉。自動坦克減傷僅自身死刑/三隻以上日常承傷，自動團減才授權本職團體減傷，雪仇仍為獨立原生敵方讀條授權。
- 原生防禦技能的 [固定 Action.csv](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv) 及 2026-12-26 XIVAPI v2 實際列核對 21 個精確技能：同步等級騎士 Sentinel (17) 類別 38，戰士 Vengeance (44) 類別 44；不同於高等 Guardian (36920) 的 20、Damnation (36923) 的 22。Rampart (7531)/Reprisal (7535) 類別 113 且 IsRoleAction，其他 17 個職業列維持其精確類別。修正後不再因基礎及高等分類不同而錯誤排除同步等級減傷；仍嚴格核對 AID、等級、本人目標、職業、技能名稱及原生可用性。無敵另屬獨立功能，不在此授權。

## RSR 普通四人迷宮雙長減傷交錯候選（2027-01-01）
已直接核對 [RSR 主線 e02e7bb](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/tree/e02e7bb69403d176d42e29382df847e0eb1a7ea7)：
- `StateUpdater.cs` 219–260 行：坦克自身 3y 內受敵鎖定、近敵比例大於30%、至少一敵已交戰、敵數/HP 門檻；明確死刑則獨立。現有預防型拉怪仍以現有經授權的原生3y近距、本人HP下降、同一批敵人證據為準；保留原3敵/70%備援。
- `DRK_Reborn.cs` 172–223、`PLD_Reborn.cs` 242–271、`WAR_Reborn.cs` 254–282、`GNB_Reborn.cs` 177–206，以及 `ActionCooldownInfo.ElapsedAfter`：RSR 長減傷在 Rampart 可用或已進入CD至少60秒時優先，Rampart 在長減傷已進CD至少30秒時才輪替；未解鎖長減另處理。原 Xaiver 對四坦皆固定 Rampart 優先，沒有交錯。
- 維持已授權職業優先次序、精確原生技能等級/變招/解鎖/合法性，僅在本人HP高於30%、**確定普通四人拉怪新證據**及兩個長減傷原生時鐘可查時更改這兩顆的優先級及間隔。低HP、技能未解鎖/停用、時鐘未知保持原合法備援；真實本人死刑、團減/雪仇授權、時間軸保留、無敵及收據不變。不是直接覆蓋其他職業偏好或整套上游。
- 用實際原生 Find 連結測試驗證原版第一個新條件失敗，候選再驗證四坦Lv70/100、29.99/30、59.99/60秒、未知時鐘、低等級與低HP備援、舊版權限和既有高難度回歸。遊戲內的個別異常仍待實際事件診斷。
