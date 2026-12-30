# 機工低等級整備備援（獨立候選，未發布）

正式基準 `b86410eccb8ce13b5c428326e38ee89710a02cc6` (0.1.449.0), tree `a355d975cb790024ba897497d85b83f17248eb8a`。參考 RSR PR #1466 [c5e482b0](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/commit/c5e482b0a0289c96372225ded50156a558fc2ed9), `RotationSolver/Rotations/Ranged/Machinist/MCH_Reborn.cs` L173：只有未達鑽頭等級／任務條件且下一發為狙擊彈才可備援。群體 Spread Shot 門檻、超荷、工具充能、其他職業不納入此次修改。

既有兩個整備插技點只看 Hot Shot/Air Anchor/Drill/Saw 就緒，原生連技狙擊彈在低同步且 Hot Shot 冷卻時未納入。此次新增原生證明，仍由原本 TryPrepareTool / GetReadyAction / SubmitAction 發送，既有工具優先、原本充能及插技判斷不改；熱量／電量預測及 GCD 選擇不改。鑽頭 16498 Lv58、任務 UnlockLink 67246 及加熱狙擊彈 7413 Lv64／無任務源見既有 `MCH_FINITE_WINDOW_EVIDENCE_75_ZH_TW.md` 的固定 Action blob。缺少必要資料、任務未知、已學會或原生可用鑽頭、任一工具已就緒、群體模式均不使用這個備援。

限制：僅當地同一現行選中有效敵對目標及原生物件位址、合法原生連技前置與倒數、實際武器技時鐘／可插技數、狙擊彈主列及調整列、技能開關、原生射程與視線、原生 readiness、電量不溢出、無重複狀態。整備發送前再次檢驗並重讀整備可用性。未新增動作發送或預測將來任務解鎖。來源連接/合成離線測試不等同玩家實戰；尚未做遊戲內驗證。不自動安裝或發布。
