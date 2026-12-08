# FF Logs 技能時間軸匯入

從「時間軸編輯器 → FF Logs 戰鬥紀錄」開啟 JSON 檔或貼上事件 JSON。依序選戰鬥、施放者，再按「預覽技能與時間」。預覽時間是完成施放紀錄減去該場戰鬥開場的相對時間，不是讀條開始時間，也不推算 GCD、插技間隔或重複循環。其他施放者、未完成讀條、傷害、虛構施放事件和戰鬥外事件不會進入草稿。

按「轉成可編輯時間軸」並確認後，原生 PTL 編輯器的行為組可改時間偏移及「單一技能提示」的技能 ID。這僅替換編輯器草稿，不卸載、預備或啟動任何已載入時間軸；匯入內容也不會自動施放技能。

支援 [FF Logs 官方 v2 API](https://www.fflogs.com/v2-api-docs/ff/report.doc.html) 的 `data.reportData.report` JSON 回應，需包含戰鬥 ID、開始及結束時間（`fights`），以及 `events.data` 和 `events.nextPageTimestamp`。事件讀取 `type: "cast"`、`timestamp`、`sourceID`、`abilityGameID`；可選 `masterData` 補充施放者和技能名稱。也接受結合 `fights`、`events` 陣列的 v1 風格 JSON，其中技能 ID 為 `ability.guid`，可選 `friendlies`／`enemies` 補名稱。一次限 300 筆同一來源技能提示。

戰報網址本身不是 JSON；目前不連線 FF Logs，也不要求輸入 API 金鑰。若有分頁，先取齊希望使用的範圍，合併事件並確認最後頁的 `nextPageTimestamp` 為 `null`；若要匯入更少的事件，可先縮小 API 查詢範圍。介面流程參考 [PromeRotation PureTimeline 與 FF Logs 工作區](https://github.com/ShoOtaku/TimelineEditor)，解析器獨立實作，未複製外部程式碼。


如果你只有戰報網址，現階段可先在 [參考編輯器的戰鬥紀錄頁](https://github.com/ShoOtaku/TimelineEditor) 匯入 FF Logs，對應要保留的玩家和技能，將戰鬥紀錄儲存為 `LogsTimeline` v1 JSON，回 Xaiver 按「開啟 FF Logs／PR 紀錄檔」。Xaiver 只取含技能 ID 的玩家 GCD、能力技和相對毫秒，不讀敵方事件，也不加上匯出檔的顯示偏移。原格式在技能對應後不保留逐筆角色 ID；要分職業請分開匯出。

## 編輯目前職業的起手

「Xaiver 時間軸 → 起手」會顯示目前職業的草稿。例如切到忍者時，編輯忍者的倒數、GCD 與插技；換回其他職業會顯示該職業自己的內容。按「驗證並儲存此職業起手」才會寫入設定。儲存、切換職業或匯入戰鬥紀錄都不會自動載入或施放技能。戰鬥紀錄匯入的相對時間軸與職業起手草稿是兩種格式，不會把整場紀錄直接當成開場循環。

「職業與循環 → 起手」也可編輯選中的職業；與「Xaiver 時間軸 → 起手」共用同一份工作區與儲存內容。21 職業各有主要及備用方案，另有預讀時間、倒數技能與開場爆發藥。「啟用起手」只標記草稿為要採用的方案，不會啟動循環。倒數藥品及技能的 ID 由使用者填寫；沒有用未驗證的內容冒充 100 級標準起手。

更新後，21 職的起手方案首次顯示「預設起手（沿用內建循環）」並預設啟用。這是沿用 Xaiver 既有循環，不另加一段自動起手腳本，也不覆蓋已儲存的主要或備用草稿。你可日後自行挑選或編輯自訂方案，切回預設仍保留原草稿。
