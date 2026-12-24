# AE 1.4.2 × Xaiver 0.1.362 的 BMR 控制核對

來源：
- AE Official main `7a3d83ca`（版本提交 `6c1342dd` 1.4.2），[IntegrationsModule](https://github.com/AEAssistDev/AEAssist/blob/7a3d83ca/src/AEAssist4/Modules/Integrations/IntegrationsModule.cs)、[CombatRoutineSettings](https://github.com/AEAssistDev/AEAssist/blob/7a3d83ca/src/AEAssist4/Config/CombatRoutineSettings.cs)、[BossModRebornIpc](https://github.com/AEAssistDev/AEAssist/blob/7a3d83ca/src/AEAssist4/Modules/CombatRoutine/Scheduling/BossModRebornIpc.cs)。從先前 12/23 `c46d676` 到此次已讀最新 main，BossModRebornIpc.cs 沒有額外提交；不能把 AE 新版所有自動化功能當作 BMR 新 IPC。
- BMR 7.5.8.35 隔離相容分支 `0d2cb611765f789649e246d0fcad733c507b1f6b` 實際 provider `BossMod/Integrations/IPCProvider.Hints.cs`、`IPCProvider.Movement.cs`、`IPCProvider.Timeline.cs`；Xaiver 基底 `42ac92891de6918a60d09984e593bfd08e56093e`。

| AE 公開控制或狀態 | Xaiver 既有 | 這次候選 |
|---|---|---|
| 整體即時聯動，危險限制、停手 | 已有 BMR `Hints.GetExternalActionBlockReason` 公開回覆及既有動作防護；分開獨立身位/原生移動控制 | 不以單一總開關一次切換所有安全、移動與原生設定 |
| BMR 預設驅動身位與自動位移 | 獨立身位、原生選擇模式、預設名稱和原生控制入口，已有 ownership 清除與回讀 | 不預設啟用，不改原生移動模式、暫時預設策略 |
| 團傷/死刑提前秒數 | 四坦 opt-in，實際 native AID/受擊者 + BMR 確認團傷；固定 5/3.5 秒 | 新增副本機制頁兩個實際控制，保持原始預設及最小 0.6 秒；團傷適用確認 BMR 及符合原生幾何的事件；本人死刑仍只讀原生已辨識受擊者，不改成 BMR 猜測；戰鬥中不可調 |
| 防擊退提前量 | 已有公開 `Timeline.NextKnockbackIn` 顯示、專用時間軸技能 | 不新增未接原生角色技能/事件確認的通用自動防擊退；不提供無作用滑桿 |
| 手動位移檢查及每技能豁免 | Xaiver 已有原生動作限制；提供獨立的實際身位路線、BossMod安全性 | BMR 公開 `IsDashSafe(Vector3,Vector3)`、`IsFixedDashSafe(float,bool)`、`IsBackdashSafe(Vector3,float)` 皆存在。但尚須每技能精確位移形態/距離/落點、目標、既有手動權限與可用性證據。這輪不新增手動技能攔截/新 hook，也不提供跳過安全規則的空控制 |
| 即時狀態（移動/暫緩讀條、斷條、凝視、讀條上限、驅散） | 大部分已有時間軸、特殊機制、位置安全、移動目標與 BMR 原生視窗 | 新增唯讀摘要，直接讀公開 `Movement.IsMoving`、`Hints.ForceCancelCastMechanic`、`Hints.ForceCancelCastMechanicAI`、`Hints.MaxCastTime`、`Hints.ForbiddenDirectionsCount`、`Hints.ShouldCleansePlayers`；只在 active module 穩定、名稱相符時展示有效狀態。IPC缺失/異常不轉為 false，也不以驅散 mask 判定隊伍成員身分，絕不從摘要新增送招或中斷 |
| AE 可向外提供 AutorotationActive、GetDesiredPositional、TriggerNoCasting 等自身 IPC | Xaiver 與 BMR 既有協作使用公開管道與 Xaiver 所有權控制 | 這是 AE 自己的 IPC，並非 BMR 提供；不冒名實作 AE namespace |
| 其他預測 | Xaiver 七類倒數、模組名稱、敵方讀條及原生副本功能，BMR .35 現有公開介面 | AE 讀的 `Hints.NextTankbusterDamagePlayers`、`Hints.ForbiddenDirectionsNextActivation`、`Hints.NextKnockbackIn` 不見於已核對 .35 provider 的註冊；已有 `Timeline.NextKnockbackIn` 可安全顯示，不能把不存在的端點當保證 |

特別注意：這是可讀與原先合法減傷窗口的 UI/規則增益，不是 AE 控制全部搬運。並未讀寫 BossModReborn 的底層記憶體、改版本、擴大現有自動動作、提高任何既有窗口上限或新建手動攔截。尚待實際遊戲畫面與原生 IPC 生效驗收。

離線驗證：C# 58 PASS、Python 564/564、Dalamud API15 完整 Release 零警告／零錯誤；未發布、未進遊戲。
