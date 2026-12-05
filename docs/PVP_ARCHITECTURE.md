# PvP 唯讀參考架構

本功能列出 21 個標準戰鬥職業的職業分類、客戶端 PvP 技能索引及官方指南連結（目錄資料）。它不是 PvP 循環或練習模式，不計算下一招、不選取目標、不送出技能，也不開啟熱鍵、按鍵模擬、移動、IPC 或時間軸重播。練習模式維持 PvE 專用。限職、非戰鬥職和未知職業不會有 PvP 檔案。

來源：[Lodestone 官方 PvP 職業指南](https://na.finalfantasyxiv.com/jobguide/pvp/)（核對五個職業分類及 21 個職業、各職 `#pvp` 路徑）及 [遊戲 ClassJob 表](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ClassJob.csv)（核對職業列號、簡稱和底層職業分類；底層遠程分類須以官方指南拆分物理與魔法）。不硬編目前版本的威力、技能優先序或冷卻時間。

## 接線約定

- `XaiverPvpCatalog.Jobs` 可用於檢視所有職業。 `Inspect(jobRow, inPvp)` 明確回傳 `OutsidePvp`、`UnsupportedJob` 或 `ReferenceOnly`，不回傳可執行狀態。
- 若顯示遊戲技能資料，以 `AllowsAction(jobRow, evidence)` 篩選後只做顯示。必須為非零技能列及遊戲資料 PvP 標記，且玩家技能的直接職業列與已知職業一致。沒有直接職業列時，只接受經過核對的職業分類映射，或有明確核對的共享 PvP 角色技能。未核對的共享、職業分類或 NPC 列先不列；不可推測分類欄位的預設值。
- 技能資料的存在不表示目前能使用，不作為練習提示、技能循環、目標選擇或送出的一環。實機介面和地區資料差異仍待驗收。

## Xaiver 介面

從主視窗開啟「職業循環求解器 → PvP 職業參考」。每個職業的技能索引取自當前客戶端資料表，首版只顯示明確屬於該職業、且標為 PvP 的玩家技能。共用或尚未確認的變招列不納入，以免將同名 PvE 技能或不完整資料誤認為循環建議。
