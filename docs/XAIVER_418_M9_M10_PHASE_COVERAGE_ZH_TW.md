# Xaiver .418｜M9S/M10S 原時間軸逐相校準缺口與可重用觀察模型

基準 HEAD 977ed675d81e187bd4686e5e2bbadabb371c6cca / tree e1a28edc93e6db207e7db06b80ab938c1e38b2a4，未修改。已釘 AE 20c775dd73c4c98fb07f0ee67e647e7a7597aa19、PR a2caabed7895d911fe73189cfd238f0fac430faf。兩者相關 BMR 衍生資料並非獨立實戰 logs。所有數字為現有 source 事實，不是本場時間。

共 8 phase / 126 events / 68 sync / 13 transition edges / 34 unresolved；已支援真正 native readbar witness 2/68（M9 P1 兩點，M10 0）。沒有本機實戰驗證，所有六本圖表仍 ReferenceOnly，不能 Arm。

## 各相完整矩陣

序號:index 是 phase-local source row，@ 為來源 offset 毫秒，非本場觸發時間。重複 AID 全保留不同序號。每相 sync 的 source window 原資料均保留，不用它決定真實輪次。

|本/相|事件/同步/未收斂|完整同步序號:AID@來源ms|phase 轉移證據與入口offset|校準現況和缺口|
|---|---|---|---|---|
|m9s p1|5/5/3|0:45956@6142；1:45914@16304；2:45898@26464；3:45941@38131；4:45875@55976|p2 ability-cast:46853 priority2 entry0；p2 ability-cast:46854 priority0 entry7222；p2 targetable-changed:19168 priority-10 entry4678|已實際首輪 45956、第二 45914（visual only）；第三 45898 為王定位型 readbar（PR 4.1+0.9s）、45941 為 Vampette 4C2F，45875 為王；缺 45898/45941/45875 精確 Action row 及跨 helper 連續序列。|
|m9s p2|1/6/0|0:45927@0；1:45928@10251；2:45929@24640；3:45927@34809；4:45930@45085；5:45875@69422|p3 ability-cast:45886 priority2 entry0；p3 ability-cast:45939 priority0 entry25829|45927/45928/45929/45930 均 helper 233C；45875 王 readbar。45927 重複、轉相前後王可攻擊時間不定，不能按 AID 或 targetable 單獨認輪。|
|m9s p3|9/11/1|0:45886@0；1:45888@18793；2:45967@30958；3:45970@40980；4:45971@52473；5:45914@68422；6:45940@78576；7:45941@90254；8:45917@104867；9:45892@118013；10:45875@131337|p4 ability-cast:45963 priority2 entry0；p4 ability-cast:45965 priority0 entry7605|45886/45888/45967/45914/45917/45892/45875 王 readbar；45970/45971/45940 helpers，45941 Vampette；45914 已知 Action row 但非首輪，需要 P3 真邊沿及此前機制，不能複用 P1。|
|m9s p4|27/13/4|0:45963@0；1:45956@11015；2:45965@25767；3:45963@36291；4:45875@61310；5:45886@75656；6:45889@94458；7:45973@106618；8:45973@129034；9:45939@150192；10:45988@168580；11:45992@183144；12:45994@201495|終段|45963 helper 233C；45965 FatalFlail 4AE1（16s 死前團傷 branch）；45956/45875/45886/45889/45973/45988 王；45939 helper location、45992/45994 Vampette。45956/45963/45973 多輪，無已驗證 P4 phase/actor/ordinal。|
|m10s p1|9/5/3|0:46518@10058；1:46522@23522；2:46528@48833；3:46530@64703；4:46520@78158|p2 ability-cast:46539 priority2 entry0；p2 ability-cast:46541 priority0 entry8191|46518 赤王對玩家共同死刑，有精確 Action row；46522/46528/46530 為赤王 visual，缺 exact row。PR 另有 46537 CutbackBlazeCast，在原AE sync 無此行；46520 赤王自身已核對，不能跳過中間 cast。可考慮獨立 46518 首讀條觀察，但並未實作；不算整段。|
|m10s p2|7/4/1|0:46539@0；1:46540@14258；2:46519@37601；3:46553@63357|p3 ability-cast:47256 priority2 entry0；p3 ability-cast:47258 priority0 entry9353|46539 未在 PR 精確 enum 對上；46540 helper 233C（矩形擊退）非藍王自身；46519 藍王自身 visual 有 row；46553 赤王 visual。46521 藍王自身團傷有 event 無 sync，只有確證本相/藍王實例才有觀察資格。PR 是赤王退場、藍王 targetable、再退場/回場、雙王同步，不可壓成單王。|
|m10s p3|25/11/8|0:47255@0；1:47257@16706；2:46520@35645；3:45953@51399；4:46528@64007；5:46464@75460；6:46528@86600；7:46541@99961；8:46537@114111；9:46520@127492；10:46563@140935|p4 ability-cast:46533 priority2 entry0；p4 ability-cast:44487 priority0 entry5977|47255/47257 赤王 visual，46520 赤王多輪、45953 赤王 snaking、46528 赤王多輪、46464 赤王玩家共同死刑、46537 赤王 visual、46563 藍王 ground；46541 未核對。PR 使用雙王角色及機制組件順序。第一 sync 赤王、phase transition 藍王，不能用同一 actor 代替。|
|m10s p4|43/13/14|0:46533@0；1:44487@14570；2:46536@25700；3:44487@40342；4:46520@53401；5:46539@66968；6:46528@78450；7:46587@90495；8:46587@105796；9:46510@122676；10:46566@135604；11:46568@145944；12:46568@156294|終段|46533 赤王 visual、44487 WateryGrave 4B5C 重複、46536 藍王 visual、46520 赤王、46539 尚未核對、46528 機制、46587 XtremeAether 4B59 重複、46510 赤王自身、46566 赤王 visual、46568 未核對。原 source P4 窗有赤王退場，不應在次序中插入推測。|

