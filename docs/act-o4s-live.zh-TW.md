# ACT 即時提示（唯讀 O4S 初版）

入口：「時間軸編輯器 → ACT 即時提示」。使用者先在 ACT 的 OverlayPlugin 啟動本機 WebSocket（預設 `127.0.0.1:10501`），再按「連線到本機 ACT」。Xaiver 預設不連線，不會啟動外部服務、不探查資料夾、不需手動貼上或回播。關閉視窗、按中止或卸載插件會取消連線。斷線需要手動重連，連線按鈕有 3 秒間隔；不會背景反覆嘗試。20 秒沒有收到事件顯示過期，舊提示不保留。

連線只到 `ws://127.0.0.1:10501/ws`，停用 HTTP 代理與重導；不架設監聽器、不允許遠端目的地。唯一應用層送出的訊息是向既有 OverlayPlugin 訂閱快取 `ChangeZone` 與即時 `LogLine`。最多 8 KiB/訊息、只保留最新提示與連線狀態，不存原始日誌、玩家名稱或帳戶資料。無快取區域便等待進區，不猜區域；超過 8 秒的動作、未辨識的消息、錯誤區域或首領不觸發提示。UI 不會操作遊戲。

玩家看到的是 Xaiver 根據 ACT 原始事件**自己計算**的純提示，不是抓取 Cactbot 已呈現或朗讀的提示。先支援區域 698 中艾克斯迪司的雙重施法後三個詠唱（23FB 火停、23FC 冰移動、23FD 雷遠離），未涵蓋其他 O4S 或其他副本機制，不執行 TS。離線夾具驗證真實封包形狀、快取區域、手動區域轉移、錯首領、過期、輸入上限與最近提示。未在使用者的 ACT 或遊戲中完成現場確認。

公式來源：[O4S 上游觸發器](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/data/04-sb/raid/o4s.ts)（Apache-2.0）；[OverlayPlugin /ws](https://github.com/OverlayPlugin/OverlayPlugin/blob/e4974907b340321a0902075be5013d354bb5249d/OverlayPlugin.Core/WebSocket/WSServer.cs)、[LogLine 和 ChangeZone](https://github.com/OverlayPlugin/OverlayPlugin/blob/e4974907b340321a0902075be5013d354bb5249d/OverlayPlugin.Core/EventSources/FFXIVOptionalEventSource.cs)（僅參考公開介面，未引用上游程式實作）。
