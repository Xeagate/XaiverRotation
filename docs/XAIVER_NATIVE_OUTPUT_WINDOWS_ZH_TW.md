# 原時間軸：王的實際輸出窗、跨階段與未來估算界線

基準 Xaiver .410 正式樹 `f27f135b34a183bdb455bfb900a487a9b521e71e`。這份候選只增加絕巴哈 P3 原生唯讀區間觀察。不是新的時間軸格式，不需要其他插件，不是實際施放、停手、爆發或未來輸出窗的決策器。

## 公開來源對照
| 來源 | 實際資料與限制 |
|---|---|
| [ShoOtaku TimelineEditor 固定版本 f425e208](https://github.com/ShoOtaku/TimelineEditor/blob/f425e2081762a41b7a88e53550b4b5db59b78fea/timeline-editor/src/renderer/pr/logsAlign.ts#L114-L247) | 既有錨點與日誌作單調事件對齊；CastStart 與判定時點不同，未配對只能插值／外推。這是離線對齊，不等於未來 boss uptime。原 Xaiver 編輯器的 FF Logs 唯讀對照已保留這個區分。 |
| [PR WebTimeline e854ea01](https://github.com/PromeRotation/WebTimeline/blob/e854ea01b2928217c2afc1bc72924f0d9ff079f9/public/timeline-import-parser.js#L452-L489) | 依原錨點／階段分組圖表；它的圖表冷卻推算不是遊戲中實際命中或 phase 執行器。PR SDK 僅編譯期引用，公開文件 [事件訂閱](https://github.com/PromeRotation/PromeRotation-Docs/blob/63349994ef854326e3863facfa3bc047877e8a82/API/11-%E4%BA%8B%E4%BB%B6%E4%B8%8E%E7%BD%91%E7%BB%9C-Events-and-Network/%E4%BA%8B%E4%BB%B6%E8%AE%A2%E9%98%85-EventSubscription.md#L82-L126) 明確區別 CastStart、ActionEffect 及來源/目標實體。未讀到 PR 私有執行內核，不聲稱完全相容。 |
| [PR MasterPlayer UCoB a2caabed](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/StormbloodUltimate/BozjaDelubrumTimeline.StormbloodUltimate.cs#L819-L985) | Quickmarch–Grand Octet 讀條與實際消失是不同事件，前五次 trio 另觀察同王重現，最後則進雙將；`SbUltTargetable` L60–63 用 actor.Targetable predicate 並設 overdue:false。預期延遲不是證據；這與原 Xaiver 依固定 BMR UCOBStates 3d0f3531 核對的 9954–9959 / 4 秒 native trio 一致。 |
| [AEAssist 1.7.0 20c775dd phase tracker](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Timeline/EncounterPhaseTracker.cs#L367-L458) 與 [WindowFlags](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4.CombatRoutine.Contracts/Timeline/TimelineWindowFlags.cs) | phase graph 將讀條開始／完成、實際命中、HP、可選取切換、複合條件分開；視窗區分不可選、可選但免疫、玩家行動鎖、死亡。 |
| [AEAssist 1.7.0 downtime forecast](https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Timeline/TimelineDowntimeForecaster.cs#L130-L203) | 只在明確 hp-below 階段邊且下一階段宣告停手窗、足夠同一目標 HP 樣本時給短期估算；可選取切換與高血量暫時離場不推測成退場。估算是唯讀，非實際 phase 轉移。Xaiver 目前未核對 UCoB 相應 HP 邊與後續停手窗，不移植其參數或回填 ETA。 |

## Xaiver 已核對的原生範圍
這些只是目前原生事件或受保護特定技能的範圍，不等於全副本輸出窗預知（詳細原資料來源見 `SIX-ULTIMATES-PROTECTED-RUNTIME-MATRIX.md`、`EARLY_ULTIMATE_EVENT_SYNC_FIXTURES.md`、`ULTIMATE-Dsr-Top-Fru-EVENT-SYNC.md`）。

| 副本 | 已有的本場事件與可選取核對 | 不應推定 |
|---|---|---|
| 絕巴哈 | P1–P5 原生王階段觀察；P5 9962/9964/9965/9967 受保護綁定；DRK 23 條原生減傷獨立；14 歷史錨點中的 8 筆特定 CastStart 實際比對；P3 9954–9959 經原生觀察保留輪次 | 其餘歷史首筆施放不當轉場、68 組不當送技；Grand Octet 後不能假設同王 P3 返回 |
| 絕神兵 | 三蠻神明確原王 HP/退場，Ultima 11147 原生階段線索；實際可選取後 11143 | 11147 本身不是可打；11597 及三蠻神短暫離場不是新的實戰施放錨點 |
| 絕亞歷山大 | 液體及雙體順序／HP退場，Prime 終止，P4 Perfect 18557 | Stasis、Alpha/Beta 內段可打窗未接完整 |
| 絕龍詩 | 原兩眼與救援矛的終止證據後，同一 P5 托爾丹 27526 | 救援時間猜測、雙龍、多目標及其他階段不補 |
| 絕歐米茄 | P3 Hello World 31573、P6 31649 具綁定王及階段 | P5 三運、Blind Faith 及其他階段的完整可打窗未驗證 |
| 絕伊甸 | P1 40144、冰幕實際退場後 P3 40265、P5 40306 | P2 過場、P4 雙王／其他狀態未接完整 |
| 絕妖星 | 離線參考 | 缺本場可靠受保護錨點，不宣稱動態執行或 ETA |

原本 `XaiverRaidNativeBossWindow` 的當前可選取物件與 epoch 用於特定既有授權入口，不表示未來能打多久，也不單憑可選取保證傷害。最終 native executor 及普通職業循環不因這次候選變更。

## 新增：P3 已發生的區間證據（唯讀，不預測）
在原時間軸的「執行對照」與「本場王讀條校準」可展開「P3 本場輸出窗」。不改原 JSON、原 14/68/23、圖表錨點、冷卻、技能安排或每場授權。

1. 使用既有 UCoB observer 鎖定同一 Bahamut、實際 P3 phase。原生 `XaiverPveTarget.IsAttackable` 加經驗證的免疫狀態 `HasConfirmedInvulnerability`，分開可傷害門檻、可選但免疫、仍在場但不可選及未知；不聲稱已實際造成傷害。
2. 只在同王每相鄰樣本 ≤250ms 的連續觀察、實際開窗（已觀察進入 P3 或確認停手後重回可傷害），以及真實停手樣本後，記錄該已結束的區間。既有 trio verifier 必須實際為 Action 類型；普通不可選但原因不明不構成來源核對的 trio 及完整區間。已確認免疫可獨立形成觀察到的停止，不硬配一個 trio。
3. 顯示開窗觀察、最後可傷害樣本、停止觀察與同一王再次通過可傷害門檻的時刻。終點僅知位於最後正面樣本與停止樣本之間；重回樣本不是命中證明。丟失物件、換王、非 Action、取樣中斷、過場或死亡不補估。Grand Octet 後未觀察 P3 同一王回來便留空。團滅/停用/重新載入清除這場記錄。
4. **未來剩餘時間始終未知。** 沒有真實可核對的回放與後續界線，不把 FF Logs、PR 預期延遲、4 秒讀條終點、AE 的估算或前一區間長度當作下一個停手時刻。現有 MCH 有限輸出窗研究同樣只接受完整回放中的已知停止邊界，不能接成未來預測或實戰送技。

驗證為原生 parser→playback→observer 合成樣本、原編輯器、Windows API15 與回歸；尚未在實際遊戲中錄製完整 P3，也沒有實戰後續輸出秒數或全職業優化數據。
