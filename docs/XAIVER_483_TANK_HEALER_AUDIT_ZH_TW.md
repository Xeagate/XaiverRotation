# Xaiver Rotation 0.1.483｜四坦克、四治療職能稽核
基準：`249cd6c03e58cb79c9632c4538b86506eb68fc03`。獨立雲端測試，沒有操作玩家電腦、遊戲或正式發布。以下「通過」指原始碼連結原生介面模擬、政策回歸或離線重播，並非實際伺服器送技結果。

## 八職個別檢查

| 職業 | 已核對的實際原始碼路徑與測試 | 結論 |
|---|---|---|
| 騎士 PLD | 原生 GCD 連段、Confiteor 後續三劍、Supplication/Sepulchre 轉換、忠義資源及等級同步；與戰士合計 103/103 複合轉換交接。未完成職業任務時 Rage 原生合法替代、目標／距離／冷卻、兩個設定開關通過。隊伍減傷顯示政策 44,118 斷言。 | 未新增已證實缺陷；完整實戰爆發未驗證。 |
| 戰士 WAR | Tempest、免費／付費怒氣消耗與 Infuriate 壓力 73/73；先保留合法資源後續、Lv72/80/100 轉換在上述 103/103 中；普通與高難減傷同時機不同消耗〔Shake It Off／Rampart〕14/14、7/7。 | 未重複列入早前已修缺陷；完整實戰爆發未驗證。 |
| 黑暗騎士 DRK | Lv70 血量資源、3–20y 傷殘原生替代、拒絕收據與 3→2 群怪交接、TBN MP 預留、Salted Earth 目標／地面／移動；Shadowbringer 充能及插技次序 57/57。共用四坦原生充能 62/62；四坦提前送 GCD／接近情境 143/143。 | 暫無新已證實缺陷；伺服器位置與實際延遲仍需實測。 |
| 絕槍戰士 GNB | 獨立 Double Down 開關 17/17、Fang／Reign／Double Down 提前送優先 32/32；連段未完成保留、合法 Reign 與 Fang 優先、低等級及無效轉換由專門原生模擬通過。 | 暫無新已證實缺陷；完整 No Mercy 實際循環未驗證。 |
| 白魔法師 WHM | 生死優先、百合／苦難之心、Glare IV 時效、Assize 半徑原生資料確為 20y；四治療原生選擇 55/55、淨化交接 90/90（共同測試）。 | 證實 Tetragrammaton 充能誤判、以及已接受但效果尚未到達時相同目標重複消耗。 |
| 學者 SCH | 妖精遺失與重新召喚／UI 設定獨立 19 組；Lustrate 收據、Aetherflow 保留、Chain Stratagem 已在目標生效不重疊、Impact 跟進；四治療 55/55 與淨化 90/90。 | 無新已證實缺陷；能量吸取取捨不當成硬性錯誤。 |
| 占星術士 AST | Divination／Oracle 本人與隊友狀態分離、Lord 優先與已明確要求的焦點發牌、Lightspeed 及 Essential Dignity／Celestial Intersection；四治療 55/55、淨化90/90。 | 證實 Essential Dignity、Celestial Intersection、Lightspeed 原生充能誤判；Essential Dignity 重複消耗。 |
| 賢者 SGE | 已歸屬／手動 Eukrasia 不誤消耗，預先佇列保留有效 DoT 且不會阻塞真正可用 GCD（12 項原生優先路徑）；群體 DoT 23/23；Addersgall 及 Taurochole／Druochole 收據、四治療55/55、淨化90/90。 | 證實 Phlegma 三級充能誤判，以及仍有充能但獨立冷卻鐘運轉時的提前送技被錯誤拒絕。 |

共同政策：四坦目標遺失時僅保留原有可合法使用的獨立防禦、不變更目標、不送攻擊；精確讀條／個人坦克死刑／全隊傷害、native/BMR 不重複、先前接受／拒絕分離。全職共通 21 職適配器與 210 PvE 案例各兩輪、4200 等級及任務同步案例、84 次 3→2 群怪隊列失效及 84 次 3→2→3 恢復；168 個爆發時序**模型**情境／480 個模型覆蓋窗口，非實跑 DPS 循環。未把不同職能共用測試重複加總當成單獨新證據。