## AE 與 PR 不可直接互換的實際轉相
- AE EncounterPhaseTracker.cs L341–458：先觀察 phase-local counted triggers，按 priority/聲明順序判定 transition，一幀最多一條；進相 reset phase clock + entryOffset、clear fired/count/seen actors；再檢查 sync window 並每 row latch 一次，最後更新 actor edge caches。原圖表沒有完整 native actor witness；只抄這段邏輯會讓同一 AID/不同角色誤校準。
- PR M09SVampFataleStates.cs L7–28 作為 SinglePhase/DeathPhase，用 Coffinmaker spawn、ArenaChanges.Active、HalfMoon.NumCasts、各 component NumCasts 驗證。L94–118 註明依輸出速度王可提前 targetable；不能只以再度 targetable 或歷史秒數判斷轉相。AE P2 優先 46853 是 Coffinmaker 而非主王，fallback 46854 及 targetable OID19168 不是同一時計證據。P3 45939 為 helper ground，P4 45963 helper 先於 FatalFlail spawn、45965 是 FatalFlail 死前條件，分支不是必經。
- PR M10STheXtremesStates.cs L10–25 同為單 DeathPhase；L29–71 明列赤王 HotImpact、FlameFloater、AlleyOop、CutbackBlaze、Pyrotation、DiversDare；AE 只列5個 P1 sync，缺 CutbackBlaze 46537。同一「所有sync已看到」不能替代完整 observed principal sequence。L71–128 赤王下場/藍王上場/下場、藍王讀條，下一段赤王及雙王 targetable；L134起 InsaneAir 赤王主、藍王同時施放。AE P3 邊 47256/47258 藍王，首同步47255 赤王。P4 fallback 44487 為 WateryGrave 4B5C 的 ScathingSteam，可重複且非主王。必須區分各 actor，不能拿 fallback 當基準0；原圖 entryOffset 已記，尚未實際觀察。

## 可重用的 phase-scoped native calibration：實作順序與前置證據
1. 保留 immutable source graph/原編輯器圖表；另外建立本場唯讀 journal，scope = territory/CFC/pull/本地玩家；ActorKey = OID + stable object instance，事件 = distinct stage (native cast onset/finish/effect/targetable rising/falling) + actor/target/start/duration + provenance，禁止把 poll 重採樣當新 occurrence。
2. 預備時記錄全部指定主王與 inactive targetability；跨相可以多王，不以單一 global OtherActiveHostile 即全失效（但陌生/重複 actor 仍 fail-closed）。對每個 role 有白名單、每個 mechanic 有 exact native Action row + cast shape/targets + source order。helper 多實例不共用主王序號，未驗證 helper/effect 只顯示 reference。不得修改目前已核對的原生送技設定。
3. PhaseTransitionWitness 只從已核實 edge 到下一相，唯一正向事件且已看到上相必要順序；多個競爭邊、未知插入、資料缺口、換 actor 保留歷史但停止當前 projection。Preferred/fallback 使用各自 entryOffset，且 fallback 必須實際觀察到真正 edge，不能用預期時間補。P2 M9 需要 Coffinmaker 真實 spawn/eligible + AID46853 exact row；M10 P2 先需雙王 actor 身分/赤退藍進 edge 與 AE 46539/46541 對照、P3需藍 transition與赤 first sync分開。僅「source列出ID」不足。
4. PhaseClock = (phaseId, sourceClock, observedBoundary, entryOffset, actor roles, visited/fired row set)，實際 native onset 存 pull-relative；只對同相、同時計、已驗證且下一唯一 deterministic cast-start source row 做預估。若下一正向 readbar 已實際觀察，重校該相，保留 residual；不沿 nominal clock 跨 unknown branch、phase 或未驗證中間事件，不估 impact。重複 row 以 phase+actor+ordinal+sequence token 定位，不以 AID/落入窗口單獨配對。
5. 同一 native editor 只讀 projection 用 immutable source hash、phase anchor + row ID/offset/clock + 唯一性核對；原 source/行為組不變，invalid/unresolved 顯示參考。實際 receiver 只把 readbar 與本場相位證據分開，不新增 sender。
6. 回歸：fast/slow transitions、preferred/fallback 不同 entryOffset、同 actor cast resample、同一 AID 兩相與同相兩輪、helper duplicate、同刻雙王、未知 actor、缺失第一條、cancel/interrupt、targetability jitter、out-of-order/gap/zone/wipe、clock reset、原 row edit/duplicate、原 7 絕/23 native 權限不變。測試需在可取得合法 exact Action row 後，離線逐一 replay 以及 API15 build；實機 observation 另列。

