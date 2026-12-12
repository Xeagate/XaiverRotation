# 絕龍詩、絕歐米茄、絕伊甸事件同步驗收範圍

基準：Xaiver `fa60bab8d231d2f1c0f17cf35de2f60595a51aa3`（衛月 0.1.315.0）與 PromeRotation/MasterPlayer `a2caabed7895d911fe73189cfd238f0fac430faf`。以下是讀原始碼與合成事件測試，不是三本實際副本的讀取、實機驗收或全程部署。沒有從 FFLogs 的施放紀錄推算王何時可被選取，也未新增戰技執行、排隊、爆發資源策略或時間軸匯入格式。

| 副本 | 參考判定 | 此分支範圍 | 待驗證 |
|---|---|---|---|
| 絕龍詩 | 雙眼和階段限定邪龍退場後才進救援；救援投槍需實體終結，若復現檢查點則不能當成功；P5 托爾丹可選取是另外一筆條件。 | 離線證據元件及通過／失敗測例。開始須由外部已證實的救援入口呼叫；座標、缺物件、逾時和讀條無法代替同一槍的死亡／明確銷毀；同一拉事件單調，團滅重新開拉，失敗不補發。 | 尚未接到 live。需要可信的救援入口、物件正向死亡／銷毀、檢查點失敗訊號與 P6 雙龍／P7 推進證據；不更動現有讀條提示或執行。 |
| 絕歐米茄 | PR 的 P1～P6 推進各有獨立條件；三運回場用同一金歐米茄真的變回可選取；盲信後另等 P6 目標。 | 既有觀測適配器保留原規則，忽略死掉但仍顯示可選取的物件，以及不能當作真黑屏的死亡取樣。涵蓋三運、盲信、P6、個人死亡與新拉既有測例。 | 仍是 P3/P5/P6 觀測子集，不是 P1～P6 全部相位或塔、歸零逐個人完整推進。 |
| 絕伊甸 | PR P2 冰幕間歇有獨立狀態，後續 P3 蓋婭可選取為另一條件。 | 按已觀察的第一個唯一冰幕實體鎖定；同幀不同身分不靠順序挑，另一冰幕死亡、物件暫缺均不解鎖；仍需蓋婭實際可選取。 | Xaiver 有意採正向同身分死亡保守路徑，未把沒有死亡事件的脫離視野／消失當作銷毀。P4、P5 仍需獨立復盤。 |

固定來源：

- [PR／DSW2 階段條件](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaEncounter.DSW2.cs#L525-L566)；[救援與 P5 顯示](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaDelubrumTimeline.EndwalkerUltimate.cs#L1014-L1029)。
- [PR／TOP 階段條件](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaEncounter.TOP.cs#L581-L648)；[三運及 P6 的可選取節點](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaDelubrumTimeline.EndwalkerUltimate.cs#L225-L355)。
- [PR／FRU 階段條件](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/DawntrailUltimate/BozjaEncounter.FRU.cs#L67-L106)；[冰幕與蓋婭](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/DawntrailUltimate/BozjaDelubrumTimeline.DawntrailUltimate.cs#L336-L361)。
