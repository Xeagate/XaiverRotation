# ACT 事件讀取與 Cactbot 提示：O4S 離線試驗

此變更加入時間軸編輯器「ACT 機制回播」，可貼 ACT Network Log，依過往原始事件逐筆計算提示。執行引擎也可逐筆處理，但沒有 live connector，不會自動讀檔、啟動瀏覽器、開網路或動作。

| 來源 | 目前支援 |
| --- | --- |
| ACT Network Log 原始資料 | 支援帶時區的 01 切區及 20 開始詠唱；需先有同串流的切區紀錄；僅 O4S 的三個法術 ID。不是 ACT 介面另一種格式的可讀日誌。 |
| OverlayPlugin LogLine | 官方 raidboss 在 overlay 接收 `LogLine.rawLine`；可作後續唯讀接入的來源，本草案沒有建立連線。 |
| Cactbot 已產生的提示 | 與 ACT 的原始事件不同。未找到可讓 Xaiver 訂閱全部 raidboss 提示的公共結構化介面；上游把結果畫到自己的提示介面，可選擇 TTS／聲音。不得把 TTS 請求當作帶有副本、階段、事件身分的機制輸出。若後續需要輸出橋接，需使用者啟用明確的來源及另訂版本化唯讀提示契約。 |

官方依據：[LogGuide](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/docs/LogGuide.md)、[O4S 觸發器](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/data/04-sb/raid/o4s.ts)、[區域表](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/resources/zone_id.ts)、[Raidboss popup-text](https://github.com/OverlayPlugin/cactbot/blob/36b206c78a6615bbedfaa9e0b74be24e0d2a9175/ui/raidboss/popup-text.ts)，固定 Apache-2.0 版本。僅重建三個確定性的規則：O4S 區域 698（日志 hex 2BA）、Exdeath 的後半次火 23FB／冰 23FC／雷 23FD。火提示停止移動、冰提示保持移動、雷提示離開。暫不覆蓋副本分支、角色分工、Neo Exdeath、大十字和任何隊員狀態。以人工構造測試資料驗證欄位形狀及判定，未擷取使用者 ACT 資料或進遊戲驗證。

後續 live 接入需明確預設關閉、唯讀來源、區域初始化、與歷史紀錄分離及斷線／重新進區處理。任何提示都不能接入技能、移動或目標控制。
