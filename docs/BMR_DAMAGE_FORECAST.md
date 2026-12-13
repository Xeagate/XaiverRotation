# 副本機制：傷害預測（只讀）

相容 [BossModReborn 的公開 IPC](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Framework/IPCProvider.cs#L171-L239)。只在已安裝、已啟用副本模組時，分別顯示近期的全隊傷害和坦克重擊；不能推定是本人中招。每類只列一個最早有效的倒數，括號中是來源：

- 時間軸：Timeline.NextRaidwideIn、Timeline.NextTankbusterIn。
- 分類提示：Hints.NextRaidwideDamageIn、Hints.NextTankbusterDamageIn。
- 最近傷害：Hints.NextDamageType 的兩次讀值與類別一致時，才採用其間的 Hints.NextDamageIn。依 [型別定義](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/BossModule/AIHints.cs#L88-L94) 1 為重擊、2 為全隊，分攤與未知類別不採用。

各來源獨立驗證，不用非有限、非正數、超過 120 秒或缺失的倒數。近似時間不代表同一事件；僅供觀察，不寫入自動減傷、時間軸或移動。其餘五類時間軸維持不變。

對照 [RSR 7.5.8.22 BossModUpdater](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Updaters/BossModUpdater.cs#L113-L156) 的公開端點用途；Xaiver 自行實作，不需安裝 RSR，不讀 RSR 設定。RSR 的可編輯清單是另一項功能，無須依賴副本預測。
