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

## 野外試驗（預設關閉）

先在任一允許的野外區域（134、135、137、148、152）手動選敵並進戰，保持 Xaiver 控制視窗開啟，再輸入 `/xaiver limited pilot`。輸入 `/xaiver stop`、關閉控制視窗、脫戰、死亡、換目標、換職業／區域或啟用其他循環／時間軸會停止；下一場不會自動啟用。不適用於任何副本。

- 青魔法師只使用當前 24 格中確定有裝備的法術。攻擊姿態可安排 Off-guard、Mortal Flame、Bristle＋Song of Torment，另有 Sonic Boom 和 Water Cannon；坦／補模仿與 Mighty Guard 保留治療和減傷給使用者，只在無現有 Boost 時允許基礎填充。自身已有 Waxing 時檢查剩餘時間，不自動開月之笛；Waning Nocturne、Diamondback、互相衝突的模仿或讀不到技能組都會停手。
- 馴獸師讀取目前深度驗證的原生職業量譜：持有 100 TP 且親和狀態與量譜一致才依循對應斧技。玩家／使魔 TP 分開算；使魔通用 Trick 與具名行為必須都是單體；Cu Sith 的具名 Rake 為範圍，故本稿不代它下令。Rally 需有對應本能層數、能跨過 100、不溢出且有安全插技空檔。未自動召喚、捕獲或更換使魔，也未啟用 250 TP 的範圍或突進變化技。
- 不會開怪、切換目標、使用道具或略過遊戲可用性、距離、視線與動作鎖。

### 青魔法師手動爆發與坦姿

支援已裝備的 Matra Magic（須 DPS 模仿、手動開啟 Waxing）、Whistle／Triple Trident（有夠長的手動爆發窗才自動準備 Whistle；已手動準備則保留給 Triple Trident）、Mighty Guard 下的 Goblin Punch，以及敵人已暈眩才評估 Sharpened Knife。每招需通過遊戲原生技能、目標、射程、讀條和冷卻檢查。不自動切模仿、不自動開月之笛、不自動暈、不用帶擊退的 Rose of Destruction、沒裝就不送招。精確的時間門檻是保守離線設定（3／6 秒），不是實戰延遲保證。

## 查證與仍待實測

- 數字與技能機制比對 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv)、[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ActionTransient.csv)、[Status](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Status.csv) 與 [XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv)，不以其他插件的優先序當本案實作。遊戲內只有核對本地技能列、技能原始形態、射程、視線與就緒狀態後才送出。
- 量譜欄位／親和枚舉確認存在於本地 Dalamud 15.0.4.3 已安裝參考組件。只透過已具名的 `JobGaugeManager` API 讀取，不寫量譜、不找記憶體位址或安裝其他插件。
- 目前沒有遊戲端紀錄證明讀值與 UI 一致；需核對 Cu Sith 實際命令、親和變更、等級同步、換技能組、停止條件與原生回應。其他使魔、完整月之笛套組、AoE 與 250 TP 變招留待分別驗證。

## 下一階段的驗收條件

- 各自建立執行適配器，不借用一般法系／近戰循環，也不要為了配合現有註冊表而加入假的 PvP 規則。
- 用對應版本的客戶端表確認技能 ID、習得和變化條件；技能不在目前配置、使魔狀態未知或區域不允許時，不送出動作。
- 離線驗證青魔換技能組／模仿角色、馴獸師換使魔／TP 狀態；兩職均需檢查未登入、換地圖、脫戰和死亡復歸。
- 任何會犧牲玩家、捕獲或更換養成配置的技能，不加入通用自動動作預設。
