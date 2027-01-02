# PvE 60 秒爆發稽核（.468 基準）
來源實際查閱時間：2027-01-02 UTC；不以攻略文字替代原生冷卻、習得與技能變化判定。
- 原始程式基準：XaiverRotation b2a2ebb8；動作資料固定 [7.58h1 Action.csv](https://raw.githubusercontent.com/xivapi/ffxiv-datamining/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv)（Recast100ms=600 為 60 秒）。[官方職業指南](https://na.finalfantasyxiv.com/jobguide/) 校對等級、特性及共享技能冷卻；此等級資料優先於較舊的攻略。
- The Balance 下列基本攻略皆經 HTTP 取得；日期為頁面 dateModified，不等於所有細節皆適用現行補丁。內容以摘要呈現，非逐字轉載。RSR e02e7bb69403d176d42e29382df847e0eb1a7ea7 與 AE 8c3b2edae167cfa1bb66a06a291242b4928ef4d2 僅作選技行為對照，未複製程式。
- 60 爆發關閉僅擋新起手和固定同週期伙伴；普通 GCD、已取得觸發、已開始階段、治療、120 秒總開關與所選個別設定互相獨立。既有個別設定仍在一般職業設定及時間軸 descriptor，不把總開關寫成個別技能開關。沒有固定爆發的職業不虛構開關。

|職業／The Balance 基本攻略（最後更新）|固定 60 秒技能原生 ID（最低等級）|排除及攻略依據|
|---|---|---|
|[PLD](https://www.thebalanceffxiv.com/jobs/tanks/paladin/basic-guide/) 2025-12-17|20(2), 7383(68)→36921(96)|FoF/Requiescat 主窗，後續 Confiteor 等保留。|
|[WAR](https://www.thebalanceffxiv.com/jobs/tanks/warrior/basic-guide/) 2025-12-27|38(6)→7389(70)|IR 主窗；Infuriate 52(50) 充能，Lv66 每有效連擊減 CD，不能硬擋。|
|[DRK](https://www.thebalanceffxiv.com/jobs/tanks/dark-knight/basic-guide/) 2026-08-14|3625(35)→7390(68), 3641(56)/3643(60)|共享 Drain/Carve；Salted Earth 3639(52) 90 秒，Shadowbringer 25757(90) 充能；已開始 Dark Arts/血量表保留。|
|[GNB](https://www.thebalanceffxiv.com/jobs/tanks/gunbreaker/basic-guide/) 2025-12-17|16138(2), 16159(62), 16164(76), 25760(90)|No Mercy 每分鐘；官方對照現行 Bloodfest 60 秒（勿按舊版攻略的 120 分類）；保留 Sonic Break、Reign、Continuation、Fang 等合法觸發及普通彈藥消耗。|
|[MNK](https://www.thebalanceffxiv.com/jobs/melee/monk/basic-guide/) 2025-12-26|7395(68)|RoF 奇數、偶數窗；PB 充能 40 秒，奇1偶2 資源安排，不停用。|
|[DRG](https://www.thebalanceffxiv.com/jobs/melee/dragoon/basic-guide/) 2026-06-27|85(30),3555(60)|Lance Charge 每分；Geirskogul 開 Life，Nastrond/Stardiver/Starcross 已開始狀態保留。|
|[NIN](https://www.thebalanceffxiv.com/jobs/melee/ninja/basic-guide/) 2024-08-11|2258(18)→36958(92),2264(50),2246(40)→3566(56)|攻略奇數窗含 Dream Within a Dream、Kassatsu 強化忍術；只擋新啟動，忍術、Raiju、忍氣普通消耗保留。|
|[SAM](https://www.thebalanceffxiv.com/jobs/melee/samurai/basic-guide/) 2025-08-05|7496/16481 在 Lv94 Enhanced Hissatsu **才**為 60；Lv70–93 仍屬 120|奇數窗 Meikyo(55秒充能)與 Higanbana(60秒DOT)是資源/GCD 時機，不能停用正常循環。|
|[RPR](https://www.thebalanceffxiv.com/jobs/melee/reaper/basic-guide/) 2026-08-05|24393(76)|Gluttony 為固定高傷害資源投入，Enshroud 為量譜窗口，不能硬擋。Sacrificium、已開始 Executioner 保留。|
|[VPR](https://www.thebalanceffxiv.com/jobs/melee/viper/basic-guide/) 2026-08-05|無|120 Serpent's Ire，Reawaken 量譜。|
|[BRD](https://www.thebalanceffxiv.com/jobs/ranged/bard/basic-guide/) 2025-12-27|無|120 主窗；Sidewinder 3562(60) 單項傷害，在 Mage's Ballad 期間依 CD 使用。Apex/Blast 量譜不硬擋。|
|[MCH](https://www.thebalanceffxiv.com/jobs/ranged/machinist/basic-guide/) 2025-08-05|無|攻略的奇數分鐘 Queen 為分配量譜，非固定技；Chain Saw 25788(90) 普通武器技應依 CD 使用，保留 Excavator。|
|[DNC](https://www.thebalanceffxiv.com/jobs/ranged/dancer/basic-guide/) 2025-12-16|16013(72)|Flourish 60 秒觸發，保留 Standard Step、Finishing Move、扇舞觸發。|
|[BLM](https://www.thebalanceffxiv.com/jobs/casters/black-mage/basic-guide/) 2025-12-19|無|Manafont 非固定爆發，Lv84 特性 100 秒；Triplecast 功能技，普通冰火完整。|
|[SMN](https://www.thebalanceffxiv.com/jobs/casters/summoner/basic-guide/) 2026-07-31|25800(6)→3581(58)→7427(70)/25831(80)/36992(100),16508(10)/16510(52)|每分鐘 Demi 固定循環與 Energy Drain/Siphon 伙伴；保留已開始召喚／三神、毀蕩、Necrotize/Fester/Painflare，普通 Ruin 續航。|
|[RDM](https://www.thebalanceffxiv.com/jobs/casters/red-mage/basic-guide/) 2025-12-27|無|Embolden 120，Manafication 110，魔元及魔法劍連段保留。|
|[PCT](https://www.thebalanceffxiv.com/jobs/casters/pictomancer/basic-guide/) 2025-08-10|無|Striking Muse 60 秒充能且 Hammer 時機靈活，不當固定爆發開啟；Starry Muse 120。|
|[WHM](https://www.thebalanceffxiv.com/jobs/healers/white-mage/basic-guide/) 2025-08-07|無|Presence of Mind 120；60 秒治療/功能技排除。|
|[SCH](https://www.thebalanceffxiv.com/jobs/healers/scholar/basic-guide/) 2025-12-27|無|Aetherflow 166(45) 同時供治療和 MP，不硬擋；Chain Stratagem 120。|
|[AST](https://www.thebalanceffxiv.com/jobs/healers/astrologian/basic-guide/) 2025-08-07|無|Draw 55 秒卡牌循環兼治療／MP；Earthly Star 治療；Divination 120。|
|[SGE](https://www.thebalanceffxiv.com/jobs/healers/sage/basic-guide/) 2025-08-07|無獨立爆發組|Psyche 37033(92) 為每分鐘單項傷害，維持按 CD 使用與原有雙次配藥觀測；不創造額外爆發窗。|

實作檔案：`XaiverSixtySecondBurst.cs` 為共享 exact-effective registry；`Plugin.AllowsSkill` 最終同時檢查學習等級與 60/120；`XaiverTimelineBurstControls` 只暫時覆寫總開關，不使用額外 skill lease 修改 Salted Earth 或個別技能；`JobCombatOptionsWindow` 將 registry 成員從浮窗重複控制剔除、保留一般設定及舊 descriptor；`MeleeAutoRotation` 保留已觸發的 Stardiver。無實機測試；原生合法性、冷卻、距離及插技條件維持。
