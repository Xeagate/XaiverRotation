# .409 六近戰來源對照

Base 0.1.409.0 (`94a8d5fdb85526bacac93cc1baf9a65413a1dd2f`), RSR 7.5.8.35 (`0575b935d030c491e52787a44184588eedd20452`), AE 1.7.0 (`20c775dd73c4c98fb07f0ee67e647e7a7597aa19`), PR MasterPlayer public source (`a2caabed7895d911fe73189cfd238f0fac430faf`). Source review and offline fixtures only.

| 職業 | PR 實際來源 | 結論 |
|---|---|---|
| 武僧 | [MNK L253](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/MNK.cs#L253) | 等級同步 Raptor/Rockbreaker、獸查克拉、震腳與遠距查克拉。PR/AE的動態群攻門檻不取代既有3；RSR所列Lv60 Masterful Blitz任務真實，但現有普通GCD在震腳耗盡後仍可選，沒有證明新持續停擺。 |
| 龍騎 | [DRG L191–200](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/DRG.cs#L191-L200) | 低等級連段及龍槍形態、遠距備援、位置技能門檻；未識別新的可重現硬停。 |
| 忍者 | [NIN L195–224](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/NIN.cs#L195-L224) [L280](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/NIN.cs#L280) | 確認 .409 初始忍術只判開關/等級，可能從只學天之印的人進入未解鎖地/人之印的不可完成路線。補完整過程前置解鎖證據；Fuma fallback、原生當前步驟及技能開關維持。 |
| 武士 | [SAM L111–112](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/SAM.cs#L111-L112) | 低階單群攻、閃與居合、明鏡、遠程及原生變體保持，未見新硬停。 |
| 鐮刀 | [RPR L461](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/RPR.cs#L461) [L570](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/RPR.cs#L570) | 等級門檻、Enshroud/SoulReaver/Executioner原生狀態、Communio末段保護；未見新硬停。 |
| 蝰蛇 | [VPR L192](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/VPR.cs#L192) [L299–321](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Melee/VPR.cs#L299-L321) | 確認本方進入覺醒時只查起始技能，若必要技能開關禁用則進入後無法完成。前置只核90–95四段、96+五段已知技能與開關，不猜未來變形的即時冷卻。 |

[公開遊戲Action資料](https://github.com/xivapi/ffxiv-datamining/blob/master/csv/en/Action.csv)（內容blob SHA `515b673829eedcefb61a2f1a9439393c9890ae5a`，此為內容識別而非commit）：2259/2260/2265 Lv30 UnlockLink65748；2261/2266/2267 Lv35 65750；2263/2269/2271 Lv45 65768；16491/16492 Lv76 link0；25764 Masterful Blitz Lv60 link67567；34626–34630 Lv90、34631 Lv96 link0。原生API15編譯通過，但無實機操作或全職逐場驗收。
