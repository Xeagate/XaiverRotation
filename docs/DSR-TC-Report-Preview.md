# 絕 龍詩戰爭｜繁中服戰報核對與唯讀讀條預覽

- [繁中服排行](https://ranking.xivtc.com/#enc=ultimate_dragonsong)：奧汀，2026-11-28 23:00:07，7.3。
- [同一戰報 #1](https://www.fflogs.com/reports/CZ67nRrqMcxY2ByA?fight=1&type=casts&hostility=1&view=events) 是 P2 滅團場（2:51），可核對門神 P1；[戰報 #2](https://www.fflogs.com/reports/CZ67nRrqMcxY2ByA?fight=2&type=casts&hostility=1&view=events) 是檢查點起始的通關場（17:48），不能拿它證明 P1。FFLogs 的相對時戳只供交叉核對；查看讀條起點請開啟 **Include All Begin Casts**。
- 技能顯示名固定對照 [繁中客戶端 Action.csv](https://github.com/thewakingsands/ffxiv-datamining-tc/blob/8adc04cbe4eb469017025a80d9a439451805523d/Action.csv)；遊戲物件 OID 與技能類型獨立對照 BMR [DSW1](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Endwalker/Ultimate/DSW1/DSW1Enums.cs)／[DSW2](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Endwalker/Ultimate/DSW2/DSW2Enums.cs)。FFLogs 的角色 ID、客戶端物件實例 ID、TerritoryType 968 和 ContentFinderCondition 788 不是同一種欄位。

| 場次 | 階段 | 技能 ID／繁中名稱 | 戰報 Begin Cast → Cast |
|---|---|---|---|
| #1 | P1 | 25300 至聖／25306 無維空間 | 00:05.128 → 00:09.097 ／ 00:17.263 → 00:22.262 |
| #1 | P1 | 25302 多維空間斬／25310 天火 | 00:37.691 → 00:42.687 ／ 01:19.878 → 01:26.836 |
| #2 | P2 | 25544 阿斯卡隆之仁・隱秘／25555 蒼天之陣：雷槍／25569 蒼天之陣：聖杖 | 00:08.415 → 00:11.395 ／ 00:24.908 → 00:28.908 ／ 01:32.806 → 01:36.765 |
| #2 | P3 | 26381 墮天龍炎衝 | 03:22.179 → 03:27.179 |
| #2 | P4 | 26814 邪龍爪牙（右眼） | 05:27.087 → 05:30.077 |
| #2 | P5 | 27526 聖徒洗禮／27529 至天之陣：風槍／27538 至天之陣：死刻 | 07:37.871 → 07:41.834 ／ 08:02.707 → 08:06.669 ／ 09:02.947 → 09:06.917 |
| #2 | P6 | 27954 邪龍的吐息／27957 聖龍的吐息 | 同時 10:49.503 → 10:55.760 |
| #2 | [P7](https://www.fflogs.com/reports/CZ67nRrqMcxY2ByA?fight=2&type=casts&hostility=1&view=events&phase=8) | 28059 百京火光劍／28051 死亡輪迴劍／28057 十億火光劍／28206 無盡頓悟劍 | 14:19.956 → 14:25.946 ／ 14:41.190 → 14:47.178 ／ 15:05.683 → 15:13.681 ／ 17:46.843 → 取消 |

P6 輪替 27955／27956 和 P4 左眼同技能的來源配對另由 BMR 定義證實；上表只列這兩場中核對的實例。重演段有 25313 空間牢獄／25366 蒼天光翼和 25314 戰女神之槍；25316 純潔心靈同時有 06:35.105 取消的 Begin Cast 和 07:10.578 獨立 Cast 記錄，不將其解讀成救援成功、失敗或王可打。25533 萬物終結、26376 滅絕之詩、26810 苦悶怒嚎等瞬發事件也不冒充讀條。

在「絕龍詩」完整參考軸中點「載入絕龍詩 P1–P7 讀條觀察測試」，然後在區域 968 內脫戰時預備。標出的階段是最近一次有效讀條所屬的階段，不是轉場完成或可攻擊信號。只從本局物件的即時讀條提示，不採用參考時間，不出招、不切設定；完整參考軸不會改動。個人倒下不補提示，團滅／離戰後停止並可重新預備。無救援分支、可選取、瞬發效果或狂暴結算保證；未完成衛月實戰驗收。
