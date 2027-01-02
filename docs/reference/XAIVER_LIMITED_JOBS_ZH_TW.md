# 限制職業：青魔法師與馴獸師

Xaiver 的既有循環仍涵蓋 21 個一般職業；22、23 的目標是另外支援以下兩個限制職。這份草稿先建立離線編輯器可使用的職業資料與隔離測試，後續野外試驗已接上獨立執行器，但沒有上架、未實戰驗收，也不宣稱完整支援。

| 職業 | ClassJob | 上限 | 執行前需實際讀取 |
| --- | ---: | ---: | --- |
| 青魔法師 BLU | 36 | 80 | 已配置的青魔法、技能可用狀態、乙太模仿角色與月之笛後的限制狀態 |
| 馴獸師 BST | 43 | 50 | 已配置／召喚的使魔、變化招式、玩家和使魔各自的 TP、親和與本能狀態 |

職業列可對照 [遊戲 ClassJob 資料](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ClassJob.csv)。等級與玩法以官方 [青魔法師指南](https://na.finalfantasyxiv.com/jobguide/bluemage/) 與 [馴獸師指南](https://na.finalfantasyxiv.com/jobguide/beastmaster/) 為準。兩職都不能進入絕境戰或 PvP；馴獸師也無法使用職能技能。

## 已核對的技能列（僅供離線參照）

直接對照 [遊戲 Action 表](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv) 的 ClassJob 欄；下方不是兩職的完整技能清單，也不代表技能已配裝、已就緒或同 ID 在本地客戶端可執行。

| 職業 | 技能與 Action ID |
| --- | --- |
| BLU（36） | Water Cannon `11385`、White Wind `11406`、Off-guard `11411`、Moon Flute `11415`、Mighty Guard `11417`、Diamondback `11424` |
| BST（43） | Smash Axe `44879`、Axeblade Bite `44883`、Shieldsplitter `44885`、First Battlehorn `44881`、Second Battlehorn `44892`、Third Battlehorn `44894`、Tempered Release `44890`、Borrow `44895` |

### 青魔法師追加支援：實際配裝與原生狀態

本次追加仍只適用於原本手動進戰、已明確選取的單體野外試驗，不是副本或青魔所有法術全面支援。

| 路徑 | 真實 Action／Status ID | 條件 |
| --- | --- | --- |
| 單體填充 | Reflux 18319、Abyssal Transfixion 18300、Sharpened Knife 11400 | 已裝備且原生確認可用；保留 Sonic Boom 短讀條優先，已有暈眩仍優先用 Sharpened Knife。兩種遠距法術帶內建 Heavy／Paralysis，不另外自動選敵或單獨控制。 |
| 回魔 | Blood Drain 11395 | 已裝備、MP 不高於20%，不在手動 Waxing、Boost、Harmonized 或手動功法中；清醒夢仍只用於安全空檔。 |
| 冰霧變化 | Cold Fog 23267 → White Death 23268；Touch of Frost 2494 | 只讀使用者手動開始的 Cold Fog；本人的有效 Frost、已裝備且已學得的原始技能，以及原生調整後的單體、瞬發技能均須確認。23268 本身不是可裝備法術；不可直接假設它已學得。 |
| 手動功法保護 | Cold Fog 2493、Chelonian Gate 2496、Auspicious Trance 2497、Phantom Flurry 2502、Apokalypsis 3644 | 保留手動施法、減傷或連續效果，不送替代技能。 |
| 非月之笛配裝爆發 | Matra Magic 23285、Whistle 18309／Triple Trident 23264 | 只有實際 DPS 模仿、法術組未裝備月之笛 11415，並且原生確認技能可用，才在無既有 Boost 時安排冷卻；準備 Whistle 需確認兩招與足量MP。已裝備月之笛就維持手動 Waxing 窗口。 |
| 獨立冷卻 | Off-guard 11411 | 原生 group5 非 GCD，實際詠唱時間＋硬直與排隊餘裕必須能放入既有 GCD 空檔，不借用手動瞬發。若沒有足長空檔則不自動使用。 |

來源（規格核對，不移植程式碼）：[官方青魔指南](https://na.finalfantasyxiv.com/jobguide/bluemage/) 說明法術為學習、24 格主動組合而非逐級固定技能。[遊戲 Action](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Action.csv)、[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/ActionTransient.csv)、[Status](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv) 逐列核對目標、效果範圍、原生技能與狀態；[RSR BLU_Reborn](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/e02e7bb69403d176d42e29382df847e0eb1a7ea7/RotationSolver/Rotations/Limited/BlueMage/BLU_Reborn.cs) 及 [BlueMageRotation](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/e02e7bb69403d176d42e29382df847e0eb1a7ea7/RotationSolver/Rotations/Limited/BlueMage/BlueMageRotation.cs) 核對冰霧原先裝備格、低MP與單體路徑。原生位置觀察阻擋移動中長讀條，送技前重新讀取全部24格；保持同一原生目標、可攻擊、射程、視線、解鎖、技能開關及原生就緒檢查。

## 野外試驗（預設關閉）

先在任一允許的野外區域（134、135、137、148、152）手動選敵並進戰，保持 Xaiver 控制視窗開啟，再輸入 `/xaiver limited pilot`。輸入 `/xaiver stop`、關閉控制視窗、脫戰、死亡、換目標、換職業／區域或啟用其他循環／時間軸會停止；下一場不會自動啟用。不適用於任何副本。

- 青魔法師只使用當前 24 格中確定有裝備的法術。攻擊姿態可安排 Off-guard、Mortal Flame、Bristle＋Song of Torment，另有 Sonic Boom 和 Water Cannon；坦／補模仿與 Mighty Guard 保留治療和減傷給使用者，只在無現有 Boost 時允許基礎填充。自身已有 Waxing 時檢查剩餘時間，不自動開月之笛；Waning Nocturne、Diamondback、互相衝突的模仿或讀不到技能組都會停手。
- 馴獸師讀取目前深度驗證的原生職業量譜：持有 100 TP 且親和狀態與量譜一致才依循對應斧技。玩家／使魔 TP 分開算；只有通用 Trick **及**具名技能均為直接單體的 10 種使魔可以代下指令；會再檢查使魔玩家身分、使魔選中同一敵人、兩種技能路徑均在射程及視線內。Rally／Rallying Cheer 要能跨過 100 不溢出才在安全插技空檔排入。未捕獲、更換使魔，也未啟用 250 TP 的範圍或突進變化技。
- 不會開怪、切換目標、使用道具或略過遊戲可用性、距離、視線與動作鎖。

### 額外選用使魔召喚

馴獸師可用 `/xaiver limited pilot pets` 額外允許召喚：同一場最多送出一次，只選已在遊戲設定且確認直接單體的 Battlehorn 使魔；依第一、第二、第三號順序找就緒且等級已解鎖的號角。已召喚、無合法空檔、手動目的地改變或無法驗證使魔資料時不動。一般 `/xaiver limited pilot` 不會自動召喚。

允許列以 [XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv)、[Pet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Pet.csv) 與 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv) 交叉核對：coblyn、mandragora、mantis、apkallu、colibri、coeurl、antling、hydra、rotting goobbue、Karlabos。Cu Sith 不在其中：通用 45187 是單體，具名 Rake（44935）是範圍。在原生回放確認兩者如何解析之前，不能以單體假設替玩家放。

### 青魔法師手動爆發與坦姿

支援已裝備的 Matra Magic（須 DPS 模仿；裝備月之笛時須手動開啟 Waxing，未裝備時依實際就緒）、Whistle／Triple Trident（裝備月之笛時須有夠長的手動爆發窗；無月之笛且實際 DPS 模仿可依照原生就緒準備。已手動準備則保留給 Triple Trident）、Mighty Guard 下的 Goblin Punch，以及敵人已暈眩才評估 Sharpened Knife。每招需通過遊戲原生技能、目標、射程、讀條和冷卻檢查。不自動切模仿、不自動開月之笛、不自動暈、不用帶擊退的 Rose of Destruction、沒裝就不送招。精確的時間門檻是保守離線設定（3／6 秒），不是實戰延遲保證。

### 青魔法師 MP 回復

預設不改開啟方式。在同一個已手動選敵進戰的試驗中，確認已裝備的共用冷卻技能、實際有安全插技空檔，等級至少 14、MP 不高於 60%，且沒有清醒夢或月之笛前／後狀態時，可使用清醒夢。這招是職能技能，不占 24 格青魔法；本地技能資料仍須符合職能分類、目標為自己且可使用。離線用例含 60% 邊界、等級同步、無技能組、既有狀態與空檔不足。實戰仍須核對低 MP 轉向及插技是否拖到下一個 GCD。

身分核對：[官方角色技能指南](https://na.finalfantasyxiv.com/jobguide/pictomancer/)、[Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv)、[ClassJobCategory](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ClassJobCategory.csv)、[Status](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Status.csv)。

## 查證與仍待實測

- 數字與技能機制比對 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv)、[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ActionTransient.csv)、[Status](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Status.csv) 與 [XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv)，不以其他插件的優先序當本案實作。遊戲內只有核對本地技能列、技能原始形態、射程、視線與就緒狀態後才送出。
- 量譜欄位／親和枚舉確認存在於本地 Dalamud 15.0.4.3 已安裝參考組件。只透過已具名的 `JobGaugeManager` API 讀取，不寫量譜、不找記憶體位址或安裝其他插件。
- 目前沒有遊戲端紀錄證明讀值與 UI 一致；需核對已允許使魔的實際命令與 Cu Sith 變招歧義、親和變更、等級同步、換技能組、停止條件與原生回應。其他使魔、完整月之笛套組、AoE 與 250 TP 變招留待分別驗證。

## 下一階段的驗收條件

- 各自建立執行適配器，不借用一般法系／近戰循環，也不要為了配合現有註冊表而加入假的 PvP 規則。
- 用對應版本的客戶端表確認技能 ID、習得和變化條件；技能不在目前配置、使魔狀態未知或區域不允許時，不送出動作。
- 離線驗證青魔換技能組／模仿角色、馴獸師換使魔／TP 狀態；兩職均需檢查未登入、換地圖、脫戰和死亡復歸。
- 任何會犧牲玩家、捕獲或更換養成配置的技能，不加入通用自動動作預設。


## 開放測試前的驗收表（目前未在遊戲內驗證）

| 用例 | 通過條件 | 要留的證據 |
| --- | --- | --- |
| 預設、錯職／錯區域、PvP、未進戰、教學模式 | 不進入執行、不送招。使用者須先手動選敵進戰且明確啟用 | 版本、區域 ID、職業 ID、模式及拒絕前後送招計數 |
| 出戰／換目標／換職／死亡／換區／關視窗／訓練模式切換 | 當場立即解除，不跨到下一場，不與一般循環或時間軸同幀送招 | 事件時間、actor/target 匿名 ID、最後一次請求與接受時間 |
| 青魔法師實際裝備與連鎖狀態 | 依實際已裝備技能；拔掉或換法術組後不沿用；坦／補不代開輸出爆發；Waning／Diamondback 停手 | 確認過的裝備槽、技能 ID、目標自身持續傷害來源、模仿狀態／Buff 時間與接受計數 |
| 青魔法師手動爆發 | 已有 Waxing 才走 Matra／Whistle 等規則；跨 3、6 秒邊界時保留合法決策，不自動開月之笛或消耗錯誤增益 | 實際 Buff 時間、動作鎖、已送出與遊戲確認的時間戳 |
| 馴獸師基本與親和 | 1／2／12 級解鎖正確；99／100 TP 與 249／250 TP 結果符合限制，狀態與量譜不一致就停；不擅自用滿 TP 的範圍／位移變招 | 原生量譜快照、遊戲 HUD 對照、連擊與親和，原始與變化後技能 ID |
| 馴獸師使魔召喚和指令 | 普通模式不召喚，選用 pets 模式每場最多一次，未知配置或已有使魔不換；主人、目標、距離與兩條攻擊資料吻合才送單體指令 | 既有配置、實際 ActiveBattlehorn、匿名使魔／主人／目標識別及實際命中的原生動作 ID |
| 餘額與封鎖 | 狀態不明不猜測量譜，不提交未涵蓋的 PvP、副本、自動捕獲或粗略類推的技能 | 操作盲測送招紀錄；不能僅用本地請求記錄推定成功 |

離線檢查、CI 建置、遊戲端送招確認、衛月可更新是四件事；不得用前兩項取代後兩項。
