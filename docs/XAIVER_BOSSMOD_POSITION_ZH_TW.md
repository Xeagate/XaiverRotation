# AI身位（BossModReborn，可選）

1. 在 BossModReborn 開啟自動移動 AI，選 **Positional only（只走身位）**，身位設定為 **Any（不限）**，不選戰鬥預設。若同時載入 Rotation Solver Reborn，請關閉 BossModReborn 的「使用 RSR 的身位」以免兩個來源同時指揮。
2. 右鍵 **AI身位** 可以切換 BossModReborn 的 AI 控制窗；懸浮窗會顯示未載入、移動暫停、正在前往、無路徑等狀態。
3. 在 Xaiver 戰技懸浮窗開啟 **AI身位**。要讓 Xaiver 施放技能，還要啟用 Xaiver 循環；關閉循環時，保持戰技懸浮窗開啟也能以手打的實際連段提供身位，但 Xaiver 不會代按技能。
4. 要把 **真北**當備案，保留「真北」與「判定真北」啟用。走到側面／背面就直接放對應武器技；沒走到，最多等 650 ms，只有真北在原生遊戲狀態合法且可用時才補，否則繼續出招。

自動選敵在 PvE 戰鬥中會先將遊戲目前目標同步到循環選出的敵人，再出招；手動選敵、練習模式、進戰前與時間軸接管時不強制切換。AI身位只為相同目標提出移動請求，不把純顯示的身位預判拿來走位。

Xaiver 只送暫時的側面／背面偏好，不指定落點、不注入移動，也不切換 BossModReborn 的 AI 模式。會查詢 BossModReborn 對目前位置和已回報路徑目的地的安全判定；若拒絕、介面不可用或失去有效目標，會撤回自己的暫時設定。避險和路徑仍由 BossModReborn 處理；它未辨識的機制不保證安全。PvP、練習模式、過場、時間軸接管、無方向目標與真北效果生效時不送請求。

[BossModReborn 的身位路徑檢查](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/AI/AIBehaviour.cs#L326-L356) · [暫時設定與安全 IPC](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Framework/IPCProvider.cs#L250-L298)
