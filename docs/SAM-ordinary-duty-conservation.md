# 武士殘血目標節流（普通副本，獨立正向證據）

本次只修正普通副本王瀕死時仍硬掛彼岸花、專門準備雪閃及開全新意氣衝天的問題。不是時間軸預測，不改現有真北、讀條取消、技能施放、移動、天眼通、連段、閃／劍氣、已獲得的奧義或重複技，也不導入 AE 的避險系統。正常 GCD、同步後解鎖、個別技能及手動爆發開關，仍由原生檢查負責。原已啟用／等待／重試的時間軸（FF Logs／PTL／專用軸）優先，整體保留原循環。

## 依據及限制

參考已合併 AEAssist #261（50f0c41eda91666d5b5617592879e61800064b15）的殘血規則及正向 BNpcBase.Rank 2 或 6 判定，但不使用其 HP 20 倍推測 Boss 的後備規則。遊戲資料以 xivapi/ffxiv-datamining 5d45773d35a859bf2ea25c20616554cb508bc5ae 的 `csv/en/BNpcBase.csv` 和 `csv/en/ContentFinderCondition.csv` 核對，SHA256 分別為 b9724377024e8eb69a22c43318e52f0ea0b74b8f64ef0cc74ca1c8fc86b4e7cc 與 55fd8f64a9eef3d6443c5e5d6000ed0545bcd26aa686a9d403a784d74ce67dfa。BossMod Reborn 來源 3d0f3531f9f89eb1348ccedd02668675c9efa63c 的 OID/ModuleInfo 對應下列普通王。

| 遊戲項目 | CFC／Territory | BNpcBase／Rank | 確認普通條件 |
|---|---|---|---|
| Ihuykatumu / Prime Punutiy | 826 / 1167 | 16784 (0x4190) / 6 | Dungeon、LevelingRoulette |
| Worqor Zormor / Ryoqor Terteh | 824 / 1193 | 16729 (0x4159) / 6 | Dungeon、LevelingRoulette |
| The Ageless Necropolis / Necron | 1061 / 1295 | 18544 (0x4870) / 2 | Trial、TrialRoulette |

三個舊極本（CFC 68／91／693：Ultima's Bane、Thordan's Reign、Hades's Elegy）、新 Necron's Embrace（1062）及舊 Alexander Savage（119／150）均可有 HighEndDuty=False，因此不能僅用 HighEndDuty 欄位作為普通副本保證；它們沒有對應普通 Roulette 旗標。絕巴哈（CFC 280）本身是不同分類（ContentType 28、HighEndDuty=True）。Rank 0 也包括一般敵人、增援、Helper，未確認可泛化為厚血小怪分類，此版不採用 35% 小怪規則，也不把未知資料當已確認。

實際只讀：已載入遊戲副本 CFC 及 territory 必須一致、BoundByDuty 任一原生旗標、非 HighEnd／PvP、可進入一般 duty finder，且只接受正向對應一般輪抽欄位（Dungeon、Trial 或 Normal/Alliance Raid）。目標仍需原生敵對、可受傷、正在交戰、活著、有有效 HP、BNpcBase 與 NameId，排除木人，重複確認當前目標及 HP 未變，沒有跨 actor 快取。

- 生命值 ≤8%：不續彼岸花、也不只為彼岸花準備雪閃。
- 生命值 ≤4%：保留新的意氣衝天，不擋已獲得爆發技與資源技。
- 固定開場缺少這些前提時安全回到原一般選招，不跳過強制步驟或卡 GCD；其他操作不變。
- 資料缺失／未知、訓練、未解鎖、錯誤副本、原生資料異動、任何已啟用時間軸皆維持原有行為。

離線測試包含精確邊界、整數溢位保護、舊極本／舊零式反例、普通類別、木人、未知資料、目標／HP 變更、技能可用性、時間軸、固定開場回退及原有重複技保護。尚未以實機團練驗證。
