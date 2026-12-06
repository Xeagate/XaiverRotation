# 忍者開場爆發核對

對照 [RSR 7.58 的忍者開場優先級](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee/Ninja/NIN_Reborn.cs#L173-L291) 與[忍術分支](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/aed18130c07f75761c9ec733156356a54c32786e/RotationSolver/Rotations/Melee/Ninja/NIN_Reborn.cs#L367-L461)。

- 有合法目標且允許準備增傷時，用水遁（群體可用風遁分支）取得自身狀態。已存在效果不重結；外部手動結印不接管。
- 啟用起手時按進入戰鬥時間安排：奪取／毒盛最早 5 秒、攻其不備／百雷銃最早 6 秒。開場只在隊伍增傷可用、有資源空間且自身狀態不將到期時短等，不因等不到增傷而卡住。復活後不重跑開場秒數。
- 生殺予奪插在可用的安全窗口，強化忍術等自身增傷確認後釋放；若必須保護到期效果不無限等待。單體冰遁升級與群體火遁升級按技能等級、原生變化與設定取得。
- 天地人不搶仍待消耗的生殺予奪；三段按客戶端確實變換的技能列送出，再依狀態接命水與天理人道。保持 120 與 60 秒設定獨立。
- 充能將滿時仍優先於普通填充技消耗，但不以避免充能溢出為由打散已開始的爆發。

已測的是離線邊界及回歸路徑。延遲、首領轉場與實際起手在國際服待驗收。
