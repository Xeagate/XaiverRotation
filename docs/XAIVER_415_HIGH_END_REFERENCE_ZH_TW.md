# 六本高難參考時間軸｜原 Xaiver 編輯器

基準：正式 .415 commit 00efad5ead8337c8b2d3f0a2f3d104bea3843645 tree d81e742b3b8dd24a1602b3d0877698a3c6149335（本機 6fb8e8c）＋上一候選 UWU evidence patch SHA256 7defc79be750c7588d4182859a646c18fe120cab3645b2995145b19e304c123d（本分支基準 0b86a52）。第二個獨立 patch；不發布、不改本機玩家設定、不執行遊戲。

## 來源與權利

固定 [AEAssist 1.7.0 20c775dd73c4c98fb07f0ee67e647e7a7597aa19](https://github.com/AEAssistDev/AEAssist/tree/20c775dd73c4c98fb07f0ee67e647e7a7597aa19)，根 [LICENSE](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/LICENSE) BSD-3-Clause，[README](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/README.en.md#license) 明示專案授權。查閱 data/packs/_official/timeline、六個檔案與根 license/notice，未找到另列 LICENSE 或第三方 notice。然而六份 phase-spec evidence 明示源自 FFLogs CN 分析，因此只抽取事實性欄位和簡短遊戲動作識別名稱，不搬運原始 JSON、原始戰報、敘述證據、策略/完整 AE 腳本、職業循環或圖像。不宣稱 BSD 授予 FFLogs 或其他第三方資料權。BSD 原文及來源保留至既有發行 THIRD-PARTY-NOTICES.txt。

六份 canonical Git blob SHA256 全數與本機檔完全相符；官方 pack.json manifest 則按 CRLF 檔案算 hash，已逐一驗證原檔轉 CRLF 後與 manifest 完全相符；不是忽略 checksum 衝突。兩種 hash 皆記入各事實資源。資料不依賴使用者瀏覽器或登入。每份來源的原始檔固定路徑及 hash 可在本機資源檢查。

|來源|Territory|分區|事件|同步|轉場|未收斂|
|---|---:|---:|---:|---:|---:|---:|
|[M9S](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m9s.encounter.json)|1321|4|42|35|7|8|
|[M10S](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m10s.encounter.json)|1323|4|84|33|6|26|
|[M11S](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m11s.encounter.json)|1325|3|41|32|4|22|
|[M12S](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m12s.encounter.json)|1327|3|68|48|6|35|
|[EX74](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/extreme/ex74.encounter.json)|1308|5|32|23|8|6|
|[EX75](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/extreme/ex75.encounter.json)|1362|4|33|23|7|14|
|總計|6|23|300|194|38|111|

另保留11個來源名義窗口。以上計實際 JSON graph row；重複 AID/同步條件並非重複實際技能命令。事件與同步列為分區參考值，未收斂 ID按來源保留；原始 FFLogs樣本不在此候選，未獨立復盤，不把來源分析稱真實重播。

## 原編輯器入口和邊界

- 基本設定 → 預設時間軸 → 零式／極本來源參考（6 本）。同一完整原 PTL 編輯器，圖表、Phase、事件列、錨點、刻度、行為組正常使用，保留未儲存警告，不覆寫其他草稿。原七絕資源、錨點格式、typed group 及路徑未變。
- 各來源 phase 使用獨立時鐘和相對偏移；視覺拼接上全場刻度不是實戰秒表。M12S p3 是來源第二場獨立時鐘，保留 m12s-p2 標籤。若來源事件晚於該 phase 名義長度（EX74/75、M12S例），視覺區間調大避免裁切，絕不移動相對時間或推造轉場。
- 300 事件列保留原 AID/識別名稱、來源 offset/cast/impact 及分類、可跳過旗標；194 同步列保留候補實際來源條件及名義前/後窗口、另行標記參考同步。38 轉場包含優先值、候補 trigger（含複合 any、物件可選取）及 entryOffset 未指定和有值的區別，皆放在同頁來源備註，不捏造轉場發生秒數。11 名義窗口與111未收斂 ID一同可查。未使用任何原生 ActionEffect 或 CastStart 資料，故所有時間和受擊均為參考而非真實本場校準。
- 原則上為 reference-only PTL：預設僅 showhint 行為組；高難來源標記與 pinned source 身分需一致，禁止混用 typed/live/alt runtime、無法預備、無法從來源軸複製共用王讀條草稿或 Phase 實戰副本，即使本場送技同意也不能自動送出。一般原使用者自訂檔的原有權限不變。
- 本候選不把 AE source trigger 直接送進 runtime，也不引入其他插件依賴。驗收以實際原 native editor data 的 save/open、資料連結、parser、playback refusal，及 API15 編譯與原回歸；尚未實際操作 Windows 遊戲 UI、實戰或 FFLogs 原始樣本。

後續應按各本來源事件獨立確認真實 OID/NameId、phase、actor、輪次、原生開始/效果，而非以圖表完整等同本場執行完整。不同時間軸的階段命名不互換。
