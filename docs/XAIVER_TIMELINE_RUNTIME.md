# XaiverRotation 遊戲內時間軸

[起手教學與可匯入職業範例](reference/XAIVER_TIMELINE_OPENER_ZH_TW.md) · [同一個時間軸內編排獨立起手](reference/XAIVER_TIMELINE_OPENER_ZH_TW.md#independent-opener)

1. 在遊戲輸入 `/xaiver timeline` →「時間軸規劃」。
2. 選本機 UTF-8 JSON／PTL，或複製明文 JSON 後按「從剪貼簿載入 JSON」。[相容觸發軸範例](examples/xaiver-trigger-timeline-demo.json)會在進入戰鬥後第 5 秒顯示一條提示；[開發手冊](reference/XAIVER_DEVELOPER_MANUAL_ZH_TW.md#xaiver-timeline)也有本專案 v1 格式範例。
3. 核對副本、職業、提示與警告後，在**脫戰**時按「預備下一場戰鬥」。進入 PvE 戰鬥才播放。未指定來源的讀條條件維持只觀察目前選取的敵人。
4. 普通提示出現在規劃頁和技能 HUD，不施放技能；明確加入 `executeOpener` 的自動起手檔另見[技能與物品 ID 寫法](reference/XAIVER_TIMELINE_OPENER_ZH_TW.md#automated-opener)。退戰、死亡、換職或換區會停止並清除本場覆寫。普通提示下一場須重新預備；v0.1.84.0 起，已啟用的自動起手可在同角色、職業與區域的原生團滅後自動預備下一把，單人死亡不觸發。
5. 「起手」顯示內建機工士工具路徑，與匯入軸獨立；「戰鬥紀錄」只記下客戶端接受的 Xaiver 動作，不等於命中。

**載入與執行是兩個狀態。** 停止、死亡、退戰、團滅、換職或換區會清除本場執行，不會卸載檔案。整個遊戲開啟期間，關閉並重開視窗也會保留。要清除請在「時間軸規劃」按「卸載時間軸」，不會刪除原始匯入檔。手動匯入另一份有效檔案可切換目前規劃；讀取失敗保留原檔。重開遊戲或重新載入插件後回到未載入、未預備的初始狀態；不會從磁碟自動還原。

| 匯入內容 | Xaiver 行為 |
| --- | --- |
| Xaiver v1 JSON | 平面 `events` 從進入戰鬥起算；v0.1.82.0 起也可用 `opener` 逐格排 GCD 與插技。`countdown` 只顯示手動清單。見[分段寫法](reference/XAIVER_TIMELINE_OPENER_ZH_TW.md#sectioned-opener)。 |
| 相容觸發軸 `Meta/Root` | 支援序列、並行、延遲、啟用開關，及 `InCombat` 或指定技能 ID 的 `CastStart`。 |
| 相容 PTL `Anchors/Entries` | 錨點 + Offset；Offset 可為零，但必須嚴格小於下一有效錨點的間距。 |
| 相容網頁匯出 | 只使用有效的 `manual.timeMs`；缺少時間資料時拒絕，不把提示全部擠到第 0 秒。 |
| 技能及提示節點 | `ShowHint`、`Action` 和 `EnqueueSkill` 只顯示提示或技能名稱。 |
| 使用技能 | 編輯器新選單為「強制使用」「加入佇列」，同一時刻強制提示優先、佇列依編輯順序提示；仍為提示／演練，不發送技能。舊節點原樣相容。 |
| 詩人歌長 | `bardsongduration` 須手動勾選，只對詩人與當場戰鬥生效。 |

不載入任意腳本、指令、移動或外部套件；只有明確預備的自動起手檔可讀原生倒數並提交已驗證動作。更改顯示名稱不會改變原有的相容匯入鍵。國際服遊戲內的同步仍須驗收。


v0.1.87.0 起，時間軸中的機工士迴轉飛鋸／掘地飛輪，以及槍管加熱／全金屬爆發，會核對原生按鈕變招與對應狀態，不把過期形態送出。插技依實際公冷與本格已成功送出的插技次數判斷，短公冷仍限單插。時間軸暫時接手技能提交時，也會記錄原敵人，供單人復活判斷是否仍是同場戰鬥。


Xaiver 自身顯示與文件使用繁體中文。舊格式的外部欄位和固定標記仍能匯入，不需要改原檔；匯入者自己填寫的事件名稱與提示文字則照原文呈現。

## 指定讀條來源

在 `CastStart` 的 `Sync` 或舊格式的讀條條件裡，可選填 NPC 名稱資料列 ID：

```json
{
  "Type": "CastStart",
  "ActionId": 601,
  "NpcNameId": 12345,
  "WindowBefore": 1,
  "WindowAfter": 2
}
```

以上 ID 僅示範格式，請換成該副本實際資料。可下載 [含錨點的完整 PTL 格式範例](examples/timeline/xaiver-scoped-cast-anchor-ptl.json)。指定 `NpcNameId` 後，僅匹配這一類敵方 NPC 和對應技能 ID；不需要選取該 NPC，也不會替你切目標。沒有寫 `NpcNameId` 的舊時間軸維持原本的選取目標規則。讀條來源不是顯示名稱，不會因日文或英文客戶端而改動。同步窗的例子是錨點前 1 秒、後 2 秒；錯過時不會猜測觸發。可在「執行對照」查看來源和同步結果。

### FF Logs 戰報網址及另存演練

- FF Logs 戰鬥紀錄頁可貼入單一公開戰鬥網址（例如含 `#fight=1`），再選施放來源、預覽及轉成草稿。只使用官方 OAuth 與 GraphQL v2 公開 API，僅匯入提示資料。
- 首次在 FF Logs 官方 API Clients 建立個人 client，再於插件「設定FFLogs API」輸入 Client ID 與 Client Secret，儲存並測試。通過後儲存於 Windows 認證管理員，不寫入插件設定；舊有使用者環境變數仍可作為備援。不要提交、分享或貼出 Secret。私人戰報不支援；API 分頁失敗不匯入部分紀錄。
- 「另存新檔」拒絕既存路徑，不會覆寫任何來源。另存的完整絕本參考軸可以驗證並套用至時間軸規劃，再開始離線演練；以合併刻度顯示提示，不代表實戰同步且不提交任何技能。具有效實戰同步的獨立自訂提示軸仍可依原流程預備。
