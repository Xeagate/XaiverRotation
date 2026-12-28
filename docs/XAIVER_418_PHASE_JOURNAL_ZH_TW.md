# M9 / EX75 原時間軸唯讀本場觀察（候選，非實戰驗證）

基準 .418 HEAD977ed675d81e187bd4686e5e2bbadabb371c6cca tree e1a28edc93e6db207e7db06b80ab938c1e38b2a4。AE已釘20c775dd73c4c98fb07f0ee67e647e7a7597aa19；PR已釘a2caabed7895d911fe73189cfd238f0fac430faf。完整來源矩陣另存 XAIVER_418_M9_M10_PHASE_COVERAGE_ZH_TW.md。

本機已安裝 FFXIV 版本 2026.11.25.0000.0000，API15 15.0.5.0 Lumina 離線 GameData 讀取 29 個 Action row，沒有啟動遊戲、改動遊戲、讀私有 logs 或轉移遊戲資產。數字事實另存 XAIVER_418_LOCAL_ACTION_FACTS.json，SHA256 81e812742ffaceced517c51b41c109b91a2a4341fa1b2ab86b7f5cb4084f3bac。它證明 Action 定義，不證明本場 actor、讀條時點、受擊者或 effect。

- EX75 49975 Naught Grows: Cast100ms70/Type1/Range0/Radius0/Attack0/Category3/self=true/hostile=false/ground=false。PR Enum 4DC1自身；相鄰 source 開始讀條 offset 9887→22445。原先 source-only forecast 現在可以相同王的7秒原生讀條核對；不得從7+1秒動畫猜影響時間。
- M9 45898 Vamp Stomp: 41/1/100/0/0/4/ground=true；原王4ADF，原出現順序 45956→45914→45898。定位型讀條只證明開始，不記實際地面座標或受擊。
- 45941: 10/2/0/8/5/4/self=true；Vampette 4C2F 多實例，而且 source sync 單列可能是群組一員，故只追蹤不同實例讀條，不把群組最早/最晚當來源固定點。
- 45875: 50/1/0/0/5/4/self=true；原王4ADF。只有已觀察第三、Vampette群組候選與同一原王連續正向 readbar 才保留此實際 readbar；不代表 PR 元件的完整爆炸/堆疊/arena state，也不證明 P2。原 source 五個 sync rows 不得編移或重複，才顯示第三／後續 readbar 來源列對照。
- 46853 Coffinmaker 4AE0: 45/1/0/0/0/4/self=true。AE phase candidate, PR actor binding confirmed. Native identity 和正確 readbar 可在原王仍可辨認且前序完整時紀錄候選。來源 P2 開場 nominal earlier than targetable；不要求真可選才能看到 cast，必須正向 hostile NPC identity。46854 50/1/0/0/0/4/self=true 的 source fallback 角色未核定，只記 native candidate sample；真 targetable false→true 同實例邊沿另記。三者均不是已核定 phase transition/clock；不以 fallback offset 補零。
- 45886 exact Cast100ms 1（100ms），不能以80ms輪詢保證每次取得，仍不確認 P3；M10主王46518共享死刑對玩家，需另核對 party 角色/目標與雙王序列；本候選不擴大。
- 相位來源不變；所有行為組、技能授權、原始資料不改。只在同一原王脫戰預備/進戰/wipe reset與連續取樣下保留實證。未知角色/多實例身份歧義/取消/取樣中斷停止後段；已完整讀條的歷史證據可保留，無未來預估跨群組/轉場。

沒有實戰 trace，仍不可宣稱高難完整自動校準、P2正式已識別、實際damage/ActionEffect或送技。既有 ReferenceOnly/CanArm=false 不改。
