# 機工士 Lv70 有限攻擊窗｜離線研究候選（不啟用遊戲）

**7.5 後續核對：** [來源證據報告](MCH_FINITE_WINDOW_EVIDENCE_75_ZH_TW.md) 額外列出可核對的直接威力小計；本頁的合成分數依然不是威力、真實傷害或 DPS。沒有經驗證的錄製匯入流程時，`Synthetic=false` 會被拒絕，不等同正式實戰資料。

## 目的與證據
這是獨立的 Simulation 研究，不修改 Rotation 的技能執行、編輯器、時間軸、選敵或現有循環。參考概念：[AEAssist 1.7 BLM micro-rollout, 20c775dd, lines 395–455](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/acr/src/AEAssist.ACR.BlackMageAI/BlackMageMicroRollout.cs#L395-L455)，僅採用有限視野比較候選收益的概念，未移植程式、狀態或常數。

* 現有 `XaiverUcobRaidPreview` 與 `XaiverUcobP3Downtime` 已核對絕巴哈 P3 Bahamut OID 0x1FE8、9954–9959 讀條族以及約 4 秒的原生讀條長度。研究沿用該 scope 的原生資料形狀，**不**把固定秒數當停手預測。
* 只有離線錄影/重播擁有同一 Boss instance 從錨點開始、每相鄰樣本不超過 500ms、當前時刻有正面樣本、以及實際不可選取或已知必須停手的邊界，才可求解。最後正面樣本減安全裕量（100–1000ms）是嚴格不含端點的上限。缺漏、異常身份、錯誤階段、空白或仍未觀察到停手，一律不提供研究建議。
* 官方 [Machinist PvE Job Guide](https://na.finalfantasyxiv.com/jobguide/machinist/) 和原生 `XaiverMachinistActionRows` / `MachinistAutoRotation` 確認 Lv70 子集：加熱三連、鑽頭、熱彈、Gauss Round、Ricochet。明確的 combo、等級、熱量/電量、20/40/30 秒冷卻和 Lv70 充能上限經程式驗證。**只有已證明的資料形狀；無實戰輸入、無真實實戰樣本**。
* 官方頁面說技能威力欄位按 Lv100，不能拿來證明 Lv70。缺少經版本固定的 Lv70 完整威力、實際攻擊命中延遲、連技計時與間隔、動作鎖、技能解鎖/任務、資源與目標有效性快照；也缺乏實戰錄製的 anchor-to-stop 時段和後續驗證。測試中的分數和毫秒值是故意設計的合成數字，不是 potency、DPS、FFLogs 結果。程式接受顯式輸入，不自行宣稱真實遊戲數值。

## 行為
* 有法定單體情境、完整冷卻/資源快照、無未建模效果時，3–5 GCD 枚舉 + 每 GCD 至多一次合法插技。每次需充能、等級、連技、資源、當前動作鎖和實際命中時刻均符合限制。禁止資源超過 100；充能到上限便停止回充；拒絕動作鎖超越下一 GCD 的插技，不預留跨邊界傷害。
* 只比較有限視野中顯式列舉、已合法的候選收益，與固定優先序（鑽頭優於熱彈、再連技）的測試基線對比。基線參考現有 semantic planner 的 GCD 順序，但不是正式實機 rotation 回放。沒有模擬額外等待、連續沒有可用 GCD 時的獨立插技或完整 all-job 搜尋。
* 未支援爆發、野火、砲塔、超荷、重整、團輔、DoT、移動、施法、AoE 等；一旦存在未建模效果，拒絕提供建議。現有正式循環保持原樣。未接入 UI 或直播；沒有出手、沒有遊戲記憶讀取，亦未發布。

## 驗收
```sh
dotnet run --project tests/RotationEngine.SmokeTests -- --mch-finite-window-replay
```
同一合成 anchor 測 3/5/10 秒窗（非真實 Grand Octet 時序）、提早/延後邊界、正好命中邊界、仍可選取但停手、觀測不足、錯誤王和讀條、冷卻/充能錯誤、Lv94 鑽頭不合法、資源溢出與動作鎖。正常 SmokeTests 同樣納入。若未來增加真正可追查的 anchor replay 和 Lv70 資料，方可另做分數驗證；不能把 offline lookahead 當成 live 讀條後的預知。
