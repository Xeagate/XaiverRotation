# AE 1.7 新主線的全職提交退避稽核與三個精確可回復試點

基底為正式 Cyber Rotation .428 local 8391735cfee2ad17f9234986cd8e6e8dfe0d0523，tree abb4be6fcc06d57361413c9ddd623f51883ac5e1。AE 正式版仍1.7.0，此處研究未發行主線 [1be85d16...94ad2894](https://github.com/AEAssistDev/AEAssist/compare/1be85d16947ab9917c61ff03f1fb914ce8e9800d...94ad2894ee9edd553b4981aa8ac7b5658ba001b3) 共6 commits；不複製上游程式、不加外部插件硬依賴、不宣稱實戰修正。

## 6 commits 增量矩陣
- [383be716](https://github.com/AEAssistDev/AEAssist/commit/383be716bd8212e95f148c82a2f54fcbbeb8bf65)：共用 `ActionReadyQuery.IsGcdRetryDeferred` 只針對 hostile GCD exact target，加入 TryReadyResolved/all job policies、TankDungeonEnmity 個別候選與 MCH/GCD forecast frame 透傳；另外四職自身圓形和近戰減傷预報。重點見下。
- [3c550211](https://github.com/AEAssistDev/AEAssist/commit/3c550211d1a34187127679dde7bcc54fbd18f45b)：FrameworkRaiseDecision 使用 FrameQuery.HasStatus 避免永久 3380 remaining=0 漏判；本專案 .428 無 PvE 自動復活 sender（HealerAutoRotation 無 Raise/Resurrection/Ascend/Egeiro），故不宣稱對等或新復活。AE 有分開 raw/synced level，XR 主要已以實際 actor.Level 和 native readiness，不能複製預設100。Loom 屬限定職；高優先機制小怪轉火仍須使用者授權/精確 native 來源，不繞開手動鎖、仇恨及範圍。
- [ebf5eba4](https://github.com/AEAssistDev/AEAssist/commit/ebf5eba4ac54cefcdc9eaf4e75131b4125cc8319)：AE 各腳本判定 EncounterActor.IsLocalPlayer、擊退位移 guard、多面 parry、幾何與地板。XR 原生 `Plugin.cs:425–433` 僅讀本地 actor StatusList；現 BMR 以及部份原生精確事件處理的來源不變，本輪不加位移/腳本，不宣稱所有副本已涵蓋。
- [8ed9788e](https://github.com/AEAssistDev/AEAssist/commit/8ed9788ebad4464739475a7f725fdb8711883fe5)：JSON null/讀寫保護、回滾、cache invalidation、EnemyAoeRecorder retry；XR 是不同設定/online-cache 架構，不複製 AE 內容包/允許狀態，也不擅自修改實際紀錄。
- [d30d84a5](https://github.com/AEAssistDev/AEAssist/commit/d30d84a575da3d3d076cdd9cbd030ce8fb69ad35)：窄窗高縮放設定行、HUD reset overlays；屬 .429 介面另案，不混入本候選。
- [94ad2894](https://github.com/AEAssistDev/AEAssist/commit/94ad2894ee9edd553b4981aa8ac7b5658ba001b3)：13 GC 測試類隔離、Windows 暫存刪除 retry，沒有 runtime gameplay 變動。

## 確切的 .428 提交拒絕差距
正式 `XaiverActionRejectionBackoff.cs:7-17` 是 exact row/target 的 500ms ledger。Tank `TankAutoRotation.cs:1038-1058`、Melee `MeleeAutoRotation.cs:2706-2715` 只在 IsAbility 分支讓出候選；兩個 actual UseAction false sender（1091-1101、2745-2755）仍會紀錄所有真拒絕並在最終 gate 以 exact pair 拒絕。若高速掃描仍讀到 native status0 而 GCD 優先候選沒變，較高候選一直被重選、到期重試再次 false，可掩蓋已合法的較低候選。這是離線可重現的候選/最終拒絕差異，非對文文絕本實際停手原因的判定。沒有將任何 native 失敗全局冷卻或解除原有 sender。

這次只在三個經確認的非必要 GCD 選擇點讓出：
1. WAR：已啟用且原生就緒單體 **Fell Cleave3549 LV54**，已觀察並確定無免費 Inner Release、無 Inner Chaos 1897、gauge≥50；既有 combo fallback 必須合法，保守最多 +20、不能超過100。不影響 Inner Beast/Inner Chaos/AoE/免費爆發。
2. DRK：已啟用且原生就緒**Bloodspiller7392 Lv62**，非免費/Low 或 Enhanced Delirium、gauge≥50，已有原本 combo 合法；以既有 bloodOnNext 與保守 Souleater 30（+20/+10）、其餘 10 兩者較大保護 headroom。不因候選降優先破壞 Scarlet Delirium 變招或接受未知替代。
3. RPR：原本 optional soul builder **Soul Slice24380 Lv60**、單體近身且Soul≤50，無 Shroud、Soul/Reaver/Executioner、等待 Executioner、pending Perfectio/Occulta，且原先的普通 combo 已合法；保守 +10。只使用既有 chooser fallback，不啟用新招。

每列武技於 [XIVAPI pinned Action sheet](https://v2.xivapi.com/api/sheet/Action?rows=3549,7392,24380,31,37,42,45,3617,3623,3632,24373,24374,24375&fields=Name,ClassJobLevel,ActionCategory,CastType,EffectRange,IsPlayerAction,IsRoleAction,IsPvP,AffectsPosition,CanTargetHostile,CanTargetSelf,CanTargetParty,CanTargetAlliance,CanTargetAlly,TargetArea&version=a6763f1ad063eb10) 版本 a6763f1ad063eb10/schema e773c41a90aed788cf4c1c48469fa85618ef01fb 核對 ActionCategory3/CastType1/EffectRange0、僅 hostile、玩家技能、非移動、非PvP、非role、非Area。完整13列必要欄位保存在 `reference/OPTIONAL_HOSTILE_GCD_RETRY_ACTION_EVIDENCE.json`。
BMR .3900 pinned 3d0f3531f9f89eb1348ccedd02668675c9efa63c 定義 [WAR](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Automation/Actions/Definitions/Tanks/WAR.cs#L25), [DRK](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Automation/Actions/Definitions/Tanks/DRK.cs#L27), [RPR](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Automation/Actions/Definitions/Melee/RPR.cs#L22) 也明確3y單體敵方目標。不是假設所有職業GCD皆可跳過。

原生 500ms 真拒絕收據、確切同一 action/actual resolved target，以及確切合法的替代 combo row、同一 alive 可傷敵人、技能目前等級/身份/形態、資源 headroom、範圍與真正 native status0 都必須成立；若替代也在拒絕期間，不讓出。未改任何最終 sender、冷卻、序列回執、走位、手動施放、選敵、減傷、時間軸、爆發藥，也不取消正在讀條。PLD/GNB/其餘 melee 的承諾 combo 與所有通用 GCD 保留舊選擇；其餘職業需再逐一查。

## 其餘已見機制，不列入此補丁
- **BRD/DNC**：RangedAutoRotation 97–102 每幀重建候選，191–199 原生失敗無 general ledger。BRD RangedLivePreview 137–140、191、227–252、655–685 建 native-ready set；BRD Rotation 35–67 直至 SingleProc/SingleFiller。若 Refulgent Arrow 原生仍回 ready 但提交 false，就一直優先 Refulgent 而合法 Burst Shot 被遮蔽。可另外於 exact optional proc 配套，避免 DNC dance steps/technical start、原生 proc 狀態與 preview/teaching 互污染；不要給所有GCD盲目跳過。
- **Caster**：CasterAutoRotation 1028–1034 只 BLM 兩種 Polyglot/紅魔 Engagement 特例（Ready 1151–1170）。一般 Fire IV/DoT/召喚變招等會再選；需分離真正可讓出的 optional 非必要技和火冰/SMN召喚/紅魔連續魔承諾。
- **Healer**：HealerAutoRotation 515–523 本地 false 無一般 ledger，42x–43x 有傷害分支的現成選擇；限傷害非急救，不延遲真復活/治療/Esuna/Eukrasia 承諾。未改。
- **MCH**：MachinistAutoRotation 1190–1197 有低等 Heat Blast 特例；1600–1631 actual common sender/Ready 無普遍退避，不同技能部分會本幀再嘗試，不能假稱每次一定卡死。需保留 Wildfire 6發、電量/熱量、Overheat 承諾及管冷卻。未改。
- **自中心幾何**：XR Bow Shock16159/Salted Earth3639 已有真 self5y+hitbox/1 hit 規則（XaiverOffensiveAoePolicy 68,75,227–246）；Double Down25760、Primal Wrath36924與 MNK self-target-only Elixir Field3545/Elixir Burst36948/Flint Strike25882/Rising Phoenix25768 的精確 footprint 仍缺。BMR 同版本上述技能 Range0/self5y；不能把 hostile range3 的 Tornado Kick3543/Phantom Rush25769 混入此類。XR 的近身/外圍條件與 AE 長臂猿不同，未具實戰可證重現，不在本輪擴張。
- **SAM/RPR自身減傷預告**：AE MeleeMitigationQuery 直接 cast/同一cast替換與 minLead 次一事件；XR 此二職並沒有同樣具名自動心眼及神秘紋本地呼叫，只有標準團減/既有時間軸，因此不宣稱修好對應預告，不將猜測敵方下一擊送招。
- **AE移動/鎖定選敵**：非本輪，自動追怪/特定機制換目標和既有手動鎖不得鬆綁。

## 離線驗證範圍
`NativeOrdinaryHostileRange.SmokeTests` 連結實際原生 helper，原本74 actions/11職 range probe 與三選擇點的新 exact receipt/native metadata/ready/合法替代 tests。WAR/DRK 使用原本 actual XaiverTankRotation.Evaluate 驗證高優先→同一 exact false receipt→現成 combo→500ms後再可被選（測試時鐘不代表實際GCD冷卻），RPR fixture 直接重現原 chooser 選擇、distribution檢查原實作接線。包含其他目標、缺失目標即使已有舊receipt、原生範圍/狀態失敗、兩個候選同時被拒、同步/身份/資源上限與讀條安全隔離。實際 UseAction false 由 fixture 人工傳入，沒有真實 Dalamud 遊戲送招。
