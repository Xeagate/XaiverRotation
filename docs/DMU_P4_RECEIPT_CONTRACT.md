# DMU P4 解除證據：單批次離線反例

這是供未來事件接收器比對的合成測試，不是可啟用的功能。不是實戰資料，也不證明任何玩家已經安全。#237 仍只負責在畫面上比對提示。

## 為什麼多等幾秒也不夠

同一秒、同一狀態、同一來源、同一名角色，可以來自已完成的指派，也可能是另一批次、覆蓋或上一輪戰鬥。測試保留可觀察欄位完全相同，只換其中一個隱藏事實：這兩條歷史對單純比對持有者的觀察者看來相同，但完整證據的結果相反。

- [PR 事件契約](https://github.com/PromeRotation/PromeRotation-Docs/blob/main/API/11-事件与网络-Events-and-Network/事件订阅-EventSubscription.md#L172-L212)：狀態消失也可能由死亡、覆蓋、離開物件表造成。技能的 GlobalSequence 不是狀態實例。
- [MasterPlayer DMUP4](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/DawntrailUltimate/BozjaEncounter.DMUP4.cs#L149-L167)：狀態按當時真偽組分配；失去狀態依隊伍槽與狀態種類跨組移除。[BMR 7.5.8.15](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/7.5.8.15/BossMod/Modules/Dawntrail/Ultimate/DMU/Phase4.cs#L646-L694) 的近期動靜是提示，不是完整分配。
- 參考 PTL 的第一個符合持有者批次並非同實例證據；到期加 1.5 秒也不得代替真正結算。此處不包含、載入或執行外部腳本。

## 合成資料與邊界

僅驗一組已確定身分、同一真偽的完整批次。用假想、可追溯的事件序號／戰鬥／批次／狀態實例、P4 的 49884、Neo 的 2056 與實際 47892 讀條結束，再對照八個身分、四人 5546 的正常移除、四個正確元素主目標的獨立技能事件。測試將狀態 token 和技能序號放在相同欄位但分開比對。第八筆收齊後才計 120ms，無效、逾時、換人或手動介入即拒絕。這些時間是測試假設，並非客戶端精度保證。部分或多組真偽交錯、同人重疊等未證明的案例不作正面推論。

此處的 trusted_fixture 只用在本機手工測試，不能由外部資料宣告授權。實作前仍缺：可靠的有序來源、同一狀態生命週期的建立及正常結束辨識、執行時身分與控制權，及跨組交錯的真實回放。不得以本測試通過作為自動操作依據。

離線執行：`python3 -m unittest discover -s tests/distribution -p test_dmu_p4_receipt_contract.py`。