## 新缺陷與獨立修復證據
以下皆基於相同 .483，候選未發布。
1. **四治療中的 WHM／AST／SGE 充能**：原生回傳可用狀態仍可能沒有剩餘充能。逐段連續接受 2 或 3 次後，舊路徑仍反覆選空充能，甚至掩蓋合法替代。實際 Resolve 及最終送出閘門、真實充能政策：舊 67/148 → 新 148/148；低等級只有正常獨立冷卻的動作維持原流程；未知最大值不是可用證據。候選 `47faadc5dcfa3f1790442673e00ae72952ae04cc`。
2. **SGE Phlegma 提早 GCD**：三個等級原生列 24289、24307、24313；原生冷卻群組 14、共享 58（API 索引 13、57）。剩餘一充能與獨立計時器同時運作時原路徑拒絕。實際共享佇列 Ready/TrySubmit 舊 35/66 → 新 66/66；只准正確已學習轉換、2 的最大充能、正值剩餘、啟用、目標／距離／原生狀態、插技鎖與單一收據全部有效。候選 `16bdef27a60fad7a6bc82be609ce9ef8c40b9b51`。
3. **WHM Tetragrammaton / AST Essential Dignity 同一目標治療收據**：原生已接受，700ms 後 HP 仍未更新，舊路徑會再次消耗相同直接治療且搶去其他合法行為。實際治療選擇、已接受分支與既有 1.5s 效果收據：舊 19/25 → 新 25/25。僅這兩項治療使用原先 SCH／SGE 已經使用的同一收據原則；不同目標、實際 HP 變化至少 1%、到期、拒絕送技、緊急 Benediction 及 Celestial Intersection 不被阻擋。候選 `8acef41b99adb49ade384a97dbdf26ff48283bc8`。

三個候選各通過原有相關原生路徑與發行檢查 745/745。候選彼此離線 cherry-pick 無衝突。合併版本的完整 Windows/API15 發行 CI 仍由正式發布流程驗證，不可用個別測試取代。

## 來源比較與整體結果

- 精確 [RotationSolverReborn e02e7bb](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/tree/e02e7bb69403d176d42e29382df847e0eb1a7ea7/RotationSolver/Rotations) 八個職業的 `*_Reborn.cs` 實際讀取。RSR 的 PLD 魔法／Atonement 連段、WAR Infuriate 剩餘充能、DRK Shadowbringer 充能與團爆、GNB 連段與 Reign、WHM Tetra、AST ED 多充能、SGE Phlegma 充能的可用判斷皆比較。未直接搬運不同的爆發或防禦策略。
- [AEAssist ee97472](https://github.com/AEAssistDev/AEAssist/tree/ee97472/acr/src) 讀取 PLD、GNB GCD 規則、WAR、DRK 插技規則、WHM、SCH、AST 治療、SGE 傷害原始碼；AST 直接治療 1500ms 同目標收據保護特別對照。不同插件的手動授權／地城策略不直接等同自身的合法性要求。
- [原生 Action.csv 5d45773](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv) 與官方 [白魔法師](https://na.finalfantasyxiv.com/jobguide/whitemage/)、[占星術士](https://na.finalfantasyxiv.com/jobguide/astrologian/)、[賢者](https://na.finalfantasyxiv.com/jobguide/sage/) 技能說明校對等級、充能、範圍及原生身份。原生目標、技能設定、冷卻／資源、移動及實際收據閘門不可繞過。
- **精確 .483 原始基準完整 core 工作流程 94/94 執行成功（含 745/745 發行檢查）；0 測試指令失敗。** 某些舊原生模擬生成檔有既有 nullable／未賦值警告，不聲稱整套零警告。
- 仍未驗證：各職在正式服打樁／副本內的真實連續開場、60/120 秒技能使用及伺服器效果時間、實際延遲分布與位置封包、真人隊友治療反應、完整團本機制／實戰 DPS。不得稱八職的實戰循環已經完全測妥，只能稱上述原始碼與離線回歸已執行完畢。
