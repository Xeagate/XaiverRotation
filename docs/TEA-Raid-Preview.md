# 絕亞歷山大｜繁中戰報與唯讀觀察預覽

- [繁中服排行榜](https://ranking.xivtc.com/#enc=ultimate_alexander)：Phoenix，2026-12-05 17:09，7.3，16:16 擊破。
- [FFLogs WfNrAg8D1B3KQmyt／第 4 場，敵方 Casts 事件](https://www.fflogs.com/reports/WfNrAg8D1B3KQmyt?fight=4&type=casts&hostility=1&view=events)
- 繁中名稱另以 [繁中客戶端 Action.csv](https://github.com/thewakingsands/ffxiv-datamining-tc/blob/8adc04cbe4eb469017025a80d9a439451805523d/Action.csv) 的固定提交核對。
- 副本 OID／階段條件：[BMR TEAEnums](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Shadowbringers/Ultimate/TEA/TEAEnums.cs)、[TEAStates](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Shadowbringers/Ultimate/TEA/TEAStates.cs)。

| 段落 | 本場事件順序（時間僅為可重查的戰報索引） |
| --- | --- |
| P1 | 00:18.228 傾瀉 18470 → 00:41.627 苦痛之手 18477 → 01:08.717 萬變水波 18466 |
| P2 | 02:39.823 龍捲風 18882 → 02:42.859 非最終審判 18494 → 02:49.011 系統連接 18495 → 03:50.389 終審開庭 18491 → 04:38.814 終審閉庭 18492 |
| 過場 | 05:06.694 時間停止 18522（不是可選取證據） |
| P3 | 05:44.738 時空潛行陣列 18543 → 07:16.198 次元斷絕陣列 18542 → 08:26.495 召喚亞歷山大 19029 |
| P4 | 10:53.736 終審判決 18557 → 11:43.298 未來觀測α 18555 → 12:58.137 未來觀測β 19219 → 14:49.307 株連 18580 |

執行時只在地圖 887 讀取實際場上物件與讀條，不按戰報秒數觸發。P1 須見液體實例死亡後，P2 兩個王均從物件表明確可選取；P2 兩隻都不可選取且至少一隻受傷後，才等待 P3 可選取。P3 鎖定實例到 1 HP 以下且沒有讀條後，P4 須取得唯一可選取的完美亞歷山大。不把物件消失、完整血量待機實例、錯誤實例、過場讀條當成確認。未確認即不前進。這是有範圍的唯讀預覽，不支援自動施放、技能佇列、走位，也未在衛月實戰驗證選取旗標與提示出現時間。
