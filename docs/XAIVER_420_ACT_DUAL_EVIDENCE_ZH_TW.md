# ACT 選配雙來源觀察（基準 0.1.420.0）

## 上游核對
- [OverlayPlugin/cactbot 官方 Network Log Guide（固定版本）](https://github.com/OverlayPlugin/cactbot/blob/3b179f895b994fdd7c40fb3643b0b7dd1778b68d/docs/LogGuide.md)：20 讀條、21/22 效果宣告，同 sequence 的 target index 0 僅接一次、26/30 狀態、27 頭頂圖示、257 場地效果。效果宣告不等於實際受擊或結算；257 flags/location 依各本而異。
- [Splatoon 原始事件介面（固定版本）](https://github.com/PunishXIV/Splatoon/blob/f1b2d94cd41fb49b9745f1c461a414162b5edbdf/Splatoon/SplatoonScripting/SplatoonScript.cs)：OnMapEffect、OnActionEffectEvent、OnDirectorUpdate、OnObjectCreation、OnActorControl 等是分開的訊號。參考其事件分層原則，未引用程式碼、不新增遊戲網路 hook、不要求安裝 Splatoon。
- 現有 Xaiver ACT WebSocket 已在「ACT 即時提示」；固定 127.0.0.1:10501/ws，只訂閱 ChangeZone、ChangePrimaryPlayer、LogLine。保留原 O4S / DMU 行為、原啟動選項及斷線保護。

## 使用與判定
1. 不需要 ACT 仍可使用原生時間軸；若有 ACT，使用既有選項連線。M9S/M10S 原時間軸「絕對錨點校準」→「預備新一場匿名觀察」後，正常進戰即可。
2. 只接受同副本、同本機角色、同一場、3 秒內的指定事件；ACT 的怪物 entity ID 必須對應本場原生已觀察同一物件。對同一讀條比較角色、技能、開始時間（容許 1 秒）、讀條時長（容許 250ms）、已知目標；已知目標不同不列雙來源符合。這些容許量是比對規則，不是實測延遲。
3. 21/22 只有第 0 位的有效 sequence 作一次效果宣告，不能計算受擊次數。M9 257 僅記 index 0 的 00020001/00080004，27 僅保留原始 0131，26/30 僅既有接受的指定狀態與已知隊員／王。未校正的原始 marker ID 不聲稱一定就是 PR 所用的標記。
4. 原編輯器顯示 ACT 證據筆數與同王同讀條核對筆數；單獨 ACT 事件與雙來源確認分列。既有原生報告格式不變；有 ACT 行時追加 Schema 2 的 ActRows，每場最多 128 筆，使用暫時角色 token，不輸出姓名、原始角色或地圖 instance ID、原始 log、實際傷害、位置、聊天、絕對時間或檔案路徑。只有使用者自行按複製才輸出。
5. ACT 停止、角色/區域切換、團滅或觀察停止時清除待比對訊號；原生觀察不因 ACT 缺席/例外而停止。ACT 不會直接修改流程時鐘、技能執行、減傷、移動、選敵或相位狀態。

## 尚待實戰
這是雙來源證據層，不是高難全面完成或 P2 clock 已核定。M9 的 Vampette 註冊 timeline、實際多次效果結算、標記正規化等尚需可信來源以及實際同場資料。下一步使用已核實的事件序列及實戰回放，才能將跨相校準提升為可靠判定。沒有 ACT 時保留目前所有原生行為。
