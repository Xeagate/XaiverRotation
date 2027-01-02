# XaiverRotation 0.1.484 候選：23 職業查核及變更矩陣

基準為正式 0.1.483.0（`249cd6c03e58cb79c9632c4538b86506eb68fc03`）。本輪先分開核對、重播及修復，再合成同一候選。既有一般職業 21 職的共用單／群體、技能開關、目標／距離、原生合法性、教學／停止／接續及時間軸守門保留。兩個限制職仍是預設關閉、需本人本場明示啟用的少量野外區域獨立試驗，不屬於一般循環或自動副本支援。

| 職業 | 查核的實際路線（不等同完整戰鬥） | 本次實際程式變更 |
|---|---|---|
| 騎士 PLD | 等級／任務、法術與物理連段、遠離技能、原生充能、一般／時間軸減傷與目標 | 無新缺陷修正 |
| 戰士 WAR | 資源／怒氣、Infuriate、續增益、獨立減傷、遠離飛斧、低同步 | 無新缺陷修正 |
| 暗黑騎士 DRK | 傷殘遠距原生合法性、黑血／魔力、技能充能、減傷與自有時間軸；原先具體修正回歸 | 無新缺陷修正 |
| 絕槍戰士 GNB | 子彈、Double Down、Continuation、獨立與保留減傷、精確早送技 | 無新缺陷修正 |
| 武僧 MNK | 原生拳式、鬥氣／Blitz、Perfect Balance 後精確變化與接續；連續路線 | 無新缺陷修正 |
| 龍騎士 DRG | 等級不同的龍劍、Fang/Wheel／Drakesbane、既有身位與遠距聚念；連續 ST／AoE 選擇 | 無新缺陷修正 |
| 忍者 NIN | 已觀測印法、Fuma/Ten/Chi/Jin、Raiju／Phantom、Ninki，拒絕及擁有序列；連續路線 | 無新缺陷修正 |
| 武士 SAM | 梅鏡止水、Sen／居合、Ogi／Kaeshi、Shoha 溢出、低等級及原生變化；連續路線 | 無新缺陷修正 |
| 鐮刀使 RPR | Soul builder、Shroud、Executioner、Perfectio、Harvest Moon、遠距與原生拒絕 | 已具一個合法 Soul Slice／Scythe 充能且早送技不能合法送時，保留實際 GCD，不先排普通連擊。未放寬共同佇列。 |
| 毒蛇劍士 VPR | Reawaken、Generation／原生變化、coil 資源、已承諾接續與遠距 Tail | 保留已合法、仍有原生接續證據的 Reawaken 起手，不讓提前普通 GCD 搶走。 |
| 吟遊詩人 BRD | Hawk／Barrage、歌、Iron Jaws、Apex／Encore、同一原生收據四次 GCD | 無新缺陷修正；新增連續收據回歸 |
| 機工士 MCH | 鑽頭／空氣錨、Wildfire／Hypercharge、低等熱量／電量／Queen、整備；先前 .481 回歸 | 無新缺陷修正 |
| 舞者 DNC | Standard／Technical 舞步、Saber、Flourish、扇舞、同一原生收據五次 GCD | 無新缺陷修正；新增連續收據回歸 |
| 黑魔道士 BLM | AF/UI、Firestarter／Paradox、Thunder、Polyglot、MP、等級／移動與 .479 回歸 | 無新缺陷修正 |
| 召喚士 SMN | 寵物、任務同步、Demi、三蠻神原生變化、Flash／Ruin 及 Aetherflow | 無新缺陷修正 |
| 赤魔道士 RDM | 雙詠唱、Acceleration、魔元與魔法劍、Grand Impact／終結、距離與 native receipt | 無新缺陷修正 |
| 繪靈法師 PCT | Starry Muse／Hyperphantasia、顏色變化、Hammer、Rainbow／漆量 | Inspiration 臨界且原生已確認精確顏色變招時，保留原有優先，不以提前 Hammer 或普通技能取代。 |
| 白魔導士 WHM | HP 需求、Tetragrammaton、花、Benediction、驅散與受擊／已接受回復 | 按實際等級與 native 充能；同目標 Tetragrammaton 已接受等待效果期間不重複送回復。 |
| 學者 SCH | Aetherflow、妖精、盾／治療優先、緊急／回復、驅散及接受收據 | 無新缺陷修正 |
| 占星術士 AST | Essential Dignity／Intersection／Lightspeed、卡片、回復／驅散、目標與收據 | 按實際等級、native 充能；僅 Essential Dignity 同一既有回復收據等待效果時不重送。 |
| 賢者 SGE | Eukrasia、Phlegma 等級／變招／充能、盾與 Addersgall／驅散 | 只對三個精確 Phlegma rank 在共享 GCD 手尾允許已確認的剩餘充能，保留原生合法性；不放寬其他有獨立冷卻的 GCD。 |
| 青魔導士 BLU | 已配置的 24 格、實際 learned root／原生變化、手動功法、低 MP、精確 DPS 模仿無月之笛及單體攻擊 | 新增 Reflux、Abyssal Transfixion、Blood Drain、White Death；保護手動功法，Off-guard 安全空檔，沒有配置 Moon Flute 才新增 DPS 模仿冷卻路線。 |
| 馴獸師 BST | 原生本人／使魔各自 TP、親和、自有狀態、使魔身份／實際具名技能、接受收據 | Trick 10→15 個直接單體物種，反向已取得的親和連段、明示群體條件且合法原生 250 TP 非位移終結、明示獨立 release 權限的 2 物種。 |

## 證據分層

- 21 一般職共享完整核心（包含既有等級、控制、時間軸、目標及安全模型）；「無新缺陷」僅代表本輪已測情境沒有找到須另改的確定錯誤，不表示所有路徑或實戰已驗收。
- 具體新修正取自實際程式選擇／送前守門和可執行 native-mocked fixture，不是以看似合理的技能表代替。六近戰證據：[`NativeMeleeSequentialAudit`](../tests/NativeMeleeSequentialAudit.SmokeTests/README.md)。七遠程與法系證據：[`XAIVER_483_RANGED_CASTER_AUDIT_ZH_TW`](XAIVER_483_RANGED_CASTER_AUDIT_ZH_TW.md)。四坦四補證據：[`XAIVER_483_TANK_HEALER_AUDIT_ZH_TW`](XAIVER_483_TANK_HEALER_AUDIT_ZH_TW.md)。兩限制職詳細證據：[青魔導士](reference/XAIVER_LIMITED_JOBS_ZH_TW.md)、[馴獸師](BST_483_FIELD_EXPANSION_ZH_TW.md)。
- 連續的 mock GCD 接受／收據、單一時間窗決策矩陣、源碼審閱是不同類型的證據；測試數目亦不能相加稱為實戰次數。共用 .483 regression 不作為本版的新缺陷數。
- 仍待使用者有意願的實機驗收：所有職業完整 60／120 秒實戰循環、實際伺服器接受與命中、團輔／移動／副本時間軸、坦克減傷介入時點、治療回饋及寵物延遲。BLU 未驗證所有配裝／副本／AoE；BST 未驗證其餘 35 Trick 物種、48 Release 物種、位移終結、捕獲／換獸／特殊副本。既有群攻門檻不降低。無使用者電腦、角色或實際遊戲操作。
