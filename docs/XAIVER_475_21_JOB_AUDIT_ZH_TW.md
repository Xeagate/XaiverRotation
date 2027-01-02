# 0.1.475 候選：21 職 PvE 循環與浮窗重新稽核

本輪以已正式發布的 0.1.474、source commit `da9085eb09a5f3b92849c73c99ff9b8f8a208251` 為基準。逐職檢查實際 adapter 的起手/續戰、原生 GCD/插技、120/60 獨立開關、已取得的變招、資源與充能、等級同步、距離與已交戰目標、手動/時間軸保留。共用原生替身佇列矩陣為 3,955 個檢查、0 失敗；矩陣不是實際遊戲。另有各職定向實際來源提取重播、現有引擎/分發測試。僅修正已重現的問題，不以另一插件的不同策略作為「一定錯誤」的證明。

## 逐職結論

| 職業 | 已核對實際規則與定向結果 | 尚未宣稱 |
|---|---|---|
| 騎士 PLD | Lv60 連段任務回退、64聖靈、68戰逃/安魂、76贖罪及兩變招、80/90魔法連段、榮耀之劍、MP/遠距備援。五個精確 jobless 衍生技於早排隊可被搶位，與WAR合計舊92/101、修後103/103（含追加邊界）；只保留下一真正就緒 GCD。 | 不強改最佳爆發排程；未測實戰。 |
| 戰士 WAR | 戰場風暴預備與 Storm’s Eye / Storm’s Path、免費與 paid spender、解放/戰嚎、原初混沌、手動位移後續及Lv同步。三個原生變招同上；額外 Lv71–100 戰嚎 imminent cap 舊68/73→新73/73，沒有Nascent Chaos/IR並具原生安全插技等條件才觸發。 | 不自動位移；未取得使用者當下戰鬥停手紀錄。 |
| 黑騎士 DRK | Lv70獨立預排、96免費原生變招保留、黑血/MP/黑暗之力、保留3000MP策略、暗影使者/精雕/腐穢大地、傷殘遠距本人可確認，實際既有回歸繼續。 | 無新增本輪確定缺陷；絕巴哈實戰/時間軸未修改。 |
| 絕槍戰士 GNB | Lv60烈牙2充能、Lv70續劍、80/90/100變招/倍攻/血壤、彈藥2/3與暫時容量、60無情、閃雷彈。原生烈牙防滿已規劃但提前送技搶先，舊26/31→31/31，保留已開始連段、真正必要倍攻存彈、高等級群體優先。 | 實戰充能與延遲仍待驗證。 |
| 武僧 MNK | 原生身形/每式資源、Lv50–59與60必殺、脈輪/Nadi、Riddle60/120、Wind/Reply獨立、遠距鬥氣、真北；沿用既有Form Shift與原生定向回歸。 | 本輪無新增可重現缺陷，不擅改整套起手。 |
| 龍騎士 DRG | 連段增益、60/120、身位與已準備後續、末插Life Surge；實際定向100項測試與既有低階回歸。保留兩插窗口的原優先，不在末插錯過已確認連段。 | 未測實戰身位/插技。 |
| 忍者 NIN | 近期既有生殺與奪/結印與防溢出、分身忍氣保留，新增僅真正觀測開戰才啟動起手延遲，3,236 項實際來源檢查；另測舊結印/接技/時間軸。 | 手動開始天地人中段的意圖仍需另案確認。 |
| 武士 SAM | 已觀測開戰的天道、閃/居合與回返接續、60閃影/紅蓮或120意氣衝天、早排隊防搶、彼岸花/明鏡、劍氣與震天保留；沿用 .473 實際重播。 | 本輪無新增可重現缺陷；不改玩家指定路線。 |
| 鐮刀死神 RPR | 原生附體/夜遊及遠距接續、身位與末插、burst資源、已準備Perfectio原生候選不被早排隊搶占，第一輪261個指定與17個新Perfectio測試。 | 不猜測實機位置或連線狀態。 |
| 蝰蛇劍士 VPR | 原生確切十個基本變招（含背面終結）才可早排隊，256個指定檢查；移除浮窗起手項但保留內部偏好和手動設定。 | 遊戲裡完全未出背面技的現象仍待確認。 |
| 吟遊詩人 BRD | 既有歌、充能/DoT、120、Hawk Eye 與 Barrage 不覆蓋；256排列+8轉換定向。 | 實戰Buff時間與操作沒取得。 |
| 機工士 MCH | 飛鋸原生預排、承諾的熱動作、電量防溢出在機器人已在場或確定停用時不死鎖；288+8定向，未知不繞過。 | 真實機器人/熱量生效未捕捉。 |
| 舞者 DNC | 已開始舞步不被打斷、明確獨立60 Flourish 路徑，768+4定向；劍舞左右鍵分離，獨立普通劍舞開關預設ON，保留已取得的拂曉舞。 | 沒有自行選舞伴或改其設定。 |
| 黑魔法師 BLM | Lv42–89 真正持有火苗且星極火1層時可合法免費爆炎恢復3層；109與356整組實際選擇/送技前測試含PCT；既有低等級、三敵轉冰、移動/MP原生限制。 | 不擅自切換短窗轉冰策略。 |
| 召喚士 SMN | 精確 attunement/Demi/炎風後續，原生特殊動作不再讓普通填充提前搶位；Phoenix/Solar開啟與等級同步，Lv6–100各習得節點/群體；150個 source-linked 選擇回歸另有任務/加階/真實原生範圍。寶石獸獨立補召預設ON，不替換Demi/短暫召喚，不重覆送出。 | 使用者實際只打普攻的完整遭遇待實戰對照。 |
| 赤魔法師 RDM | 連段、魔元、120/60、移動與禁位移、Acceleration已持有且即將到期時先消耗，充能防溢出；1,920到期與640排列定向。 | 不擅自改碰近戰的風險/手動操作。 |
| 繪靈法師 PCT | 原生顏料、減色混合及無期限黑色顏料不覆寫；重查原生狀態後才送出，與BLM合計109+356定向。 | 不擅改畫布/戰鬥外預設。 |
| 白魔法師 WHM | Dia/GlareIV到期優先、Misery、PoM/Assize、Benediction及百合急救。原生 healer 實際來源選擇重播通過。 | 上游特定條件以百合保障移動/防滿更積極；此輪不擅自對無受傷隊友追加治療。 |
| 學者 SCH | Bio/Broil/Ruin II移動、連環計/埋伏攻擊、保留末一以太流、補寵與熾天使/轉化保護、融光/急救與重覆抑制。獨立仙女開關預設ON、實際保存技術回歸。 | 不強傾瀉治療豆或改使用者治療偏好。 |
| 占星術士 AST | Divination/Oracle、DoT與Malefic、Lord窗口、焦點手動卡牌、Essential Dignity/Lightspeed與覆蓋判定；原生 healer 選擇重播。 | 上游自動選隊友不同於現有手動焦點授權，不擅自改行為。 |
| 賢者 SGE | Dosis/Eukrasia短GCD和持有權、Phlegma原生充能與距離、Toxikon、Psyche60、Addersgall、Taurochole/群體/直接治療防重覆，原生 healer 選擇及既有特殊GCD回歸。 | Phlegma爆發保留池化是上游優化差異，本輪不臆測為故障。 |

