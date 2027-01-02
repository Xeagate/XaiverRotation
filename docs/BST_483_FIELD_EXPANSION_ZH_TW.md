# 馴獸師野外循環擴充候選（.483 基準，未發布）
正式基準 249cd6c03e58cb79c9632c4538b86506eb68fc03、tree 1d0a72581dea5da36a7406840c393b30c267d00b。延續 .483 單插技/GCD回捲安全，不將限定職註冊成一般職，不開怪、不切換目標、不開放副本/Crucible、不捕獲、不替換使魔，不使用位移技。未操作玩家遊戲。

## 新增實際循環路線
1. 已取得的順時針反向連段：舊版只允許親和為空且主人 TP≥100 才用 Trick。現在本人 Volant/Rampant/Durant/Eldritch Heart 確存在、量譜親和一致、剩餘2.5–7.5秒、確定該直接單體使魔親和是下一順時針時，即使主人已花TP，仍可在合法單插技窗完成。自有狀態來源、時間、同一目標、使魔主人/目標、兩條原生 pet row、實際 Familiar TP≥100、技能權限/距離/視線/ready 於送前再驗。接受後等實際 Heart 改變，不重送；不推定 Natural Instinct 已增加。保留 Trick-first→自身斧技、基本連段；不猜測開新的 axe-first。
2. 非位移 Lv50 250TP 終結：既有全職業群體功能必須明示開啟（AutomaticAreaEnabled=true），原目標及至少3個實際已交戰敵人的中心在已知範圍內，沒有可能碰到非交戰者的hitbox，才可 Risen Fall 44932（Spinning Axe44888 精確 morph、目標圓6y）或 Calamity44933（Gale Axe44889、直線10y×3y）。Sunstrider選Calamity、Moonstalker選Risen，確實自有正面狀態/剩秒、原生TP250、精確父列/變招/等級/冷卻與權限、同一選中目標射程和ready；若手動累積滿TP且沒有任何親和半環，可用已合法非位移終結恢復循環，但不稱Universality。最後再取樣，群體設定、目標或範圍異常則不送。
3. Lv50 3層 Mastered Rally：實際TP0、Mastered3、已取得可確認Sun/Moon一半，反方向非移動終結的原始父列與獨立recast/剩秒/輪廓可證趕上，才用Rally。送後只認實際TP250及native morph，不預扣或預知。只在確定合法群體輪廓的Lv50路線保留部分Mastered，既有單體/低等級 Rally 不改。
4. 直接單體 Trick 10→15物種：新增 diremite8(45187/44949)、wespe10(45187/44953)、slime17(49689/44967)、bat19(49689/44971)、cobra42(45187/45017)。雙來源單體、無位移、選中交戰目標；具名tooltip核對 diremite/wespe/cobra=毒、slime/bat=吸收主人HP。原生 generic類別1/named類別3、非玩家技能、效範圍0、無地面或位移、實際兩種距離/視線檢查。餘35種還未驗證，保持手動。
5. Tempered Release 獨立本場明示權限：僅2個確證具名直接單體非位移（apkallu24/Regurgitate44982，colibri32/Pecking Flurry44998）。真實自己One with Nature4601正面狀態、未見Lingering Vantage4614、同一使魔/目標、根44890→命令47092實際變招與技能權限/原生ready/射程。與手動Borrow共用Nature，舊命令不打開；/xaiver limited pilot release 或 /xaiver limited pilot pets release 才明示允許。接受後等Nature消失，保留Trick/Rally/已取得親和優先。限定職頁有本場召喚/Release核選、合法啟用及限定職專用停止；共用群體開關通過原集中寫入路徑，無額外擴權。

## 仍不完整且不可冒稱驗收
- 不使用位移Brutal Rage44930/Hawkish Talons44931；群體未明示開啟或少於3個真的目標，仍不自動用任何250TP範圍終結，單體滿TP限制保留。無可靠的原生InstinctualComboState值/事件釋義，故只依實際CurrentAffinity、唯一自有正面狀態、TP/堆疊及確切變招，不把未知旗標推成半環或完成。
- 其他35種使魔 Trick、其餘48種 Tempered Release、Borrow/Kinship、Parting Blow、換獸、捕獲、養成、特殊Crucible及副本仍需分開驗證。現有使魔判斷為已配置ActiveBattlehorn與自己活著同目標的使魔，不能宣稱所有種族與命中解析均已實機確認。
- 下一步需用戶允許的匿名實機資料：實際target cohort、原生接受與實際命中、玩家/使魔TP實扣、Mastered/Natural、CurrentAffinity與半環/變招ID、寵物延遲、Nature消耗與手動Borrow。不用離線mock取代實機。

## 參照與驗證
[官方職業指南](https://na.finalfantasyxiv.com/jobguide/beastmaster/)／[7.56更新](https://na.finalfantasyxiv.com/lodestone/topics/detail/a8a526ad64db45c8ca8d1c7fdcce8a5eedaa18bc/)；Action blob 515b673829eedcefb61a2f1a9439393c9890ae5a、ActionTransient a89cfb6dd8cd998931a7c04b0e813a5c01c7d049、XBMPet 9afba4664212548d603de6605674b9bffe5eab18、Pet 940da2f1bed95a5498fc98d19635e2f680b7c386、Status實際欄4599/4600/4601/4614/4643。現行RSR BST_Reborn.cs blob 9fbfb4952653f4eba6a21a646063dd71e8a291db、BeastmasterRotation.cs blob 9b751d8a04ef1815ed5eeee14f8a6166d0819f7c 僅獨立行為對照，未複製程式。
tests/NativeLimitedBeastWeave.SmokeTests/run.py 直接執行實際 native helper、pilot Ready/選擇/送技及精確使魔表截取；--before-expansion 用本地 .483實際路徑/舊物種表對照。另完整引擎、分發；正式API15仍待候選CI。
