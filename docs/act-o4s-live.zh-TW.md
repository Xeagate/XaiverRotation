# ACT 即時提示（唯讀 O4S 初版）

入口：「時間軸編輯器 → ACT 即時提示」。使用者先在 ACT 的 OverlayPlugin 啟動本機 WebSocket（預設 `127.0.0.1:10501`）。新裝或升級都不會自行連線。可每次手動按「連線到本機 ACT」，或勾選「啟動時自動連線」記住選擇；勾選後不用開編輯器。開啟後若 ACT 未啟動，首次失敗後依 5、15、45 秒最多重試三次，之後須手動連線。取消勾選立即停止並禁用下次自動連線；「中止本次 ACT 連線」只取消當前程序中的連線和重試、不改偏好。只手動連線時關閉時間軸視窗即停止；已選擇啟動時自動連線時可在背景持續，不論模式卸載插件都會停止。20 秒沒有收到事件顯示過期，不保留舊提示。不會自動處理遊戲機制。

連線只到 `ws://127.0.0.1:10501/ws`，停用 HTTP 代理與重導；不架設監聽器、不允許遠端目的地。唯一應用層送出的訊息是向既有 OverlayPlugin 訂閱快取 `ChangeZone` 與即時 `LogLine`。最多 8 KiB/訊息、只保留最新提示與連線狀態，不存原始日誌、玩家名稱或帳戶資料。無快取區域便等待進區，不猜區域；超過 8 秒的動作、未辨識的消息、錯誤區域或首領不觸發提示。UI 不會操作遊戲。

玩家看到的是 Xaiver 根據 ACT 原始事件**自己計算**的純提示，不是抓取 Cactbot 已呈現或朗讀的提示。先支援區域 698 中艾克斯迪司的雙重施法後三個詠唱（23FB 火停、23FC 冰移動、23FD 雷遠離），未涵蓋其他 O4S 或其他副本機制，不執行 TS。離線夾具驗證真實封包形狀、快取區域、手動區域轉移、錯首領、過期、輸入上限與最近提示。未在使用者的 ACT 或遊戲中完成現場確認。

公式來源：[O4S 上游觸發器](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/data/04-sb/raid/o4s.ts)（Apache-2.0）；[OverlayPlugin /ws](https://github.com/OverlayPlugin/OverlayPlugin/blob/e4974907b340321a0902075be5013d354bb5249d/OverlayPlugin.Core/WebSocket/WSServer.cs)、[LogLine 和 ChangeZone](https://github.com/OverlayPlugin/OverlayPlugin/blob/e4974907b340321a0902075be5013d354bb5249d/OverlayPlugin.Core/EventSources/FFXIVOptionalEventSource.cs)（僅參考公開介面，未引用上游程式實作）。

## 本人狀態（與詠唱提示分開）
只訂閱現有本機連線的 `ChangeZone`、`ChangePrimaryPlayer` 和 `LogLine`。ACT 的主要玩家與副本區域必須同時等於遊戲目前的本人網路 EntityId 與專屬副本區域，才能比對 `26`（取得）、`30`（移除）的十六進位目標。範圍僅 O4S（區域 698／效果 0x568）和絕妖星亂舞（1363／0x15AA）的加速度炸彈。狀態不取代 BMR 或遊戲原生判讀，不解讀方向、動靜指示或機制結果。

畫面區分收到取得事件、估計倒數已到但未收到移除、已收到明確移除。不存在降級到隊友、姓名、類似狀態或區域猜測的路徑；不同語系皆依 ID。無資料不代表狀態沒有掛上。轉區、登出、團滅、死亡、本地身分驗證失效、斷線或串流中斷都不沿用舊個人狀態。只保留一筆已驗證的型別化狀態，沒有原始檔／姓名紀錄，不操作遊戲。

協定依據：[ACT Log Guide](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/docs/LogGuide.md)、[OverlayPlugin 事件來源](https://github.com/OverlayPlugin/OverlayPlugin/blob/e4974907b340321a0902075be5013d354bb5249d/OverlayPlugin.Core/EventSources/FFXIVOptionalEventSource.cs)。效果比對參考同一 Cactbot 固定版本的 [O4S](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/data/04-sb/raid/o4s.ts) 與 [絕妖星亂舞](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/data/07-dt/ultimate/dancing_mad.ts)。使用原始封包形狀的離線夾具和本機模擬連線，未在使用者的 ACT 或真實副本測試。
