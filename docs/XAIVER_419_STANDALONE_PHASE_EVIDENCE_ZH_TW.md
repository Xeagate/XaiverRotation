# .419 原生獨立觀察稽核（不依 ACT / BMR / 新 hook）
基準 41fcf27ebc3d45a632c890d8e8d7c1c39e87291e / tree 3ecd57aa76ad8add61ce9cbef5c39aa32592f7f4。未啟動遊戲，未使用外部插件或網路事件。

## 已存在與不具備的來源
- Plugin.cs L644–652 只有 UI、Framework.Update、DutyWiped／DutyCompleted 訂閱；L943–966 同 framework thread 消耗 reset 訊號，呼叫 high-end/encounter/mitigation observation，ACT bridge 另有 opt-in 路徑。不需 ACT 才能讀 ObjectTable。
- XaiverHighEndCalibrationObservation.cs L15–86 使用 duty/CFC、本地玩家、安全狀態、8人非 alliance、IBattleNpc BaseId/GameObjectId/EntityId/StatusFlags/CurrentHp/IsDead/IsCasting/CastActionType/CastActionId/CurrentCastTime/TotalCastTime/IsCastInterruptible/CastTargetObjectId/IsTargetable，80ms polling + exact Lumina shape；same actor cast progress 反推 readbar onset。這不是 server CastStart callback，readbar 消失或換招只能記歷史、不能證明 complete/impact。
- XaiverTimelineObservation.cs L113–135、306–315 一般 chart cast observer 從選定王或明確 NameId+AID 正向 hostile NPC 樣本呼叫 RecordCast；幾個絕本各自採集本場 actor hp/targetability/cast，並非通用 ActionEffect。已知「加入物件」只可由 snapshot absent→present 推導「首次看見」，不是實際 spawn packet；真正 targetability edge 必須同實例兩個連續正向樣本，不把消失/替換當 edge。
- XaiverManualMacroQueue.cs L14–28 唯一自建 Hook 是 ActionManager.UseAction 手動巨集技能請求，沒有 enemy receive/effect/map/icon/ActorCreated hook。全 src 找不到現有這些 handlers。原 editor SyncTypes 列出 ActionEffect/ActorControl/AddedCombatant 等只是資料格式與來源參考，不證明 runtime 接線。
- API15 Dalamud.xml: IObjectTable 為目前 spawned object collection，沒有這些事件訂閱；IStatus/StatusList 可直接讀取狀態ID、Param、RemainingTime、SourceId；只代表當前觀察，不是可靠 gain/loss callback。IChatGui.LogMessage 是 LogMessage sheet 的聊天訊息（有 source/target/整數參數）未在 Xaiver 訂閱，且 log filter、多目標拆行、locale/可視範圍及無 map/icon 未可證實；不能把它當 ActionEffect。一律不讀其他聊天或新掛 hook。IClientState.MapIdChanged 不是 encounter 的 MapEffect。
- Mitigation observation 250ms、64項、合併同讀條；敵人必須符合 NativeCast/敵方可選取 gate、分類只說讀條目標；可能漏 invisible helper、短讀條、已換狀態及先前資料。匿名診斷 JSON 最多96筆/120秒只含本職業選招/提交理由，不含 boss actor identity/順序/status/edge；不能直接驗收整段。現有 high-end journal 易讀但只有受限幾個實際 readbar／候選，重置消失，沒有一鍵匿名多 actor 證據匯出。

## M9 P1→P2：PR 組件精確來源及是否可逐項等價
PR commit a2caabed7895d911fe73189cfd238f0fac430faf 下 M09SVampFataleStates.cs L35–118：
|PR必要事件或條件|實際來源|Xaiver現有可讀／缺口|
|---|---|---|
|Killer Voice 45956，Hardcore 45914|main Cast；Hardcore component OnCastStarted helper45951/45952 + 目標，OnCastFinished 對同caster移除 bait|目前已核 main readbar；helper cast可採樣但無可靠 finish callback/命中；不以同名當 main|
|Vamp Stomp 45898；VampStomp.NumCasts>0|main CastStart；VampStomp 45940 的 SimpleAOEs／事件處理|main ground visual 已核；helper action不能用 main/對地位置代替；未有全事件證據|
|BlastBeat.NumCasts≥10|BlastBeat.cs L43–99：Vampette OID4C2F 先 ActorPlayActionTimelineEvent 0x11D1 註冊；SID1957 Param/Extra 引導；實際 OnEventCast 45941 且同已註冊 instance 增加 NumCasts 並移除|可採樣 distinct native readbar 與兩次 status presence；沒有 action timeline callback 或 actual event cast count，不能以 10 次 readbar 推十次效果|
|CurseOfTheBombpyre.Spreads.Count==0|BlastBeat.cs L132–155，4729 StatusGain 建立個體 spread、StatusLose 刪除|完整8人身份與正向 status seen→absent可記錄，單次無狀態/玩家漏讀/死亡不證明清除。不能主張無遺漏 callback|
|BrutalRain.Stacks.Count==0|M09SVampFatale.cs L36–60，Icon305 觸發 stack，boss SID4727.Extra/4 决定 3+額外段；OnEventCast 45955 增計數後清 stack|當前 SID4727 Param 可採樣，但無 icon 或 effect；群組未觀測不等於已解完。台詞/秒數/HP降低不能替代|
|SadisticScreech 45875 + ArenaChanges.Active|ArenaChanges.cs L16–35，MapEffect index0x00 state0x00020001 設 Active，0x00080004 清 Active；其他 index改範圍不是此 boolean|主王 readbar可驗；沒有該 MapEffect source。主王下場＋Coffinmaker首次出現／可選上升是獨立候選，不等於 Active state|
|Coffinmaker 4AE0 生效|PR component Adds(OID.Coffinmaker) ActiveActors>0, AE 46853 primary／46854 fallback／OID19168 targetable|已有 native 候選；source row 已核 numeric shape，不等於 full phase-clock authority。原王同實例 targetability 和 add 可選邊沿應獨立記錄，沒有補時|

