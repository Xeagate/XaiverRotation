# 爆發藥：主屬性選擇與各職時機驗證

0.1.344.0 不包含本功能。工作分支第一階段提供共用四槽及既有吟遊詩人、機工士送藥路徑，不是全職上線。

## 可在現有程式碼定位的職業錨點

| 職業 | 可觀察的既有錨點 | 藥水狀態 |
| --- | --- | --- |
| 機工士 (MCH) | Wildfire、Barrel Stabilizer，沿用既有職業循環護欄 | 已有藥水送出路徑，不動時機 |
| 吟遊詩人 (BRD) | Raging Strikes/Barrage、Battle Voice/Radiant Finale，歌曲週期與既有狀態判定 | 已有藥水送出路徑，不動時機 |
| 黑騎士 (DRK) | Living Shadow；別把 60 秒準備當作兩分鐘實際出手 | 未接 |
| 白魔道士 (WHM) | Presence of Mind | 未接 |
| 學者 (SCH) | Chain Stratagem | 未接 |
| 占星術士 (AST) | Divination | 未接 |
| 武僧 (MNK) | Brotherhood；Riddle of Fire 是 60 秒 | 未接 |
| 龍騎士 (DRG) | Dragonfire Dive/Battle Litany；Lance Charge 是 60 秒 | 未接 |
| 忍者 (NIN) | Mug/Dokumori；天之地之人與 Meisui 是同組，需排除觀察時不能插藥的連段 | 未接 |
| 武士 (SAM) | Ikishoten；70–93 等同步再檢核 Hissatsu 名組與行動資格 | 未接 |
| 鐮刀 (RPR) | Arcane Circle；不插入已開始且需要完成的技能序列 | 未接 |
| 毒蛇劍士 (VPR) | Serpent's Ire；不插入 Reawaken 必須連續處理的序列 | 未接 |
| 舞者 (DNC) | Technical Step/Devilment，開始跳舞不是可插藥的證據，要等允許插入 | 未接 |
| 黑魔道士 (BLM) | Ley Lines/Amplifier；30–83 等另核對 Manafont 同步資料及詠唱可用空檔 | 未接 |
| 召喚士 (SMN) | Searing Light | 未接 |
| 赤魔道士 (RDM) | Embolden，避開不能插藥的連段 | 未接 |
| 繪靈法師 (PCT) | Starry Muse，不在讀條或繪畫時硬塞 | 未接 |
| 騎士 (PLD) | Fight or Flight，及與 Requiescat 的現行關聯；非獨立 120 秒錨點 | 未接 |
| 戰士 (WAR) | 依同步等級的 Inner Release/Berserk 與既有 Tempest 準備；非獨立 120 秒錨點 | 未接 |
| 絕槍戰士 (GNB) | No Mercy 與現有 Continuation/彈藥政策；非獨立 120 秒錨點 | 未接 |
| 賢者 (SGE) | Phlegma 為正常輸出能力，單獨充能或使用不能證明是爆發期；只研究可觀察團隊加成及安全空檔 | 未接，無可靠單一錨點 |
| 青魔導士 (BLU) | 能力個人化；目前有限職業試驗流程沒有通用爆發藥時機驗證 | 保持關閉 |
| 馴獸師 (BST) | 有力量欄的職業分類；有限職業試驗流程無已驗證通用爆發錨點 | 保持關閉 |

以上是已定位的提示來源，並非藥水時機或實戰完成證明。兩分鐘名組來自 XaiverJobCombatOptions.BurstActionRows，60 秒坦克決策來自 XaiverTankBurstPreparation 和 TankAutoRotation。

## 後續最保守的流程

1. 只讓本職明確勾選且具已驗證時機的職業啟動；其餘維持既有設定／停用，不會在按下時立刻喝。保留 MCH、BRD 的既有時間規則及熟悉的開關值。
2. 實際已接受的本職行動或下一幀已觀察的正確狀態才建立有限有效期的候選事件；處理低等同步、換敵與重複封包，且只消耗事件一次。不用從開戰時計固定取餘數，也不把技能冷卻歸零當作已進爆發。
3. 必須在該職既有插技流程有空間時才可嘗試，且讓機制指令、詠唱、職業不可打斷連段、既有重要技能及時間軸所有權優先。缺藥、任何護欄阻擋、戰鬥結束或期限過了都跳過。保留 HQ 優先、普通備用，但同一品項沒有貨不找其他牌或其他主屬性。
4. 手動配置的時間軸藥水不要改選物品或規則；時間軸取得所有權期間暫停自主藥水候選，不重複發送。
5. 每職量測：未勾選／剛勾選、正常及同步、合法錨點、非爆發同名先行技能、一次耗用、隊伍加成缺席、GCD／讀條、等級、HUD 追蹤、首發失敗／後續冷卻、機制阻擋、PVP／練習、轉職／退戰及時間軸所有權。低等、學者/占星與治療緊急需求優先亦要覆蓋。