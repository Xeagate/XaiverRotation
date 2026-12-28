# .415 七絕及 AE 1.7 公開高難覆蓋核對

基準正式 .415 main 00efad5ead8337c8b2d3f0a2f3d104bea3843645，tree d81e742b3b8dd24a1602b3d0877698a3c6149335，本地 exact HEAD 6fb8e8c。候選僅在原編輯器絕神兵副本事件列補既有證據顯示，不改原草稿、錨點、行為組、技能權限、其他專案或個人設定。未操作遊戲、未發布。

固定 AE 1.7.0 [20c775dd73c4c98fb07f0ee67e647e7a7597aa19](https://github.com/AEAssistDev/AEAssist/tree/20c775dd73c4c98fb07f0ee67e647e7a7597aa19)。核對 [duties metadata](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/duties/metadata/duties.json)、[manifest](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/duties/manifest.json)：isHighEnd=true 共90本（Ultimate 7、Trial 46、Raid 29、Special 5、Dungeon 2、DeepDungeon 1）。90本皆有 hasCustomScript=true 且實際 script 目錄存在，不宣稱每本、每個機制/職業/實機皆完成。

官方 [timeline/encounters](https://github.com/AEAssistDev/AEAssist/tree/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters) 則有13份 schema4 phaseGraph：七絕、M9S–12S、EX74/75。數字為實際 JSON phaseGraph.phases 的 events、syncPoints、transitions 字段長度，不等於自動送技量。各檔仍有 unresolved。分段含過場、分支，不等於遊戲慣稱的大階段。

| AE 檔案 | 分段 | 事件/同步/轉場 | unresolved | Xaiver .415 原編輯器範圍 / 仍待補 |
|---|---:|---:|---:|---|
| ucob | 7 | 117/41/14 | 8 | 完整參考P1–5；DRK ST V3 14圖錨點（8有原生讀條校準）/68歷史行為組與23原生配置不重複；原生P1–P5、P3 9954–9959 只讀輸出窗，9942 四輪團減、P5 9962/64/65/67受保護。AE 另有 P1/P2 退場獨立 HP+targetable 等 phase sync。 |
| uwu | 14 | 84/49/36 | 1 | 完整參考P1–4（221事件），三蠻神退場與原生11147後同Ultima可選取、11143 前兩輪受保護且依實際一運二運轉場；第三輪僅參考。AE另列三神退場、LB3過場、三運、亂序三神及狂暴；AE P5一運等是 Xaiver P4內片段，不是同名P5。 |
| tea | 7 | 104/37/15 | 57 | 完整參考P1–4（184事件）；液體、雙體、Prime順序/退場，P1 18470第一次團減、P4 Perfect18557受保護。AE P4時空潛行/P5大審判及退場/P6 Perfect另分，Xaiver欠多段獨立回場及狀態效果校準。 |
| dsr | 10 | 182/65/23 | 15 | 完整參考P1–7（265事件）；P1 25300首次團減，兩眼及救援矛確認後P5 27526；AE門神與騎神不同ID，另P4/P5退場；雙龍等尚未全接。 |
| top | 10 | 96/54/21 | 13 | 完整參考P1–6（207事件）；P3 31573首次團減、P3/P6 31649部分受保護；AE P1–3另退場，P5德爾塔、西格瑪與歐米茄拆段；Xaiver未全接三運、盲信等。 |
| fru | 7 | 116/59/16 | 19 | 完整參考P1–5（184事件）；P1 40170首次團減，P1 40144、冰幕確認退場後P3 40265、P5 40306受保護；AE P3/P4退場，P2 40191/P3 40265邊界，Xaiver P2/P4完整多王與狀態未驗。 |
| dmad | 8 | 155/53/16 | 81 | 完整參考P1–5（320事件）；AE另有P1凱夫卡退場、P2雙腕、P3轉場、P4雙王、P5凱夫卡/新生艾克斯迪司與退場、P6終盤；P1以19504 HP<20+不可選取，轉場49740。Xaiver尚無受保護執行，50722未放行。 |
| m9s | 4 | 42/35/7 | 8 | 無同級完整內建分段圖；現有一般機制不等於整本分段。 |
| m10s | 4 | 84/33/6 | 26 | 同上；雙體及深海墳場另需證據。 |
| m11s | 3 | 41/32/4 | 22 | 同上；P1兩段與後段王獨立。 |
| m12s | 3 | 68/48/6 | 35 | 同上；野性分裂等。 |
| ex74 | 5 | 32/23/8 | 6 | 同上；列車炮塔、雷擊、脫軌事件。 |
| ex75 | 4 | 33/23/7 | 14 | 同上；虛無轉場與恩歐返回。 |

七絕機制 script RegisterOwnedActionId 唯一符號數（不是全部可執行): ucob70、uwu85、tea105、dsw2 120、top135、fru177、dmad123。AE [UWU script](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/duties/scripts/uwu/UwuEncounterScript.cs#L1606-L1690) 實際分開 AidTankPurge=11143 的 OnCastStarted/OnEventCast，[L1828–1838](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/duties/scripts/uwu/UwuEncounterScript.cs#L1828-L1838) 發布 Raidwide All8 提示，支持現有AID/團傷用途，不證明送技或實際命中。原 Xaiver exact 4秒/同王/輪次/技能條件不變。

PR [ShoOtaku logsAlign.ts f425e208](https://github.com/ShoOtaku/TimelineEditor/blob/f425e2081762a41b7a88e53550b4b5db59b78fea/timeline-editor/src/renderer/pr/logsAlign.ts#L114-L247) 離線配對及插外值；[WebTimeline parser e854ea01](https://github.com/PromeRotation/WebTimeline/blob/e854ea01b2928217c2afc1bc72924f0d9ff079f9/public/timeline-import-parser.js#L452-L489) 原圖階段分組。PR SDK公開 CastStart/ActionEffect 分離，未讀到私有運行內核。Xaiver 已有原圖 FFLogs 唯讀對齊、派生讀條/判定及手動 pin 保留 estimated；不是下一段實戰的固定時鐘。AE phaseGraph 使用實際事件、HP、targetable-changed、actor-spawn及複合條件，occurrence及同步窗口；planned duration不是實際命中。分段 ID不一致，不直接移植。

.391 examples/uwu-anchor-audit/source-aid-map.json 已核對38 AID、139 source-line映射（127個實際原圖列）；.415內建原BossTrack頁沒呈現，需另載 audit file。本候選直接嵌入既有來源資料，在原頁列/提示展示 AID/OID（非NameId）、reference event及來源片段輪次（非實戰輪次）、FFLogs見證。對歷史效果行172/234，只顯示現行同場 native11143 journal已核對 readbar onset及 sample tick；不聲稱 effect hit、不推下一段；第三輪275仍參考。未啟用現有意圖或無有效觀察、不同副本、停用/團滅不顯示本場校準。原行為組、授權和執行不變。尚未實機 GUI/實戰確認。
