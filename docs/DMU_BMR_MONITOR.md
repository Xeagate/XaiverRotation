# 絕妖星：比對 BossModReborn 動靜提示

在「副本機制」頁的「副本模組預測」區，比對本人加速度炸彈倒數與 BMR 當下提示。只有靜／動的文字對照，不是自動處理，也不把消失當作解除。沒有提供面向、跳躍、停手、選取、恢復或時間軸寫入。

## 比對條件

- 進戰、本人存活、區域 1363、副本 1094、啟用 DMU 模組、八人小隊中本人身分唯一、兩個指定 NPC 各有唯一實例。
- 本人只有一筆 5546、剩餘 0 至 7 秒（不含 0）。若有實際來源，只接受上述 NPC。無來源／空來源標記僅能顯示，不能認定來源。
- 讀取模式、倒數、再讀模式，兩次模式都為 1 或都為 3，兩個倒數相差不超過 0.35 秒。觀察至少 100 ms、跨樣本不超過 350 ms，同一見證組的倒數須同步遞減。時間回退、條件不符、身分切換、重複狀態或失去資料時立即隱藏結論。
- 以上時間是本頁的比對容差，不是機制施放時機。即使倒數相同，仍不能證明 BMR 模式來源就是這筆 5546。

## 資料邊界

依據 [BossmodReborn 30dea8fa](https://github.com/Xeagate/BossmodReborn/tree/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod)：

- Framework/IPCProvider.cs 的 ActiveModuleType、Hints.SpecialModeType、Hints.SpecialModeIn 僅提供模組類型與彙整後的提示；ForbiddenDirectionsCount 也不是面向幾何。
- Modules/Dawntrail/Ultimate/DMU/Phase4.cs 的分組與 Components/StayMove.cs 的動靜映射留在 BMR 內部。BossModule/AIHints.cs 取優先提示，不提供原始狀態實例。Data/ActorState.cs 也可能在物件移除或狀態來源變更時送出消失通知。
- [PromeRadar IPC v1](https://github.com/PromeRotation/MasterPlayer/blob/main/docs/PromeRadarIPC.md) 的移動占用不是個人炸彈判定。PT99 專用選敵欄位不適用此副本。
- 目前沒有已核實的公共事件可同時佐證當次戰鬥、階段、玩家、分組、唯一狀態實例與解除順序。不得用剩餘秒數、快照消失、文字、其他玩家的效果或逾時代替該證據。

離線測試：RotationEngine.SmokeTests 的 XaiverDmuBossModMonitorTests，以及 tests/distribution/test_bossmod_encounter_panel.py 的入口與唯讀檢查。實機 IPC 配對與遊戲畫面另待驗證。
