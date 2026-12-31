# AI身位（BossModReborn，可選）

1. 在 BossModReborn 將跟隨對象設為自己、身位設為 **Any（不限）**，不要使用戰鬥預設。Xaiver 的 **AI身位** 開啟後會先將移動模式同步為 **只走身位**，讀回確認後再啟用自動移動；不會自行解除「暫停移動」。
2. 點擊插件左側「Xaiver時間軸」正下方的 **BossMod AI**，或在戰技懸浮窗右鍵 **AI身位**，都會開啟同一個繁體中文 AI 控制窗。這個視窗可調整 Xaiver 身位提示、真北與已載入 BossModReborn 的設定。未安裝 BossModReborn 時，身位提示與真北照常使用；不用外掛也能開窗，但不提供無安全路徑資料的自動走位。
3. 在 Xaiver 戰技懸浮窗開啟 **AI身位**。開啟後直接讀取 Xaiver 對目前目標判定的身位，不必手動指定側面或背面。要讓 Xaiver 施放技能，還要啟用 Xaiver 循環；關閉循環時，保持戰技懸浮窗開啟也能以手打的實際連段提供身位，但 Xaiver 不會代按技能。
4. 要把 **真北**當備案，開啟單一的「真北」選項。走到側面／背面就直接放對應武器技；沒走到，最多等 650 ms，只有真北在原生遊戲狀態合法且可用時才補，否則繼續出招。

自動選敵在 PvE 戰鬥中會先將遊戲目前目標同步到循環選出的敵人，再出招；手動選敵、練習模式、進戰前與時間軸接管時不強制切換。AI身位只為相同目標提出移動請求，不把純顯示的身位預判拿來走位。

Xaiver 只送暫時的側面／背面偏好，不指定落點、不注入移動。由 Xaiver 啟用的自動移動會在關閉 AI身位時停止。啟用期間會暫時禁止 BossMod 施放技能；若同時載入 RSR，也會暫停 RSR 的身位優先權，結束後恢復原設定。會查詢 BossModReborn 對目前位置和已回報路徑目的地的安全判定；若拒絕、介面不可用或失去有效目標，會撤回自己的暫時設定。避險和路徑仍由 BossModReborn 處理；它未辨識的機制不保證安全。PvP、練習模式、過場、時間軸接管、無方向目標與真北效果生效時不送請求。

繁體中文 AI 控制窗也可只讀顯示 BossModReborn 已辨識的團傷、坦克重擊及位置安全狀態，不會依這些資料自動施放減傷；插件未提供資料時不猜測。

[BossModReborn 的身位路徑檢查](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/AI/AIBehaviour.cs#L326-L356) · [暫時設定與安全 IPC](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Framework/IPCProvider.cs#L250-L298)

若 Xaiver 已辨識側面或背面技能，但無法確認目前角度，僅在目標一致、位置座標有效時將身位交給 BossModReborn 判定；仍須通過既有安全檢查。不會因為角度不明而自動施放真北。

「BossMod AI → 移動與身位」可選 **MappingTheRealm 木人走位備援**（預設關閉）。只有訓練木人、已在近戰範圍且 BossModReborn 尚無路徑時才會透過 MappingTheRealm 的相容介面請求路徑。也接受舊版 vnavmesh 獨立載入；兩者同時載入或缺少六個相容端點時不會請求。路徑必須通過 BossModReborn 的逐段安全檢查；若沒有安全路徑、BossModReborn 開始導航、切換目標或玩家手動移動，備援不接管或停止自己發出的路徑。未安裝尋路插件時不影響原本的功能。尋路插件更換、重載或失去連線時，放棄舊查詢與路線權限，不中止可能由新提供者接手的路線。狀態「介面已就緒」只表示已確認載入與相容 IPC，並非遊戲路線已驗證。

[MappingTheRealm 2.0.0.7 相容介面原始碼](https://github.com/PunishXIV/MappingTheRealm/blob/2.0.0.7/MappingTheRealm/Compatibility/LegacyNavigationIpc.cs)
