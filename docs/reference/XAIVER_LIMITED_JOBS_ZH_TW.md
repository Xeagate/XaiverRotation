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

- 青魔法師只使用當前 24 格中確定有裝備的 Sonic Boom 或 Water Cannon；Waning Nocturne、未讀到技能組或無合法動作時不放。
- 馴獸師只使用驗證過的原生連擊與等級接 Smash Axe → Axeblade Bite → Shieldsplitter；不讀猜測的使魔量譜，不召喚、捕獲或更換使魔。
- 不會開怪、切換目標、使用道具或略過遊戲可用性、距離、視線與動作鎖。

## 下一階段的驗收條件

- 各自建立執行適配器，不借用一般法系／近戰循環，也不要為了配合現有註冊表而加入假的 PvP 規則。
- 用對應版本的客戶端表確認技能 ID、習得和變化條件；技能不在目前配置、使魔狀態未知或區域不允許時，不送出動作。
- 離線驗證青魔換技能組／模仿角色、馴獸師換使魔／TP 狀態；兩職均需檢查未登入、換地圖、脫戰和死亡復歸。
- 任何會犧牲玩家、捕獲或更換養成配置的技能，不加入通用自動動作預設。
