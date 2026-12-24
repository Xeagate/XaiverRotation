# 21 職群攻門檻稽核（2026-12-24）
基準 0.1.357.0 正式上架版；使用者回報暗黑騎士單體沒有腐穢大地。盤點 `XaiverOffensiveAoePolicy.Footprint` 所有職業表與各原生決策/送招入口，以技能身份及「是否有同用途的單體替代」逐一分類。保留現有三個已交戰目標規則，不當作實戰性能全部通過。

| 職業 | 查核範圍與取捨 |
|---|---|
| PLD | Circle of Scorn 已有一敵合法範圍例外；Total Eclipse/Prominence/Holy Circle 為群體替代，保留。 |
| WAR | Overpower、Mythril Tempest、Steel Cyclone/Decimate/Chaotic Cyclone、Orogeny 與單體套路或 Upheaval 互斥，保留。 |
| DRK | 3639 Salted Earth 是獨立冷卻，原要求三敵造成單王不放；新增本職循環一個有效敵人、5米命中箱判定。保留已存在地面效果、技能開關/原生插技與冷卻。25755 是 Salt and Darkness 真正操作 ID，仍由自身狀態及變招判斷；25756 衍生效果中心未知，保留既有阻擋。其餘 Flood/Quietus/Impalement/Abyssal Drain 等為單體替代。 |
| GNB | Bow Shock 既有單敵例外；Demon 連段、Fated Circle/Brand 保留三敵。 |
| MNK | Arm/Rockbreaker/四面腳連段、Howling Fist/Enlightenment 為群體脈輪替代，原本仍可使用單敵技。 |
| DRG | Doom Spike/Sonic Thrust/Coerthan/Draconian Fury 群體連段；獨立跳躍爆發不在三敵表。 |
| NIN | Death Blossom/Hakke、Katon/Goka、Huton、Doton 及天地人群體路線、Hellfrog/Deathfrog 為群體替代；單體 Raiton/Suiton/Bhavacakra 等獨立。 |
| SAM | Fuga/Fuko/Mangetsu/Oka/Goken、Kyuten、Guren 均有單體對應。已選錯群體變招不因單王解除全域門檻。 |
| RPR | Spinning/Nightmare/Whorl/Soul Scythe/Guillotine/Grim Swathe/Grim Reaping/Lemure’s Scythe/Executioner’s Guillotine 群體對應，保留。 |
| VPR | Steel/Hunter/Swiftskin/Jagged 等群體連段及 Last Lash/Twinfang/Twinblood Thresh 群體對應，保留。 |
| BRD | Quick Nock/Ladonsbite、Rain of Death 與 Bloodletter 共用資源、Wide Volley/Shadowbite 群體對應；保留。 |
| MCH | Ricochet 2890 是單獨充能（與 Gauss Round 不共用）；原三敵限制阻擋單王低等級同步技能。只在機工正常循環允許一個已交戰目標、仍需原生充能與插技；Double Check/Checkmate 已不在三敵表。Spread/Scattergun/Auto Crossbow/Bioblaster 保留。 |
| DNC | Windmill/Bladeshower、Rising/Bloodshower、Fan Dance II 皆群體替代，其他舞步/完成及獨立傷害未被表阻擋。 |
| BLM | 核爆（Flare 162）一般群攻要三敵，但既有 100 級火相、原生低 MP、耀星量譜不足的單體橋接分支被同一門檻卡住。僅在已存在 CanBridgeBlackFlareStar 條件成立時允許確認目標；其他 Flare 或群攻 Fire/Blizzard/Thunder/Freeze 原門檻不改。 |
| SMN | Outburst/Tri-disaster、寶石 Catastrophe/Outburst、Demi AoE 變體及 Painflare/Energy Siphon 都有單體替代，保留。 |
| RDM | Scatter/Impact、Verthunder II/Veraero II、Moulinet 連段等群體替代，保留。 |
| PCT | 三系群體 II 法術是單體色彩法術替代，獨立構想與終結技未在三敵表。 |
| WHM | Holy/Holy III 群體替代，Glare 及苦難之心不在三敵表。 |
| SCH | Art of War 兩階群體替代；傷害／輔助獨立技能不在三敵表。 |
| AST | Lord of Crowns 7444 是獨立抽到的攻擊卡，不該要求三敵。只在占星正常循環、一個已交戰且20米命中箱內允許；既有團輔/抽卡時機不改。Gravity 群體替代維持三敵。 |
| SGE | Dyskrasia III 路徑及 Eukrasian Dyskrasia 群體替代，獨立 Psyche 不在三敵表。 |

此次針對已明確重現四個規則缺口（DRK/MCH/AST/BLM），在職業及適用動作範圍內修正。共通三敵判斷、目標已交戰、範圍、冷卻、技能開關、手動停止、起手及匯入時間軸守門均保留。兩特職不擴大執行；這是原始碼與離線檢查，不是逐職遊戲內施放覆蓋率證明。尚未確認的配置相依、個人策略及真正技能效果待實測，不任意放寬。
