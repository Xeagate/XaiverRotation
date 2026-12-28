# 絕巴哈普通循環 P4→P5 過場保留（隔離候選）

基底 Rotation .426：本地 077b8052eb341d81bf2b0a41fb17ba0b07aa587b、tree 4baf0dcc587b7dfb498141a634093f0020eff263。未改版本、未發布、未安裝到使用者的衛月、未進遊戲。

## 為什麼只處理這一段

.426 Plugin 原有的過場分支，即使 UCoB/TEA/FRU/DSR 的 read-only phase observer 能繼續，只有另外已明確授權的 DRK UCoB V3 可保留普通循環；其他職業仍 Stop。這是普通循環延續性的真差異，並非 AE 自動副本路線的 pause/re-enter 同一問題，也不是此次實戰所有停止原因的證明。

已核對 [Xaiver B.M.R .3900 source commit 3d0f3531f9f89eb1348ccedd02668675c9efa63c UCOBStates L30–35](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBStates.cs#L30-L35)：P3–4 階段完成看兩個敵人死亡。L799–828 確認 Grand Octet / boss 消失 / adds 出現；[L910–926](https://github.com/Xeagate/BossmodReborn/blob/3d0f3531f9f89eb1348ccedd02668675c9efa63c/BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBStates.cs#L910-L926) Golden 進入歷經 DownForTheCount、Teraflare、FlamesOfRebirth，再同一 Bahamut Prime 出現，首次 Morn Afah 為6秒；先前 source-pinned Xiaver 本身已有 733／CFC 280、OID 1FDF／1FE1／1FE8、AID 9959／9964 native 觀察入口。**不使用名義轉場秒數或 BMR countdown 作自動恢復證據。**

## 這個候選做什麼

- 只有普通已手動啟用、同一角色/職業、同一場絕巴哈，已實際初始化並針對已綁 P4 敵人的普通循環；單純選擇 Auto/Manual 等待進戰、沒有觀察軸、僅參考或含執行技能/JobOptions 的軸不取得本權限。不碰原 DRK V3 的明確連續戰鬥授權。
- 原 UCoB observer 新增獨立更嚴格 witness：同一 Bahamut 的 native Action Grand Octet 9959（4秒），P4 進入已超過該讀條結束附近，實際綁定兩個 add，觀察不得跳超過500ms，兩個已綁的死亡須在同一樣本確認。DownForTheCount單獨不足；未見死亡、缺 actor、錯 instance、duplicate、先前屍體復活均不成證據。原 phase / mitigation / ordinal 邏輯不變。
- 將現有普通循環在最近500ms actual active P4 過渡到暫停；保存同一 plan reference/pull、唯一原選模式/area、local actor/entity/ContentId/job、同步70等、Territory733/CFC280、8名唯一 party身份（排序不變；只內部保留，不記錄/分享），StopAfterCombat 需為false。無新送招、無開怪、無新可見選敵租約、清除舊 role executor/target/selected-pull與 pending 狀態。現有獨立緊急無敵權限不改。普通時間軸 sender 在等待期間不執行。
- 同一 scope 變動、死亡/團滅、區域切換、關閉控制窗、手動 Stop、職業關閉或改模式/區域技能、StopAfterCombat 開啟、plan 變更、掉樣/超過90秒，一律撤銷，不重開循環。
- 回場仍要同一 Bahamut 讀到當次 **native 9964 Morn Afah 6秒**、live/targetable；正常 PvE inCombat 下，必須已由使用者／遊戲選取該個體，當前 ObjectTable 唯一同OID且實際 matching instance，現有 native target eligibility（正確 hostile/incombat/仇恨/距離）仍成立。無選取、選錯、不合法、仍在過場就等待；沒有自動選目標。
- 只復原原本仍選定的 mode，不呼叫普通 controller Start 或選敵；接著原 job adapter 依 Resuming=true 和實際 cooldown/gauge/status 重新初始化，不以 opener / potion / selected pull 重跑。不允許本新模組送一招或當作新減傷/停手權限。

## 可重現驗證與限制

核心測試實際透過現有 XaiverTimelinePlayback + UCoB observer + hold engine，21個一般職 × Auto/Manual 42組完整正例；合成時間/敵方樣本不是 FFLogs 實戰錄影。故障測試覆蓋不存在的屍體、DownForCount單獨、錯來源、重複 NPC、缺 native Grand Octet/Golden cast、錯 cast length/先看到稍後的 cast、逾時、死亡/關閉權限、同場身份/隊伍變化等。原有 observer/wipe/DRK 衛月測試不用改期望。

Native fixture 真 source-linked XaiverDrkContinuousNative 共用 roster reader + VerifyOrdinaryReturn，21個一般職各自檢查原生身份和當次選取、同場/Level/CFC/ContentId、重複隊員/敵人、stale selected wrapper、缺目標/死目標、過場/區域和控制關閉；沒有 sender 或 BMR IPC。

尚未在實際遊戲證實客戶端是否能在所有機器/所有網路下看到兩具 P4 屍體、持續同 roster 及首個 Golden 9964；缺任何證據就維持既有 Stop 或撤銷，不以過場名義猜測。其他副本、P3 trio、未載入正式觀察軸等不自動保留。不能宣稱已修好 21職所有實戰中斷或 Twister、自動走位，亦不會根據此項修改 RSR 或 BMR。
