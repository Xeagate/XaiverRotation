# 原時間軸｜單場匿名觀察（唯讀候選）
基準 .419 HEAD41fcf27ebc3d45a632c890d8e8d7c1c39e87291e/tree3ecd57aa76ad8add61ce9cbef5c39aa32592f7f4。原圖表、行為組、runtime 權限不變。詳見獨立稽核報告 XAIVER_419_STANDALONE_PHASE_EVIDENCE_ZH_TW.md（SHA fd0237089c79efe26b184fdeed9b173a06906ac0d0c3869d024393b48ea80978）。

## 使用入口
原 Xaiver 時間軸 → 高難 M9S / M10S 的來源參考圖表 → 「預備新一場匿名觀察」（脫戰及正確副本才可用）→ 玩家自行正常進戰，現有 Framework 輪詢採集 → 結束後「停止並複製本場匿名觀察 JSON」。不需 ACT、BMR 或其他插件，不自動保存或上傳，不修改剪貼簿除非本人按複製，不發技能。最長180秒（含預備），512筆，96個同取樣角色上限及128匿名 token；wipe／zone／角色變動／隊伍不完整／gap／身分歧義／容量停止，已匿名化資料保留到下一場手動預備。
M9 P1/P2 只記現有 allowlist；M10 第一 46518 只有完全合法八人、兩坦、唯一赤王、真脫戰進戰、第一實際 readbar、精確 Action shape 與唯一隊中坦克 target 才記 PrimaryTankTarget。若不符仍可記 reference witness，沒有「兩名角色實際受擊」推論。

## Schema 1
JSON header Schema, Territory, ContentFinder, State, StoppedBy, Rows。Row Ms是本次進戰取樣相對毫秒（不是 server 時鐘），Token 本場映射臨時身份、Oid/Aid/Sid固定 allowlist，Param限定指定狀態參數。Event numeric enum：
0 Pull；1 FirstSeen（首次看見，不是 spawn），2 Missing（觀察消失，不是 despawn），3 TargetableRise，4 TargetableFall（同一正向可辨認 actor 的相鄰取樣邊沿），5 ReadbarObserved（含 ProgressMs/DurationMs，Native/Interruptible/Positive，M10精確 ShapeMatch），6 ReadbarDisappeared（含換招/取樣不連續，不是 cast finished/命中），7 StatusPresent，8 StatusAbsent（前一正向同身份存在後觀察不到，不是 server callback），9 StatusParamChanged，10 UnlistedPrimaryReadbar（未知 AID 不輸出），11 PrimaryTankTarget（只認該 cast 的單一目標），12 PartyMember（Token/Tank/Local，不含 job ID），13 UnlistedActiveHostile（只有存在狀態、不輸出未知物件 ID）。FirstSeen 的 Targetable 是基線，非轉場。TargetToken 只對當場 party 或 caster 自身辨識，未知為0。State/StoppedBy 定義見 engine enum，停止後 internal raw keys 都清除；JSON DTO 不含 raw object/entity IDs、文字名稱、時間戳、聊天或地理座標。

沒有 MapEffect / ActionEffect / EventIcon / ActionTimeline callback；因此 P2 clock、BrutalRain stack 命中計數、ArenaChanges.Active 尚不能確認。本場資料只作事後對照，不能直接觸發自動減傷或轉相。實際遊戲/GUI未驗證。
