# AE 1.7 × 原版 BMR .39 × Xaiver Rotation .421：公開 IPC 稽核

只研究相容性，未上架、未安裝、未進遊戲。沒有新增硬依賴，沒有更改玩家/BMR 設定、動作鎖、移動、讀條或手動操作。

## 固定版本與實際差異

- AE 1.7.0 20c775dd73c4c98fb07f0ee67e647e7a7597aa19：[BossModRebornIpc](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Scheduling/BossModRebornIpc.cs)、[IncomingDamageMitigation](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Scheduling/IncomingDamageMitigation.cs)、[CombatScheduler](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Scheduling/CombatScheduler.cs)、[CombatRoutineService](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Scheduling/CombatRoutineService.cs)。
- 原版 BMR [7.5.8.39 正式 release](https://github.com/FFXIV-CombatReborn/BossmodReborn/releases/tag/7.5.8.39)，2026-12-26 10:13:48 UTC；tag 2851935a97a0774b7a75a91376ec883aa4c65d36。正式 [provider L28–63](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/7.5.8.39/BossMod/Integrations/IPCProvider.cs#L28-L63) 使用 BossMod.*。
- 原版 BMR main [e651fade0350daa82fdae5462e2b706cce8fa669](https://github.com/FFXIV-CombatReborn/BossmodReborn/commit/e651fade0350daa82fdae5462e2b706cce8fa669)，[#1446 Updated BMR IPC](https://github.com/FFXIV-CombatReborn/BossmodReborn/pull/1446) 已合併但未包含在正式 .39。[新版 provider](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/e651fade0350daa82fdae5462e2b706cce8fa669/BossMod/Integrations/IPCProvider.cs) L11,79,127–135 使用 BossModReborn.*、ApiVersion (1,0)。
- Xaiver B.M.R .3900：[source 3d0f3531f9f89eb1348ccedd02668675c9efa63c](https://github.com/Xeagate/BossmodReborn/tree/3d0f3531f9f89eb1348ccedd02668675c9efa63c)，[provider L15–40](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Integrations/IPCProvider.cs#L15-L40) 使用獨立識別、actor/action/target 精確 external action block。
- Rotation .421 main 52f955ff16a1a5af8b5f0169685f82a42592203c，tree 92501263656e9f0812ddfaf916d9c2b1dbb43e3c。本地 base 77deb7e8d8476fc61321c3fc3fe6e9620f2c119b 同 tree。以下 .421 行號均指未修改基底。

| 主題 | AE 1.7 與 Xaiver .421 差異 | 判定 |
|---|---|---|
| IPC 前綴 | AE IPC L77–83,209–215,1041,1326 新前綴優先、舊前綴備援、插件事件失效。XaiverBossModPositionBridge L1129–1261 原版或 fork 身分唯一；原版只 BossMod.*。 | 正式 .39/.3900 均已相容，#1446 正式化後才會影響新版路由。本候選只擴充熱病唯讀，**不宣稱完整 V2 支援**。 |
| 團傷、死刑 | AE IPC L445–508 合併 Timeline、typed/general，Shared 亦進團傷，另讀專用 mask/反射 fallback。[正式 .39 Hints L9–62](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/7.5.8.39/BossMod/Integrations/IPCProvider.Hints.cs#L9-L62) 的 mask 只對第一筆；typed timer 搜尋所有資料。Xaiver bridge L385–432 與 XaiverEncounterTiming L17–62 雙樣本、bit0、typed timer 交叉匹配。 | 不抄反射，不把 shared 或 later buster timer 配錯人。[新版 main Hints L75–91](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/e651fade0350daa82fdae5462e2b706cce8fa669/BossMod/Integrations/IPCProvider.Hints.cs#L75-L91) 增原子 GetPredictedDamage list（Type/時間/玩家 IDs），待正式 API、序列化驗證。 |
| 新出招限制 | AE IPC L259–283 讀熱病/凍結、讀條窗口及中止；Service L1569–1629 接 scheduler，L2253–2265 實際取消後 hold。Xaiver Plugin L395–397 native status 先，L406–463 exact BMR gate 後；fork 有 exact gate，stock 無，因此 stock 預告熱病且 native 狀態尚無時原本不阻擋。 | 先只利用 stock 公開訊號在既有新提交入口 veto，不取消已開始手動讀條。 |
| 特殊模式 | AE IPC L38–41、99–105、259–283 對熱病提前1秒及凍結停招；BMR [AIHints L87–92](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/7.5.8.39/BossMod/Encounters/AIHints.cs#L87-L92) 定義 Pyretic 禁行動/移動/詠唱、NoMovement 只禁移動、Freezing 要求移動。 | 僅 Pyretic=1 0–1秒。凍結並不代表所有合法技能都不許使用，不一概停技。負時間不猜持續效力（舊 API 無結束時間），native 既有規則不變。 |
| 刷新 | AE IPC L31、448–465 Timeline 50ms 衰減、即時 hints 每幀；.421 proactive 直接讀，active 前後檢查，UI L93–120 有 territory/module name 检查。 | 新讀取不快取，固定 provider、active、module name/type、local actor/territory/duty；雙樣本且整次50ms內。Name/type 不是唯一 instance ID，不推定特定機制。 |
| 互搶 | AE IPC L697–758 active loop 用 owner temporary config 暫時關 stock SmartTargeting/PreventMovingWhileCasting，停時清除。Xaiver 只有既有獨立移動限制/租約，未作同名變更。[正式 .39 Hints L117–130](https://github.com/FFXIV-CombatReborn/BossmodReborn/blob/7.5.8.39/BossMod/Integrations/IPCProvider.Hints.cs#L117-L130) 有 non-manual action queue busy。 | 不自動改有效設定。可另外唯讀診斷 preset/queue contention；若明確授權才做具名 lease、原值回讀及確認清除。不擅自啟用/關閉 BMR AI。 |
| 減傷去重 | AE IncomingDamageMitigation L18–33,315–364,742–824 按 cast/marker/phase ownership、impact 匹配；scheduler L2151–2254 檢查合法 oGCD、ready。XaiverTankDefensePolicy L43–88 已有 native/BMR self-buster receipt，TankDefenseWeave L125–200 保留已知 native。團傷 L218 全域 BMR latch 仍可能抑制另一真 native；PartyMitigationWeave L153–164 更早 BMR-only 可取代 native。 | 轉交減傷範圍另測 stale BMR 與不同真 activation，不能取消所有去重。本輪不動減傷選擇。 |
| 延遲 | AE IncomingDamageMitigation L742 deadline650ms、L840–853 per-action helper 實際只查到單測呼叫，不能宣稱已全職接入。.421 native窗口≥.6s；XaiverBmrAnimationLockDelegation 既有一次性明確點選、安全與衝突保護/清理。 | 不導入 hook 或覆蓋 queue、冷卻；沒有真實應用延遲證據不調參。 |

## 小範圍候選

既有 native status 及 exact fork gate 優先；對原版 BMR、真實正常 PvE duty / local actor / combat、既有 Action row（非PvP、玩家技能、category 2/3/4），只增加新提交暫緩，不取消正在進行的任何讀條。

原版舊/新版前綴互斥且完整能力確認；V2 必須精確 (1,0) handshake。兩套或兩前綴同時存在、不完整、exact external action gate 存在、任何未知/越界/異常均不增加阻擋。公開 active/module name/type/SpecialModeType/In；兩次同 mode Pyretic、時間有限 0–1秒、差≤50ms；前後相同來源及 actor/territory/duty，整次≤50ms。沒有跨幀快取。不發任何 BMR 命令或自動技能，不改使用者設定。無 BMR 時原始 native fallback 照常。

此候選只是 source-pinned 離線測試，未在遊戲驗證，未發布，並非完整新版 IPC 支援。正式 .421 和 .3900 維持不動。

## 基底更新至正式 .427（2026-12-28）
重新核對正式 .427 tree 65dc74a39a3cc7ed3f3bf152e6ce4d5b27464b68（local 0694c772947d4c3b02d99eac89654903863fbf2d）：新增診斷與原生攻擊範圍、安全回復仍不包含原版 BMR 的預告熱病。此候選僅在既有 native statuses/精確 BMR veto 之後且 reason=0 嘗試原版公開唯讀訊號；確認時以既有 typed BossModNoAttack 匿名原因回報，不混用本地拒絕或暴露 actor/status。保留 .427 原有資料、出招次序、玩家手動選敵、走位、已提交/讀條、兩套 provider 互斥、其他所有模式及 phase hold。本次不宣稱 freeze/no-movement/TCJ 保護、不宣稱完整現代 IPC 路徑，也未實機驗證。