本輪四補新增實際選擇器30項，不含或替代既有賢者特殊GCD及團減原生替身測試。身位常顯僅在有效PvE目標，和自動走位/真北/時間軸權限分開。任何「native-ready」均屬確切 client 狀態接口在替身中的重播，不代表未知真實客戶端、網路延遲、目標變化一定成功。禁止技能、無有效目標、等級與原生距離等必須仍由 native 最終閘門確認。

## 坦補上游比對來源

實際讀取 AEAssistDev/AEAssist 的主線 tree `07a65a72bf2d05fcb83f7320e754e53b645581cc` 與 FFXIV-CombatReborn/RotationSolverReborn 主線 tree `e02e7bb69403d176d42e29382df847e0eb1a7ea7`。以下為讀取過的確切源檔 blob（不是把其專案整套移植），其餘同職業 Policy、Gcd/Ogcd、傷害/治療及原生欄位亦分別比對。

| 職業 | AE實際規則 blob | RSR實際角色 blob | Guide |
|---|---|---|---|
| GNB | GunbreakerGcdRules d89ea492f8d882772341e68b8fb2469ffc79cfd3 | GNB_Reborn 2d1a24e7243e21228ccbd421c6dd457eac251446、GunbreakerRotation 7ad8d0ddff964758f79677600b62442a326a863e | [GNB](https://www.thebalanceffxiv.com/jobs/tanks/gunbreaker/basic-guide/)、[官方職業](https://na.finalfantasyxiv.com/jobguide/gunbreaker/) |
| PLD | PaladinGcdRules bd04374d5f960f54b375d502b2caf406a35ae075 | PLD_Reborn e2fbb968ae0dc17efd0ab9bbddc957c1a784b5af | [PLD](https://www.thebalanceffxiv.com/jobs/tanks/paladin/basic-guide/) |
| WAR | WarriorGcdRules f66f250a35c1cea92a375693b12a8d926ad8046b、WarriorOgcdRules cd26f1fd19cbe0cd533a165ab6614be312fc913f | WAR_Reborn c382c162cc862669ef9cf4fa2847a1742ddd751c | [WAR](https://www.thebalanceffxiv.com/jobs/tanks/warrior/basic-guide/) |
| DRK | DarkKnightGcdRules 7eb79fe78bb13a69719b9097ed3b122f08fe20b7 | DRK_Reborn 3c491d2d243d5db5826c4353c200911da6dc5e7d | [DRK](https://www.thebalanceffxiv.com/jobs/tanks/dark-knight/basic-guide/) |
| WHM | WhiteMageDamage c07dc9b9c0cc0261c9d87b15b0f5b9753c816af4 | WHM_Reborn 0d8553805388cd2164ecce2149ebf0192b76f186 | [WHM](https://www.thebalanceffxiv.com/jobs/healers/white-mage/basic-guide/) |
| SCH | ScholarDamage 2326e7c9cfcb5d27520e5538f21951c81b3e7a8c | SCH_Reborn 5a54f40d681c860ba9e89d834aff89e3f9ec99b4 | [SCH](https://www.thebalanceffxiv.com/jobs/healers/scholar/basic-guide/) |
| AST | AstrologianDamage 53b33b7e55baa78318ce924fa8620e1cc6fee376 | AST_Reborn 6576cdc98c723b49c4a3c0c12ffed34ccc12b735 | [AST](https://www.thebalanceffxiv.com/jobs/healers/astrologian/basic-guide/) |
| SGE | SageDamage b87a599c018269be49069e2ad9a57df2d53bca4a | SGE_Reborn c89cc84c2ac6b926802e1807f4764e36e861b8f9 | [SGE](https://www.thebalanceffxiv.com/jobs/healers/sage/basic-guide/) |

來源：<https://github.com/AEAssistDev/AEAssist> 與 <https://github.com/FFXIV-CombatReborn/RotationSolverReborn>。上游策略可能因安全偏好、計時、資源保留與遊戲版本不同，不能直接要求一比一全部相同。本版正式 Windows/API15 與公開封裝檢查待整合完畢後另外確認。
