# 絕巴哈・暗黑騎士 ST 王技能同步減傷（候選 V1）

此例是有條件的實戰讀條安排，而不是玩家施放時間的機械重播。固定王技能依現有原生觀察器識別；每個專用動作綁定階段、王技能 ID、輪次與受擊類型。因此相同讀條在快慢不同的團隊仍可辨認。本人死刑僅在原生讀條明確指向本人才嘗試至黑之夜；其他坦受擊不使用個人減傷。P3 十億火光、P5 Morn Afah 另行安排團減。P4 第二次凶鳥尖喙僅在確實指向本人時嘗試行屍走肉，採用 #3 P4 分工而非另外兩場 P5 分工。

- 參考：FF Logs JP 7.5 區域 59 / boss 1073 / DRK rDPS 2026-12-27 當日前三。第 3 名 12/14 完整場為主；部分本人死刑的至黑之夜是根據實際王事件、以「本人受擊才用」新增的條件式候選，不冒稱三場原施放。
- 參考報告：FYy81dKDf6G2BqWA fight 7、hYdX9vqWNTmA3xw8 fight 13、jCgvY7ka9xLDdHtm fight 38。
- 不從 FF Logs 時間戳推算轉場。P4/P5 未完整觀察、讀條取消/重複、換坦、目標不明、冷卻或 MP 不足、同步等級不符均不強制補放。
- 第一段行屍走肉（P1 → P2 首爪前）、盟友至黑之夜、未能驗證原生受擊的其他減傷、LB 和第二套 P5 無敵分工仍用原觀察軸的手動提示。
- 生效需新候選插件支援此格式；現有 0.1.384 不支援。匯入後預備時需明確勾選允許本場時間軸佇列技能，依現有循環和原生合法施放窗口執行；未勾只提示。保持原有 15% 緊急無敵獨立。
- 這不是已完成實機驗收的全自動副本攻略。Windows CI 及實戰驗收需另行確認。

## V2 P5 第三次死亡輪迴替代分工

另檔 `observed-st-mitigation-p5-v2.json` 保留原 V1；P4 第二次凶鳥尖喙改為本人至黑之夜，**需要玩家另外協調預留鐵壁／暗影牆等減傷，不以 TBN 單獨保證存活**。P5 第三次死亡輪迴以實際黃金巴哈 9962、4 秒讀條、受擊明確本人、連續觀察第三輪且完整八人隊伍其他成員都離開至少 4.5y 的目前站位為條件，不代替挑釁、移動或隊伍分工。其他 Akh Morn（第1/4次共享、第2次MT單吃）保持手動。P5 Morn Afah 奇數暗黑布道／偶數雪仇，參照第3名實際奇偶安排；第五個是條件式預案，仍須原生冷卻與其他減傷查驗，未保證每次可用。P4/P5 同份檔只能排一次行屍走肉。903.121 是第1名實際用技的全場參考秒數，只供顯示、不是執行錨點。

- 來源：BossmodReborn UCOBEnums.cs blob c85fd69eddda3f3f61e85afa9da83e78130e3329（9962 4s/4y，9963後續擊）；P5AhkMorn.cs blob dc827ce6c0937cb3e422916fd2984f7da9008a41（共享）；UCOBStates.cs blob b9f9dcea144b7119f5c2286907e961120cab2b78（四輪3/4/5/6擊）。玩家需確認團練分工。舊 V1 不會被改寫。

## .389 local candidate — optional observed-event assignments, not an automatic preset

Existing V1 (P4 invulnerability) and P5 V2 (third solo Akh Morn) are unchanged.
The editor can explicitly replace one previously unconfigured native event with
`SharedTank` (P5 Akh Morn first/fourth only; self TBN/Rampart/Shadow Wall)
or `CoTank` (TBN on the actual other-tank cast recipient, supported single
tankbuster casts or first/fourth P5 Akh Morn). One assignment per phase/cast/ordinal.
Check your group's mitigation division first. ReferenceSeconds never grants
execution authority.

