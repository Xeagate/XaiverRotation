# Cyber Rotation .431 — 一般副本減傷來源與 RSR 7.5.8.35 稽核

基底：local 422d103e7c52ce1fcf812de801165d70444f4c52，tree d8a1706dd1098aec55a8e65ce58dc6828b20da33；使用者表示其他副本實戰減傷較少，未給具體 AID/副本/時間點，因此不能判定這就是實戰根因。四坦既有個人/團減開關實機均已開（由主代理確認），本候選不修改使用者設定、不更動版本、不發布、不進遊戲。

## source-pinned RSR 差異

RSR 7.5.8.35 執行碼 local 0575b935d030c491e52787a44184588eedd20452；現行官方主線 [89130b8](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/commit/89130b830806171272387dfd44d6c25221d9ff85)。[精確比較](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/compare/0575b935d030c491e52787a44184588eedd20452...89130b830806171272387dfd44d6c25221d9ff85)：8 commits，翻譯/設定與清理，四坦/StateUpdater/實際防禦執行碼未變。最新 [Configs.CombatAndTarget.cs L588–633](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Configuration/Configs.CombatAndTarget.cs#L588-L633)：UseDefenseAbility/ST/AOE 預設true、BMR預報預設false；預設團傷5s+坦克死刑3s，敵數2，逐職 HP上限100%。

[StateUpdater.cs L165–267](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Updaters/StateUpdater.cs#L165-L267)：戰鬥中、對應允許、無特殊指標，實際敵人目標是本人且 DistanceToPlayer≤3，至少一隻已由自己攻擊（[ObjectHelper.CombatAndGeometry.cs L162–181](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Engine/Helpers/ObjectHelper.CombatAndGeometry.cs#L162-L181) 是 AttackedTargets 紀錄≥1s），近/最大範圍敵數比例>0.3、HP不超過設定且敵數達設定。這比 XR .431 `XaiverTankDefensePolicy.cs:141–142` 固定≥3且HP≤70% 的普通小怪防護提前。XR 只讀已在戰且指向自己的8y敵方，沒有可同樣證明由玩家自身攻擊命中的 ActionEffect 歷史；不得把 accepted submission 當作真正命中。這是配置/策略差異，不能自行擴大原有授權。獨立可調策略另案。

[DataCenter.Combat.cs L985–1027](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Engine/State/DataCenter.Combat.cs#L985-L1027) 以 AID 清單或 CastTarget==敵方目前 Target 判坦克讀條及另有VFX；不等於精確判定本人死刑，本案保留 known AID + exact self recipient。RSR [CustomRotation_Ability.cs L72–99、278–313](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Core/CustomRotation_Ability.cs#L278-L313) 優先緊急/打斷、團防後個人防、必要 native CanUse；團/個人可由 DutyRotation 設定先行。XR 保留現有時間軸優先、既有其它手動功能，不遷移 RSR 全自動無敵、隊友指定或未知VFX。

| 職業 | RSR 實際 PvE 攻略預設 | XR .431 對照 |
|---|---|---|
| PLD | [PLD_Reborn.cs:199–283](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Tank/Paladin/PLD_Reborn.cs#L199-L283)：團減 Divine Veil→Reprisal→Passage of Arms；個人 Bulwark→Oath（另有介入低HP策略）→Sentinel/Guardian→Rampart（互斥冷卻窗口）→Reprisal；無敵有效時不再疊。 | XR Sheltron/Holy Sheltron→Rampart→Bulwark→長減；獨立團減 Reprisal 先、Veil次，不加隊友介入或Passage引導。 |
| WAR | [WAR_Reborn.cs:234–309](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Tank/Warrior/WAR_Reborn.cs#L234-L309)：Raw Intuition/Bloodwhetting 在 SoloIntuition 或近敵>2，已生效短減時不堆，長減/Rampart互隔、Reprisal；團減Shake→Reprisal；[L163–199](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Tank/Warrior/WAR_Reborn.cs#L163-L199) 額外低HP短減、Thrill、Equilibrium。 | XR短→Rampart→長→Thrill（eHP末位）；團減 Reprisal→Shake，保留不吞既有本人減傷的護欄，Equilibrium 另HP門。 |
| DRK | [DRK_Reborn.cs:124–234](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Tank/DarkKnight/DRK_Reborn.cs#L124-L234)：本人Oblation→TBN→Dark Mind→長減/Rampart互隔→Reprisal。團減的部分支持隊友低HP TBN/Oblation，Missionary→Reprisal（避2分爆發），Oblation自身末位。 | XR TBN3000MP→Dark Mind→Rampart→長減，Missionary/Reprisal獨立。現不引進Oblation或隊友目標，不改Lv70 TBN保留MP。 |
| GNB | [GNB_Reborn.cs:101–217](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Rotations/Tank/Gunbreaker/GNB_Reborn.cs#L101-L217)：Camouflage→Heart按策略（預設死刑目標，亦可本人或低HP）→長減/Rampart互隔→Reprisal，避 Gnashing Fang起手，團減Heart of Light→Reprisal且避NoMercy。 | XR本人 Heart→Rampart→長→Camouflage；已承諾接續技優先，唯已核本人緊急死刑0.6–1.5s可讓位。團減 Reprisal→Heart of Light。 |
共同法術：RSR [StatusHelper.Tables.cs:408–432](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/89130b830806171272387dfd44d6c25221d9ff85/RotationSolver/Engine/Helpers/StatusHelper.Tables.cs#L408-L432) 同類有效狀態集合，個人長減和Rampart在冷卻窗互斥；XR 保留既有 ActiveStatuses、資源、quest、native ready、weave、5秒成功後等待、技能開關、真實受傷與範圍安全。不照抄較寬的未知目標條件。

## 實際確定的兩處來源遮蔽及最小修正

原 422d103 `XaiverTankDefenseWeave.cs:167–178` 已從 native 確認已知團傷，然而 L207–218 仍用 unbound BMR countdown在0.6–5s時的全域 consumed latch 阻擋此 native 事件。原 `TankAutoRotation.cs:284–286` 接受 native後會再讀BMR，任意時間窗便把BMR latch消耗，即使獨立。 `XaiverPartyMitigationWeave.cs:143–164` 選出 native 後可被更早 BMR-only 取代，再因其已消耗直接 return false；即使BMR候選尚未消耗，用 Feint/Addle 等只能針對真 caster 的技能不能處理無身分BMR，也可能遮蔽現成合法native。

本候選只修已經合法的現有團減選擇：
- 四坦普通 BMR-only 接受使用同一原始合法 countdown 估計的 impact（不是新 cast AID/身份）。未識別BMR預報的 sticky consumed latch 只限制 BMR；普通 native/native 仍用 exact AID/source/recipient/impact±1.5s 去重，已接受 BMR-only 則僅以實際 impact 區間保守阻止同一可能事件。先前接受 native 而晚出現時間匹配BMR，也保留 sticky latch。
- 真正 native cast 若與當框BMR預告同一窗口，只在成功接受後以該已選事件的 match flag 消耗BMR，不再事後任意重讀。Typed exact lease 的去重與 end+150ms隔離保持；已受保護的 typed receipt 不被新 unbound latch 將隔離擴大，同時仍拒絕同一 typed native再次送出。
- 非坦仍優先合法且更早的BMR-only；若其已消耗則不取代已證 native。若更早 BMR-only 沒有任何合法非敵方團減，恢復原已證 native（不造新敵方 target）。一旦實際提交 false 或 accepted，立刻返回原 sender，絕不在同一框試第二技。保留 native 同時間/PvE/隊伍範圍、有效狀態、冷卻資源、原生技別、教學、時間軸與手動引導全部 gate。
- 無 BMR、兩套 provider、來源斷掉、未知AID、未知施術者與 recipient 仍按原 gate；不變 native cast register、BMR IPC、死刑、無敵、個人HP/敵數、自動選敵或移動。不縮短五秒防堆疊。
- 若已消耗BMR與另一獨立native impact在同一1500ms區間，因無 identity仍保守去重，不聲稱可辨識所有同時事件。

## 測試界限
以原真實 source-linked native tank/party selector + 模擬 native action status/effect acceptance 跑全既有高難租約、一般副本確切機制、17非坦+4坦及新 stale/later/matching/native fallback fixtures，不嘗試私服或實際遊戲送技；原生接受不等於實戰命中。木人無真傷害或預告時本身不應成為自動減傷成功例。