因此 **沒有足夠 existing source 確認 P2 phase clock 或 PR 完整機制完成**。本地觀察與 PR/AE source可做比對，不能宣稱等價或 commit 轉相；45886 0.1s polling 亦可能完全沒讀到。若真實戰可穩定看到 46853 起點、原王 targetability 轉變及唯一 add，這是比對 clock 的獨立正向候選（不是 ArenaChanges effect）；要完整等價仍缺 authenticated map/icon/effect/timeline event source。此次不新增 hook。

## 可提交玩家驗收的最小匿名資料（無任何送技）
新增選擇性「預備匿名本場觀察」於原標準高難編輯器 M9/M10；使用現有 Framework 取樣而非另開服務。預備必須真脫戰、正確 territory/CFC、有效唯一主王及完整8人 party，進戰實際邊沿為0。每次一場，限制取樣連續、3分鐘或固定事件容量；超界停止並保留本場資料，之後可由使用者按「複製匿名觀察JSON」。無 auto-save/upload/clipboard，scope loss/wipe/死亡/party變動停止。
輸出只有 numeric territory/CFC、relative monotonic time、enum event code、每pull重新產生的 local actor token、allowlist OID/AID/SID、必要 status Param 與 targetable/role flag、cast progress／duration／觀察型態；不輸出 raw actor IDs/names/座標/HP/職業名/聊天/free-text。第一筆出現記 FirstSeen（非 spawn）；TargetableRise/Fall 必須連續已知同實例；消失記 Missing（非 despawn/死亡）；完整 samples 的 status seen→absent 為 PresenceLost（非 server loss）；readbar observed/disappeared never effect；未知 actor/AID 只發 unknown enum，絕不洩露 ID 或推定。禁止把空白當成無機制，gap/wipe/party不完整/duplicate都停止。
M9 actors 4ADF / 233C / 4C2F / 4AE0，P1→P2 讀條 allowlist 既有 45956/45914/45951/45952/45898/45940/45941/45875/46853/46854 等 source IDs，party 4729、boss4727、Vampette1957；M10角色 4B57/4B58/233C，P1 readbar 46518/46522/46528/46530/46537/46520/46539/46541。所有 live capture仍只當研究證據。
M10 primary target 驗證可沿 XaiverNativeDamageEvidence.cs L69–90、XaiverTimelineExecutor.cs L592–605 的 **只讀**完整 party 提取：各8人 GameObjectId/EntityId 非零非 sentinel、唯一、member.EntityId==IPlayerCharacter.EntityId、live/非敵對/兩個坦職19/21/32/37、local在party；由 exact 46518 cast target id 匹配唯一當前 tank。原王 4B57 開場已綁、scope/cast ActionType+metadata精確 (50/2/100/6/3/3, hostile=true self/ground/pvp/player=false)，無其他未知先讀條、連續新鮮起點。**僅能說該坦是 native cast target，不說兩人都會受擊或自己要減傷。** 其他隊友位置、幾何、BMR/ACT均不使用。
測試向量：同actor重複取樣不重複邊沿；同AID不同實例分開、duplicate identity與錯scope fail；早晚實際讀條都保留、目標角色/party匹配失敗不輸出 tank verified；沒有 status presence 不製造 removal；actor消失不製造 targetable edge；targetable false→true 同instance only；gap/wipe/stop/budget fail；輸出 JSON 不含 raw IDs、name、自由文字；原 PTL unchanged/reference-only/CanArm=false；無執行入口引用。實際驗收由玩家自己正常遊戲操作後複製本地資料。
