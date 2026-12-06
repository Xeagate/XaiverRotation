# Xaiver 的 BossModReborn 整合範圍

從側欄「Xaiver時間軸」下方開啟「BossMod AI」。同一個繁體中文視窗分為「移動與身位」和「副本機制」。

| 功能 | 目前提供 | 是否需要 BossModReborn |
|---|---|---|
| 身位提示、木人側背位置判定、真北備援、目前目標與附近敵人的讀條 | Xaiver 直接讀取客戶端資料；先列目前目標，其餘依剩餘時間排序，最多 8 筆 | 否 |
| 移動模式、移動安全、只走身位 | 透過公開介面控制 BossModReborn | 是 |
| 團傷、坦克重擊、擊退、不可攻擊及易傷階段 | 讀取運作中副本模組的下一個時間點，不會執行任何排程 | 是 |
| 全部副本模組、獨立走位引擎、原版繪圖、錄影回放與戰鬥預設編輯 | 尚未內嵌。這個頁面不會把 BossModReborn 變成 Xaiver 的內部引擎 | 原版功能仍由 BossModReborn 提供 |

這是公開介面整合，不是完整移植。副本頁只顯示目前即可讀到的資料；未載入模組、版本未提供介面、讀到無效或過期的倒數時，不預測結果，也不修改 Xaiver時間軸。

## 之後若要拆出獨立機制核心

- 先分離遊戲事件、模組狀態與純計算，再用回放模型驗證一批代表性副本。避免把原本插件的初始化、全域指令、移動或技能控制照搬到同一個載入流程。
- 其中走位、場地顯示及機制時序必須在國際服客戶端另外驗收。不得把模組讀得到或離線測試通過寫成已驗證所有副本。
- 若分發上游代碼或組件，應保留 BSD 著作權通知及相應的第三方授權；本版僅改寫並內嵌 BMR 7.5.8.15 的側背幾何評分，並將授權原文納入安裝包；未捆綁上游 DLL、走位引擎或其他模組。

參考：[上游公開介面](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Framework/IPCProvider.cs)、[上游授權](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/LICENSE)與[第三方通知](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/THIRD_PARTY_NOTICES.md)。

## 獨立木人路線預覽

「移動與身位」在選取訓練木人時，可以預覽側面或背面短路線。Xaiver 用已內嵌的身位評分、客戶端地面與障礙查詢檢查候選路線；不需要 BossModReborn 或 vnavmesh。這只顯示地形候選線，不評估副本機制、不下移動指令，也不會取代現有兩種自動走位。

預覽沿同一條線步行時只顯示剩餘路段；偏離路線、切換目標或時間到就取消。選用的 vnavmesh 木人備援共用路線進度判斷；沒前進、危險或手動介入會停止 Xaiver 自己發出的路線，不會中止其他路線。預覽依然不會送出移動。
