# 六個近戰的身位提示

逐項核對 [RSR 的技能身位對照表](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Engine/Helpers/ConfigurationHelper.cs#L9-L33) 與客戶端技能 ID。側面指敵人左或右側，不是畫面左右；背面以敵人的朝向為準。

| 職業 | 側面 | 背面 |
|---|---|---|
| 武僧 | Snap Punch、Pouncing Coeurl | Demolish |
| 龍騎士 | Fang and Claw | Chaos Thrust／Chaotic Spring、Wheeling Thrust |
| 忍者 | Armor Crush | Aeolian Edge；等級同步仍使用 Trick Attack 時，也提示其背面條件 |
| 武士 | Kasha | Gekko |
| 狩魂者 | Gibbet／Executioner's Gibbet | Gallows／Executioner's Gallows |
| 毒蛇劍士 | Flanksting Strike、Flanksbane Fang、Hunter's Coil | Hindsting Strike、Hindsbane Fang、Swiftskin's Coil |

- 純手打：讀取原生連段、狀態和變招。武士的明鏡止水和毒蛇兩個可用變招不再一律漏提示。
- 插件循環：有正式決策時以正式決策為準；未取得正式決策時可顯示預判。若已確定下一招不需身位，就不覆蓋成推測。
- 開啟戰技懸浮窗的「身位提示」即可看文字。預判補位只供顯示，不控制角色走位或真北；自動身位維持獨立。
- 切換目標、等級同步、真北生效與轉場仍需在遊戲內驗收。離線檢查涵蓋 22 個技能 ID、變招與預測優先順序。
