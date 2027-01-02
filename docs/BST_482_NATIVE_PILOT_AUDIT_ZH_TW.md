# 馴獸師（BST）0.1.482 野外試驗：範圍與兩項時序缺陷
基準：正式 `2f8f87440db16dab2bd283b9791d1260fc4dd4b8`，tree `a164dbc9637a763de2d226a2b81e7ad4584222e9`。此審查不改實驗預設關閉，也不開放副本、自動選敵、捕獲、換獸、位移或 AoE。未操作玩家遊戲。

## 目前真正支援
- 只在明確指令 `/xaiver limited pilot`、指定五個野外區域、手動選敵且已進戰、控制窗開啟時，啟用同一場單體試驗；`pets` 才額外允許已配置使魔的 Battlehorn 一次。停止／脫戰／換目標／換區／死亡／其他自動控制啟用時解除。
- Lv1、2、12 基本斧連段；TP100–249 時的 4 種已知親和鏈、正確等級/狀態/量譜，本人與寵物 TP 分別讀取。Rally 與 Rallying Cheer 使用實際本能堆疊，只在跨 100 且不進入未支援的滿 TP 變招條件時使用。
- 50個現行 XBMPet 非零物種資料中，目前只有10個直接單體 Trick 的雙資料映射被允許（兩條攻擊資料、使魔歸屬、同一目標、兩條原生距離/視線、技能權限及實際可用性）。未宣稱其餘40個不可使用，只是還沒有獨立原生驗收。

## 兩個確證時序根因
1. 真實 Action 表的 Avalanche/Mistral/Spinning/Gale Axe 四個 base row（44884/44887/44888/44889）均為單體、非位移、職43、原生獨立 5 秒 recast group16，ActionTransient 明確說不共用其他技能 recast。舊 native adapter 把它們放入 `BeastGcd`，當一般 GCD 仍有效時卻不檢查既有單插技預算、也不標記已插。因而可能在 Trick/Rally 之後、甚至只剩不足0.9秒時仍送出獨立斧技。新路徑只把四個精確 row 在一般 GCD 正在走時算入原有單插技＋0.9秒限額；真正無 GCD 時仍留原本合法路線。保留 native Ready、動作鎖、實際資料類別/冷卻/目標與無 AoE、無位移檢查；原生拒絕不算成功或佔用已送插技。
2. 舊 `beastWeaved` 只在取樣恰好看到 GCD 停止時清除；玩家手動下一普通 GCD 已經開始，兩次取樣都 Active 卻已換 cycle，旗標就繼續阻擋所有後續合法 Trick／Rally。現在以同一精確 Lv1 基本 GCD clock 觀察有效 cycle+elapsed，僅在觀察到停止或 elapsed 明確回捲 >0.25秒時重開一次，未知時不放寬。不調整青魔原有路線。

## 尚未完成及獨立驗收計畫
官方職業指南確認七秒順時針親和、Sunstrider/Moonstalker兩半與 Universality，還有 Tempered Release / Borrow。50級滿250 TP 的實際變招：44930 Brutal Rage、44931 Hawkish Talons（6y AoE且突進），44932 Risen Fall（6y AoE）、44933 Calamity（10y直線AoE）。這4列都是 classless job0，需精確 parent morph、真實相反半環狀態/剩秒、實際 hitbox 及全範圍敵人安全、避免位移風險的額外設計。目前單體試驗刻意禁止，不可為完整性偷偷打開。
- 先在已允許的野外安全條件、明確選定一隻已交戰的目標，錄匿名本機實際 gauge/狀態/Config pet row/actor-pet-target 身分、精確 action/adjusted ID、原生 ready/reject、命中與 TP 扣除、七秒狀態和本能堆疊；已送出不能等同命中。
- 逐一核對全部配置使魔、通用與具名 Trick 的實際解析、寵物延遲命中／無法接近／不一致時停止；之後才考慮具名 Tempered Release/Borrow、各分類 Kinship / Beast Mode、Parting Blow 與召回/再召喚，需獨立明確模式許可，保留用戶的捕獲/養成選擇。
- 完整 Lv50 輸出須證明親和兩半、Rally 3 stacks 250TP、兩種方向、特殊變招、停手/位移／範圍控制，不能靠猜技能表擴展。Crucible、特殊副本、多目標、未交戰目標、寵物自動切換都尚未支援或驗收。
- 目前沒有安全可用的實際玩家戰鬥記錄。因此不能以離線測試或其他插件的支援聲稱馴獸師已完成。

## 可重現證據
- [官方職業指南](https://na.finalfantasyxiv.com/jobguide/beastmaster/) 與 [7.56 更新](https://na.finalfantasyxiv.com/lodestone/topics/detail/a8a526ad64db45c8ca8d1c7fdcce8a5eedaa18bc/)。
- [Action 表](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv) pinned blob `515b673829eedcefb61a2f1a9439393c9890ae5a`；[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ActionTransient.csv) blob `a89cfb6dd8cd998931a7c04b0e813a5c01c7d049`；[XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv) blob `9afba4664212548d603de6605674b9bffe5eab18`；[Pet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Pet.csv) blob `940da2f1bed95a5498fc98d19635e2f680b7c386`。只記錄必要資料欄，未附完整遊戲資料。
- RSR 實際 `BST_Reborn.cs` blob `9fbfb4952653f4eba6a21a646063dd71e8a291db`、`BeastmasterRotation.cs` blob `9b751d8a04ef1815ed5eeee14f8a6166d0819f7c` 已核對 4 base 親和映射一致，亦有另外的250 TP、放出/借用/換獸分支；僅行為比對，不引入上游程式。
- [ClientStructs JobGauges](https://github.com/aers/FFXIVClientStructs/blob/main/FFXIVClientStructs/FFXIV/Client/Game/Gauge/JobGauges.cs) blob `1bb47aa50f1bfb58fb8b6b7b89691b7b12115df5` 確認 gauge 的獨立 TP、CurrentAffinity 及 InstinctualComboState 欄；完整 finisher 狀態尚未接入。

`python tests/NativeLimitedBeastWeave.SmokeTests/run.py` 直接截取原生 adapter 的 Ready、Beast 選擇段、送技與 Stop，使用替身 native host 測試合法/禁止/拒絕、手動 cycle wrap、錯誤時鐘、級距、同 GCD 重複、原本 summon opt-in，CI 固定執行。 `--old` 是本地原 .482 tree 的實際對照；不要求正式 CI 存在舊本地 commit。
