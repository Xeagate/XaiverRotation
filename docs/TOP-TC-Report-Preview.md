# 絕歐米茄：繁中服 TOP 事件切片

本切片提供純讀取的事件狀態機及離線測試。**已接到插件的物件輪詢，尚未進遊戲驗收或上架，也不是全場時間軸**。本輪範圍為 P3 Hello World 代表事件、P5 三運及 P5 → P6。

## 來源與實際對照

- [繁中服絕歐米茄排行](https://ranking.xivtc.com/#enc=ultimate_omega)：伊弗利特，2026-12-01 21:13:13，排行列標記 7.3。
- [FF Logs 敵方事件，第 29 場](https://www.fflogs.com/reports/vdYptHcZw96gyfFK?fight=29&type=casts&hostility=1&view=events)：手動核對畫面列與技能連結 ID。戰報 UI 的 Cast 分類也包括無讀條結算，不等於 CastStart；首領／分期／演出也不能作可選取證據。
- BMR 釘版 [TOPEnums.cs](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Endwalker/Ultimate/TOP/TOPEnums.cs)、[TOPStates.cs](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Endwalker/Ultimate/TOP/TOPStates.cs)。直接確認 P3 0x3D65、P5 0x3D68、P6 0x3D6D、Helper 0x233C，以及哪些技能讀條、哪些瞬發。
- [繁中客戶端 Action.csv](https://github.com/thewakingsands/ffxiv-datamining-tc/blob/8adc04cbe4eb469017025a80d9a439451805523d/Action.csv) 保留原技能名；Hello, World 本身是英文。

| 戰報順序，僅供溯源 | 技能 ID／名稱 | 切片承認的即時訊號 |
| --- | --- | --- |
| 05:06.723 | 31573 Hello, World | 已綁定的 P3 本體，開始讀條 |
| 05:30.861 | 31583 潛在錯誤：下溢、31584 潛在錯誤：性能 | Hello World 活動中，Helper 開始讀條 |
| 05:36.877 | 31578 嚴重錯誤：下溢、31579 嚴重錯誤：性能 | Hello World 活動中，Helper 的實際效果，不收 CastStart |
| 06:55.209 | 31588 嚴重錯誤 | P3 本體讀條可提示；只有實際效果才關閉本切片 |
| 09:11.266 | 31624 代碼：＊能＊（德爾塔） | 已綁定的 P5 本體，開始讀條 |
| 10:33.552 | 32788 代碼：＊能＊（西格瑪） | 同一 P5 本體，已見上一運不可選取再恢復 |
| 12:02.883 | 32789 代碼：＊能＊（歐米茄） | 同上 |
| 13:31.279 | 31623 盲信 | 本體開始讀條，只標記過場起點 |
| 13:32.568 | 32626 盲信 | 確認 Helper 成功讀條後，只能等待可選取。戰報顯示來源 Omega-F 2，實作以釘版 BMR 的 Helper OID 辨識 |
| 不在本場成功戰報 | 32627 盲信 | BMR 驗證的 Helper 失敗讀條；P6 開啟前同局阻斷 |
| 14:40.293 | 31649 宇宙記憶 | 僅已鎖定且證明本局可選取的阿爾法歐米茄來源 |

32626 在 31623 讀條開始後不久即出現，不要求本體讀完才接收。任何上述時間戳皆不參與判定。可選取必須由遊戲觀測器給；P6 第一筆有效可選取鎖定實例，重複不提示。P5 暫不可選取不是團滅；同局失敗、舊局與亂序事件不能讓 P6 誤開啟。

## 接線契約與非覆蓋

- 對地圖 1122 呼叫 BeginPull，已確認團滅／換區時呼叫 Stop；重開遞增 pull generation。Sequence 必須是原始事件順序，不可把收到順序重編後混入前一局事件。同一讀條若反覆輪詢可按 verified onset 去重。
- 傳入來源 OID、有效實例 ID、真正的 targetability、CastStarted／Effect。看不到 Helper 瞬發效果時不以任何替代秒數模擬。資料中途接入不足會保守不推進。
- 每個 Hello World 塔色或傳毒結算只發首筆代表提示；沒有四輪分組、玩家點名分派、所有三運內部機制、P1／P2／P4、P6 後續。回放採現地名稱與已驗證順序，targetability／失敗反例為合成，不是 FF Logs 原始封包或實機驗收。
- 不施放、不走位、不選目標、不寫設定。

## 遊戲內有限實戰觀察

由時間軸編輯器載入絕歐米茄完整參考後，使用「載入絕歐米茄 P3、P5 → P6 實戰觀察測試」。原參考軸不變。進區域 1122、脫戰時預備，下一場 PvE 戰鬥開始後才接收觀測。只使用物件表實際可選取與可見讀條；不依選取目標，也不把物件消失當作不可選取。缺事件就不猜，不將 FFLogs 時間或遺失的瞬發轉成提示。

目前物件輪詢不提供真正 ActionEffect：31578、31579 和 31588 結算目前只在獨立事件回放內驗，遊戲不顯示其結算提示。短讀條可因輪詢或讀取暫停漏失，仍需實機檢查。Helper 成功與 P6 首次可選取若同一輪才看到，保守不判斷先後。脫戰結束，不嘗試在戰鬥訊號丟失時推進或猜階段；玩家倒下仍消耗已觀察事件但不顯示提示，復活不補發。此模式不套用戰技選項、不切換懸浮窗、不施放技能。
