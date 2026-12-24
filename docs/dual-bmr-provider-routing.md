# BMR 原版與 Xaiver 分支識別（候選）
- 原版 InternalName `BossModReborn`：保留 `BossMod.*` 與 `/bmr`、`/bmrai`；原版 7.5.8.36 仍是前版限制的具名暫存身位，不自動開關 AI、不取得全移動租約。
- Xaiver 分支 InternalName `XaiverBossModReborn`：只接受同名 `XaiverBossModReborn.Provider.Identity` 的精確回傳，使用 `XaiverBossModReborn.*` 與 `/xbmr`、`/xbmrai`。
- 依已載入的唯一提供者分離每一個 IPC 與原生視窗指令。兩套同時載入、識別不明或名單不可讀時不發出新控制。僅對可驗證的舊提供者清除已持有的確切租約/暫存；不可移轉到新提供者。更換後須重新選擇 Xaiver AI 身位。
- 涵蓋 positional bridge、完整移動租約、安全判斷、原生雷達設定與視窗、預設、事件讀取、預測傷害、vnav 的手動移動及機制安全檢查；不更改 CLR 模組名稱。
- 多欄位副本讀取必須固定來源；切換或重疊時捨棄取樣及快取。沒有可信來源時保留獨立提示／真北而非接管其他來源。
- 這是離線候選，未安裝、未在遊戲驗證、未發布。
