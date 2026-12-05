# XaiverRotation 21 職業 PvP 離線循環驗證

## 可驗收範圍

使用 **職業循環求解器 → PvP 情境演練**，手動選擇職業與四種情境，不必進入 PvP。可手動演練、示範一步、示範到結束並重設。畫面會顯示模擬資源、GCD 等待時間、oGCD 插入數量、連段狀態，以及建議理由、技能類型與資源變化。保命、干擾、蓄資源及續招會依遊戲概念取捨；具體參數是離線教學數值，不是國際服的技能數值或最佳解。

| 類別 | 職業與專項連段 |
|---|---|
| 坦克 | PLD Imperator → Blade of Faith；WAR Primal Rend → Primal Ruination；DRK Salted Earth → Salt and Darkness；GNB Gnashing Fang → Savage Claw |
| 治療 | WHM Seraph Strike → Glare IV；SCH Biolysis → Deployment Tactics；AST Macrocosmos → Microcosmos；SGE Eukrasia → Eukrasian Dosis III |
| 近戰 | MNK Leaping Opo → Rising Raptor；DRG Geirskogul → Nastrond；NIN Three Mudra → Hyosho Ranryu；SAM Ogi Namikiri → Kaeshi: Namikiri；RPR Death Warrant → Communio；VPR Uncoiled Fury → Uncoiled Twinfang |
| 遠端物理 | BRD Apex Arrow → Blast Arrow；MCH Analysis → Drill；DNC Honing Dance → Honing Ovation |
| 遠端魔法 | BLM Wreath of Fire → Flare Star；SMN Crimson Cyclone → Crimson Strike；RDM Enchanted Riposte → Enchanted Zwerchhau；PCT Subtractive Palette → Comet in Black |

- GCD 不可重疊；單次 GCD 可示範兩次 oGCD。技能各自計算冷卻；開始連段消耗此職資源，填充技能取得資源並限制上限。接技需在有效的狀態窗口內，使用後移除窗口。示範避免在防禦中耗掉爆發、以填充卡住可用接技，或開啟無法完成的連段。
- 單獨的 PvP 狀態、技能模型及 UI 設定不會修改 PvE 輸入、技能資料、冷卻、設定或執行路徑。切換職業／情境或重設只清空該演練的紀錄。不接遊戲即時戰況、不操作角色、不送出指令。
- 不宣稱完整收錄實機按鍵動作、全部 PvP 技能、極限技、多人配合或針對各版本的精確數值。遊戲內安裝、國際服畫面和 PvP 木人均未納入離線驗收。

## 可重現回歸

`dotnet run --project tests/RotationEngine.SmokeTests` 先執行 21 職業專項案例（技能配對、時序類別、冷卻與資源門檻、連段前置／消耗、回充上限），再執行 21 × 4 = 84 個情境。每個情境以全新 session 執行兩遍，共 168 次，逐步檢查建議可用性、狀態轉移與資源／插入邊界，並比較全段輸入與輸出狀態。另驗證同一 GCD 的雙插入、獨立 session、目標防禦、連段逾期、承壓與回歸。原有 PvE、時間軸、外觀、更新格式與 Windows 相容性仍由原 CI 驗證。以 PR 上對應 Commit 的 CI 結果為準。

## 參照與來源

演練使用 Xaiver 自有的情境模型，不匯入、連結或散布其他插件。若日後引入受授權的第三方素材或程式，須先查核授權條件並保留必要聲明。
