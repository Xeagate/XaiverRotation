# 原時間軸首輪唯讀校準｜M9S / EX75 / M11S

基準雲端 .416 整合候選 76a535c54a99acc32740fde3990381f9adfb7d34 tree b07a4436f821e568ae7dfc11beb455fdfc11bb23。依獨立六本高難原生稽核 XAIVER_416_HIGHEND_NATIVE_MATRIX_ZH_TW.md SHA256 5c38198da3c4ff8a8aeb73d10eb820ac5b1eb0b48b377256a921d6ba01a06c8b，數據 JSON SHA256 9f32de166cb4cf34d6613908a2b6a6206192b0de45c937fe78ca0f5c1959fdcc。此候選不修改已核對六本原參考圖、七絕、現有技能分類、普通 native registry、職業群減 typed route、原本 TimelinePlayback/Executor 授權。沒有操作遊戲、發布或修改正式主線。

## 僅三個正向來源事件

| 原編輯器來源列 | 遊戲資料 scope | 來源核對 |
|---|---|---|
| M9S p1_45956_1／sync-p1-0，來源偏移 6142ms | [Territory1321](https://v2.xivapi.com/api/sheet/TerritoryType/1321), [CFC1069](https://v2.xivapi.com/api/sheet/ContentFinderCondition/1069), OID 0x4ADF，AID [45956](https://v2.xivapi.com/api/sheet/Action/45956)，5s、自體60y圓形、AttackType5、Category4，非玩家/非PvP/非地面 | [AE 20c775dd source graph](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m9s.encounter.json) 第一p1 event/sync AID45956；[PR a2caabed state machine](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M09SVampFatale/M09SVampFataleStates.cs#L11-L37) 首筆主王 KillerVoice，5s，Raidwide。 |
| EX75 p1_50049_1／sync-p1-0，來源偏移 9887ms | [Territory1362](https://v2.xivapi.com/api/sheet/TerritoryType/1362), [CFC1116](https://v2.xivapi.com/api/sheet/ContentFinderCondition/1116), OID 0x4DC1，AID [50049](https://v2.xivapi.com/api/sheet/Action/50049)，5s、自體40y圓形、AttackType5、Category2 | [AE 20c775dd source graph](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/extreme/ex75.encounter.json) 第一p1 event/sync；[PR a2caabed phase1](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Extreme/Ex8Enuo/Ex8EnuoStates.cs#L33-L47) 首筆 Meteorain，另有第二次 Meteorain，不可當首輪；[Meteorain 讀條](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Extreme/Ex8Enuo/Ex8EnuoStates.cs#L88-L95)。 |
| M11S p1_46086_1（P1沒有同步列），來源偏移 5929ms | [Territory1325](https://v2.xivapi.com/api/sheet/TerritoryType/1325), [CFC1073](https://v2.xivapi.com/api/sheet/ContentFinderCondition/1073), OID 0x4AEC，AID [46086](https://v2.xivapi.com/api/sheet/Action/46086)，5s、自體60y圓形、AttackType3物理、Category3 | [AE原圖](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m11s.encounter.json) 第一p1 event，syncPoints不存在；[PR來源](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M11STheTyrant/M11STheTyrantStates.cs#L11-L22) 首筆 CrownOfArcadia，5s；[PR action](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M11STheTyrant/M11STheTyrantEnums.cs#L5-L25) 正確OID/自體圓形。 |

M10S 46520 未加入：來源數據確有 p1_46520_1@78158 及 sync；但[PR RedHot L29–71](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M10STheXtremes/M10STheXtremesStates.cs#L29-L71) 實際主王先 HotImpact46518（AE p1_46518_1@10058）、另有 CutbackBlazeCast及多段 helper 機制，最後才 DiversDareRed46520。它是P1較後的首筆同AID團傷，不是開場第一個主王讀條。不能靠歷史秒數、等到46520、或把第一個團傷當第一個王讀條；待另有正向前置/phase/輪次證據再設計，不改既有 generic 路徑。M10S原圖參考列完整保留。

AE 和 PR 來源均含 BMR 衍生資料，不是兩次獨立真實戰鬥。來源偏移只供對照；舊源名義 impact 仍參考，本候選不把 readbar 或進度回推成 ActionEffect/真實傷害或全隊受擊。

## 原編輯器同頁

開對應高難內建原軸 → 絕對錨點校準 →「預備唯讀首輪觀察」。八人非聯盟、實際 Territory/CFC/local actor、安全脫戰才能啟動本次被動 observer。沒有 Arm/開啟技能/改動時間軸，不需 BMR、ACT 或其他插件。只觀察約80ms native object table；沿用原 shape matcher 的 exact Action sheet 欄位，該三 spec 只在本觀察器持有，不加入送技 registry。

必須已觀察唯一合法原王脫戰、同一實例的實際本場進戰邊沿、主王第一筆讀條；若先有不同讀條、同時間多王/同AID異王、錯 actor/shape/target/類型/長度、異常或不連續取樣、取消/中斷、死亡、切區或讀條起點未看完整，一律不補。唯一已核對的原生 AID/5秒、非 interruptible、中心目標自體或未指定、原王 inCombat/可攻擊且未證實免疫；無需依固定秒數確認首輪，即使來源延後/提前亦以本場觀察為準。重複同刻同樣本忽略，不同證據衝突失效。正常讀條不再出現時只保留當場「已看到開始」；後續同 AID 不覆寫。團滅、結束、切區、死亡/過場或手動停止清除；觀察中斷不補。

同一原圖的事件列和既有同步列投影同一份首輪讀條證據（M11S無同步列，只投影原事件，不新增同步錨點），別的行／第二輪無證據。選取原圖即時顯示實際進度推回的讀條開始、首次與最後原生樣本、原王實例、目標及來源差值；進戰零點為客戶端取樣而非伺服器精確 timestamp，無本場效果訂閱/收包資料，因此**沒有實際 ActionEffect 確認、沒有全隊受擊確認、沒有新送技權**。範圍分類只是來源資料。原圖 marker runtimeSync=false、ReferenceOnly、CanArm=false 保持。沒有完整後段 phase/輪次、沒有動態預測下一段或實際實戰保證。

## 測試

Native editor fixture 包含三本各早/晚首輪延遲（400ms、25s；非 nominal 窗）、同刻重複與衝突、原生來源既有事件／同步列投影一致（M11S只原事件列）、另一來源/其他事件不借證據、duplicate row 拒絕、正常終止只保留開始、第二輪不覆寫、錯源/錯 scope/錯 actor/多王/漏取樣/錯形狀/非Action/錯 target/提前取消/錯首讀條/團滅等。原編輯器 save/reopen JSON相同且不能 arm。實機遊戲及真 packet 未測。