Verified native source (Xaiver B.M.R 7.5.8.3900 source commit
[3d0f3531](https://github.com/Xeagate/BossmodReborn/tree/3d0f3531f9f89eb1348ccedd02668675c9efa63c)):
- [P5AhkMorn.cs](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UCOB/P5AhkMorn.cs)
  blob 1033e5082884dacbe786c0b4c93f6f66273715b9: CastSharedTankbuster radius 4y.
- [UCOBEnums.cs](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBEnums.cs)
  blob c85fd69eddda3f3f61e85afa9da83e78130e3329: 9962 is 4s first cast, 9963
  later no-cast hits; 9909 Bahamut's Claw has no cast.
- [UCOBStates.cs](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBStates.cs)
  blob 9f42d3a60d7e47d8c36cc34192e23e9f39131f4a: Nael may only become targetable
  in the same frame as the first Claw hit. The first Claw remains manual;
  no speculative time-offset or retargeting is added.

The 4y center is the actual native cast target, not the selected target or
enmity position. Eight unique alive party actors and exactly two tanks must
be observed; both tanks must be within 3.5y of the center, all others beyond
4.5y. Positions are re-read at the execution boundary and still cannot
predict movement after dispatch. CoTank requires actual other tank, range /
line of sight, 3000 MP, unlock, cooldown, legal weave window and no
already-covered target; never changes the selected target, never targets
a non-party player, and cannot reserve personal/group fallback. Live combat
has not yet been verified.

## V3 additive example / .390 candidate

`observed-st-mitigation-p5-v3.json` retains all 20 V2 assignments, including
third Akh Morn Living Dead, and adds conditional fourth Flatten TBN and first /
fourth shared Akh Morn Rampart. A live native cast is mandatory; the added
reference seconds are advisory. 582.697 is the #3 FF Logs last Flatten cast
start; 844.063 and 986.906 are #3 Rampart action timestamps, not cast times.
All three logs show Rampart windows around their first and fourth P5 shared
busters (rank #1 809.675/949.827, #2 858.225/1003.842, #3 844.063/986.906).
The source BMR states contain four Flatten, four Gigaflare and P5's five Morn
Afah/four Akh Morn casts. V3 does not auto-assign first/fourth Gigaflare or the
unverified first Claw. Actual shared geometry and native cooldown/coverage still
gate Rampart. V2 remains an independent compatible alternative. Other-tank TBN
can be separately selected with the .389 editor, but the V3 preset does not
replace V2's self-only TBN choices or assume all teams use the same tank swaps.

Source-proven synchronization fix: `UCOBStates.cs` blob 9f42d3a... at lines
537–802 describes the six P3 trio cast/untargetable cycles. Earlier trackers
incorrectly invalidated all later P3 native ordinals on every not-targetable
sample. Now a complete 4s native known trio and continuous same bound boss
observation allows its untargetable/no-cast interval. A missing actor, sample
loss, different instance, cancelled trio or unknown hidden cast remains
unverified. Neither a nominal FF Logs timestamp nor an absent actor can grant
execution. The PALADIN V4 scoped defense uses the same verified interval.

## V3 original chart layout (candidate, native execution unchanged)

`observed-st-mitigation-p5-v3-full-layout.json` combines the existing 14
anchor / 68 source-action PTL chart from the original V1 half-automatic
timeline with the verified V3 23 native mitigation assignments. The chart
keeps original GUIDs, offsets, action IDs and ordering; five existing phase
starts are tagged for navigation. All source actions (including V1's seven
queue candidates) are marked source reference only, not live replay. This
prevents overlapping or contradicted mitigation assignments, particularly
P4 versus P5 Living Dead. Reference-only PTL layout validation rejects even
disabled live/ambiguous action types; no chart segments enter live playback.
Use the original `區間編輯器` and `絕對錨點校準` for chart and anchors,
expand `原生王技能／減傷安排（實戰設定）` in the same interval page to edit
native phase/cast/ordinal/recipient settings. Legacy assignment-only V3 still
uses its established native event table. The old file is not overwritten.

Only native observed events can create the real 23 candidate assignments,
subject to the existing consent, actor/phase/target/ordinal/geometry/resource/
cooldown/weave checks, cancellation and wipe handling. Graph seconds do not
predict execution. An ACT output string is not a supported authority.

### 原版圖表實際讀條校準（唯讀）
完整 V3 的「絕對錨點校準」及同頁區間編輯器顯示「本場王讀條校準」；原錨點清單同時顯示本場來源相符的讀條開始。原檔仍保持 14 個錨點／68 個歷史行為組與 23 條獨立原生減傷。只有以下八個原 V1 GUID 與技能 ID 都符合時可對照，來源為原 V1 的 Faye Stormborn FF Logs [報告 jCgvY7ka9xLDdHtm 場次 38](https://www.fflogs.com/reports/jCgvY7ka9xLDdHtm#fight=38) 及 V3 的 BMR/FF Logs 逐階段核對：

| 階段 | 原讀條 ID | 明確原輪次 | 原戰報參考（秒） |
|---|---:|---|---|
| P1 | 9897 | 1、3 | 19.638、100.778 |
| P3 | 9942 | 2、3 | 445.851、509.388 |
| P3 | 9941 | 4（最後一次） | 582.697 |
| P5 | 9964 | 1、2、3 | 838.258、893.298、926.589 |

讀條對照使用原生觀察器已核對的 phase、綁定王實體、技能 ID、輪次、Action 類型、讀條時長及實際目標。顯示的開始時刻由本機原生讀條進度回推，並非網路封包毫秒保證。過期、來源不符、輪次缺失、受擊變更、提前中斷時不作可信校準；已保留的舊讀條開始紀錄不是命中或傷害證據。團滅、停用或重新載入清除本場資料。四個原本「本階段首筆施放」Phase 標記仍是來源參考，不改為王讀條；另獨立顯示觀察到的實際階段，不用它計算這四個錨點的差值。開戰與結束也不假裝是王技能。

圖表的差值與時間均只讀，不修改任何草稿、68 筆提示、原錨點秒數或已驗證的 23 條原生技能安排；無需相同戰報時間或 ACT 文字提示，不增加佇列及實戰授權。其他職業、未核對的讀條與瞬發效果不因這份圖表獲得執行能力。

### V3 P5 第2次單吃（獨立團隊分工）
`observed-st-mitigation-p5-v3-full-layout-second-solo.json` 只把原版23列中的本人行屍走肉調整成 P5 #9962 第2次，移除原第3次的903.121參考秒數；保留原圖表、68行為組、8個真讀條校準與其餘22列。原 V3 第3次檔不變。依原生 4s/4y、同一黃金巴哈實例、已完整連續觀察第2次、明確受擊本人、完整八人兩坦且其他七人皆>4.5y、技能/冷卻/施放窗口驗證。其他輪次及不符條件不施放；同一軸一次行屍走肉。此為明確團隊交換分工，不推定玩家一定是第2次受擊者，實戰須自行確認單吃或分攤。
