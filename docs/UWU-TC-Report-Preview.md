# 絕 究極神兵破壞作戰｜繁中服戰報對照與唯讀預覽

- [繁中服排行：絕 究極神兵破壞作戰](https://ranking.xivtc.com/#enc=ultimate_ultima_weapon)，2026-11-30 奧汀 7.3、14:19 通關。
- [FF Logs：XLKYfgPMyC24adVh 第 34 場敵方 Casts 事件](https://www.fflogs.com/reports/XLKYfgPMyC24adVh?fight=34&type=casts&hostility=1&view=events)，按表中事件順序與數字 ID；時間為該場紀錄顯示值，不作播放觸發、倒數或目標可選取的證據。
- [繁中客戶端 Action.csv（固定版本）](https://github.com/thewakingsands/ffxiv-datamining-tc/blob/8adc04cbe4eb469017025a80d9a439451805523d/Action.csv) 核對名稱；[固定 BMR 列舉](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Stormblood/Ultimate/UWU/UWUEnums.cs) 及[狀態機](https://github.com/Xeagate/BossmodReborn/blob/30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f/BossMod/Modules/Stormblood/Ultimate/UWU/UWUStates.cs) 提供演員與事件型態；不把 FF Logs 演員編號當遊戲 OID。

| 區段 | 戰報見證（表上時間） | 即時預覽範圍 |
| --- | --- | --- |
| P1 迦樓羅 | 00:07.640 螺旋氣流 11091；01:16.420 大氣爆發 11093 | 僅同一迦樓羅實例的實際讀條 |
| P2 伊弗利特 | 02:24.383 地獄火焰 11102；03:02.659 噴發 11097 | 同一可選取伊弗利特實例；不把同名小怪或噴發命中 11098 當本體讀條 |
| P3 泰坦 | 04:31.026／05:01.076 大地撞擊 11517／11110 | 讀條可在不可選取時出現，因此不顯示「可打」 |
| 過場 | 07:13.350 誘導爆炸 11509、07:31.323 毒霧 11123、07:40.449 取消的超闇波 11124 | 只供參考；這些效果或取消讀條都不開 P4。前兩項雖被報表表列為 Cast，BMR 記為無讀條 |
| P4 究極武器 | 08:05.895 最終究極 11147；08:49.649 魔導火光 11143；09:09.385、10:27.787、11:25.752 追擊／爆擊／亂擊之究極幻想 11126／11596／11597；12:15.594 最終究極 11147；12:25.820 乙太波動 11144 | 先觀察泰坦死亡或 HP ≤1 且不可選；以究極武器本體讀條辨識過場起點，只有同實例實際恢復可選取才提示可打 |
| 最終三神 | 13:05.256 大氣爆發 11093；13:26.474 地獄火焰 11102；13:45.680 大地之怒 11152 | 觀察本場亂擊及乙太波動後，僅辨識實際讀條；不由單場紀錄預測三神順序、死亡或真正狂暴 |

入口：在絕神兵完整參考軸按「載入絕神兵 P1–P4 實戰觀察測試」，於區域 777 脫戰預備。完整參考表仍可另存及編輯，唯讀觀察版不覆寫檔案，也不提交玩家技能。回放使用合成演員觀察試驗順序、短暫脫戰守門、單人死亡不補舊提示和團滅重置。尚無衛月實機逐階段記錄，瞬發效果、狀態解除、後半站位、真正狂暴、完整可選取時間均不可宣稱已驗證。

## 來源查核與候選轉場修正（.391）

- [BMR .3900 UWUEnums](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UWU/UWUEnums.cs) blob `9fc8f4265a3719c9adb10592735cde20aab1f2eb`、[UWUStates](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UWU/UWUStates.cs) blob `b2868bbb3f2a3f1ff569bf00a448003770e7934a`、[UWU module](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UWU/UWU.cs) blob `c6500c3d5105a24c8a9ca0f0fbb66ec7c7d96d52`。原王短暫消失仍可能回來；伊弗利特 OID 0x221A 有四個演員，不能取第一個物件當主王。先觀察已鎖定原王死亡、或 HP≤1 且不可選取，再確認唯一下一王原生讀條，不能用缺席或固定秒數推測。合法退場後的短暫離戰僅保留觀察模式（90秒上限）。
- 唯一現有受保護可執行錨點仍為 P4 11143 魔導火光：實際同一可攻擊究極武器、原生約4秒 (3.85–4.15) 正確 AID，且送出前核對仍在同一讀條（150ms 容差），中斷、變更、過期不補。其他選定原生讀條只提供提示／資料，這次不增加自動施放權限。
- `examples/uwu-anchor-audit/uwu-reference-audit.json` 可直接在原時間軸編輯器載入，完整保留原內建 221 筆、127 個具體來源列標示 AID 及證據狀態；`source-aid-map.json` 列 38 個已核對 AID、BMR OID、讀條長度、受擊用途、原 PTL 來源行與分段參考輪次、FFLogs 見證。來源輪次**只是原始片段的列順序**，不當實際戰鬥輪次；終幕分支不假定固定走法。完整參考版保持唯讀規劃（不可預備，無自動技能）。原 UI可切換職業；全21職共用觀察並不表示21職都已配置自動技能。
- BMR OID 不是 `NpcNameId`。繁中 BNpcName 中迦樓羅、伊弗利特、泰坦有多個名稱列，現有通用 PTL 實際讀條校準採 NameId，沒有遊戲中 NameId 與 OID 對照的紀錄時不可直接填入 BMR OID。待現場資料確認，沿用原編輯器校準，不另建編輯器。
