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
- 馴獸師讀取目前深度驗證的原生職業量譜：持有 100 TP 且親和狀態與量譜一致才依循對應斧技。玩家／使魔 TP 分開算；只有通用 Trick **及**具名技能均為直接單體的 10 種使魔可以代下指令；會再檢查使魔玩家身分、使魔選中同一敵人、兩種技能路徑均在射程及視線內。Rally／Rallying Cheer 要能跨過 100 不溢出才在安全插技空檔排入。未捕獲、更換使魔，也未啟用 250 TP 的範圍或突進變化技。
- 不會開怪、切換目標、使用道具或略過遊戲可用性、距離、視線與動作鎖。

### 額外選用使魔召喚

馴獸師可用 `/xaiver limited pilot pets` 額外允許召喚：同一場最多送出一次，只選已在遊戲設定且確認直接單體的 Battlehorn 使魔；依第一、第二、第三號順序找就緒且等級已解鎖的號角。已召喚、無合法空檔、手動目的地改變或無法驗證使魔資料時不動。一般 `/xaiver limited pilot` 不會自動召喚。

允許列以 [XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv)、[Pet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Pet.csv) 與 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv) 交叉核對：coblyn、mandragora、mantis、apkallu、colibri、coeurl、antling、hydra、rotting goobbue、Karlabos。Cu Sith 不在其中：通用 45187 是單體，具名 Rake（44935）是範圍。在原生回放確認兩者如何解析之前，不能以單體假設替玩家放。

## 查證與仍待實測

- 數字與技能機制比對 [Action](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv)、[ActionTransient](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/ActionTransient.csv)、[Status](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Status.csv) 與 [XBMPet](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/XBMPet.csv)，不以其他插件的優先序當本案實作。遊戲內只有核對本地技能列、技能原始形態、射程、視線與就緒狀態後才送出。
- 量譜欄位／親和枚舉確認存在於本地 Dalamud 15.0.4.3 已安裝參考組件。只透過已具名的 `JobGaugeManager` API 讀取，不寫量譜、不找記憶體位址或安裝其他插件。
- 目前沒有遊戲端紀錄證明讀值與 UI 一致；需核對已允許使魔的實際命令與 Cu Sith 變招歧義、親和變更、等級同步、換技能組、停止條件與原生回應。其他使魔、完整月之笛套組、AoE 與 250 TP 變招留待分別驗證。

## 下一階段的驗收條件

- 各自建立執行適配器，不借用一般法系／近戰循環，也不要為了配合現有註冊表而加入假的 PvP 規則。
- 用對應版本的客戶端表確認技能 ID、習得和變化條件；技能不在目前配置、使魔狀態未知或區域不允許時，不送出動作。
- 離線驗證青魔換技能組／模仿角色、馴獸師換使魔／TP 狀態；兩職均需檢查未登入、換地圖、脫戰和死亡復歸。
- 任何會犧牲玩家、捕獲或更換養成配置的技能，不加入通用自動動作預設。