## 明確尚缺的資料／未做 patch
現有已存 31 Action 資料只有 M9 45956/45914/45951/45952、M10 46518/46519/44486/46520/46521；僅它們已查到 exact shape。M9 第三 45898 location 型與各轉相 46853/46854/45886/45939/45963/45965 需 exact Action row 和 actor/phase；M10 46522/46528/46530/46537、46539/46541、47255–47258、46533/44487 等需 exact row＋角色證據（44487 只有 PR enum，現有 exact 44486 不同）。所有這些應一次完成資料稽核、核實 branch/actor 實際記錄再做框架，避免小版本只新增一個 readbar。
候選 source 的現有 observer 只許唯一 active hostile；M9 到 P2 會多 actor，M10 必然雙王；現有 passive observer 只有 cast progress，沒有 authoritative effect、phase actor edge journal 或 roster role target validation。沒有完整跨段實證，不作『已能校準全相』的程式更動。本次矩陣可作一批審核需求，未做發布／遊戲操作。

## 來源
https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/src/AEAssist4/Modules/CombatRoutine/Timeline/EncounterPhaseTracker.cs#L341-L458
https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m9s.encounter.json
https://github.com/AEAssistDev/AEAssist/blob/20c775dd73c4c98fb07f0ee67e647e7a7597aa19/data/packs/_official/timeline/encounters/savage/m10s.encounter.json
https://github.com/PromeRotation/MasterPlayer/tree/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M09SVampFatale
https://github.com/PromeRotation/MasterPlayer/tree/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Modules/Dawntrail/Savage/M10STheXtremes

## 最值得下一批先核實的 transition：M9S p1→p2 / Coffinmaker 46853

- 分類：AE source phase candidate 已明確，PR actor binding 已明確（PR 枚舉 OID 0x4AE0 = decimal 19168、Action 46853 4AE0→self 4.5+0.5s；Coffinmaker component = Adds(OID.Coffinmaker)；PR state 等待 ActiveActors >0）。這不是本場已觀察，也不證明命中。AE source L1352 說 9 場歷史樣本 46853 為主相位起始，46854 fallback，原 logs 尚未獨立核對；不可把來源 median 當本場時刻。
- AE actors reference 明列 Coffinmaker 19168，source targetable start 晚於 nominal transition onset。因此「必須 targetable 才可認定 46853」反而可能漏讀；唯讀身份可允許非 targetable actor 但仍需要 alive、正確 OID/唯一實例、原生 cast stage、確切 Action row、self target semantics 和前置序列。若只能看見 targetable rising edge，則僅標候補或使用精確 source fallback entryOffset 4678（前提是完整期相證據），永不假裝看過 46853。
- 先補 45898/45941/45875、46853/46854 exact Action rows、來源完整中間 readbar/actor order；實際 native 錄製確認前後可觀察性。此批可以據此設計一次多相 multi-actor observer，不先做只有 46853 的小版本。
- 界限測試向量（合成，符號時間 T，非實戰秒數）：(a) 原王 pre-pull→P1 45956→45914→已驗證剩餘 P1 序列→原王/arena轉場 witness→唯一新 Coffinmaker instance 讀 46853 @ T，接受 phase p2 origin=T；同 cast 的80ms resamples 僅一次，後續 46854 不重入；(b) 相同完整序列但只觀察合法 fallback 46854 @ T，p2 source offset=7222，實際 onset 欄位空白，clock origin 僅為來源校準座標，不宣稱命中或第一讀條；(c) targetable rising @ T 是候補 branch、entryOffset4678，若無前序證據不切相；(d) 同樣 readbar 來源若是原王、Helper233C、兩個 Coffinmaker、此前 phase 缺任一必需 event 或樣本 gap / cancellation / wipe，全部停止後續校準；(e) 提早或延後 T 不改分類，且 p1 45914 / 後續 p3 45914 永遠分開。所有結果 journal/preview only，不送技能。
