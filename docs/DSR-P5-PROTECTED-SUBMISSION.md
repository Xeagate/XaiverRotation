# 絕龍詩 P5 受保護執行（封閉測試）

此草稿將既有 DSR 實戰觀察接到共同的 `RequireObservedBoss: true` 佇列／強制施放判定，僅允許 P5 托爾丹實際讀條 27526。需玩家以正確副本／職業在脫戰時明確預備，並允許本場時間軸送出；不是預設開啟的循環。未驗過遊戲內管理器或實戰。

1. 先實際觀察並鎖定左右雙眼、該階段邪龍（0x3147），同一三個身分都收到正向 IsDead 才認救援段。
2. 先見到可選取的救援槍，確認同一實體 IsDead 並看見 P5 托爾丹可選取。單純缺資料、物件消失或同名讀條不補猜成死亡。若看見正向檢查點回來，該段失敗不放。
3. 確認的救援過場可保留唯讀狀態；沒有戰鬥或在過場時不送技能，90 秒只用於停止失去戰鬥訊號的觀察，不補推進。
4. 每筆實際佇列繫於當場、本人、階段、唯一活王及該次攻擊窗口。已排隊後失去王、換目標、出 P5、倒下、團滅或樣本過期均不得補放。
5. 這是正向資料模式，不完整涵蓋可能僅消失沒有可觀察屍體的實機情況；不保證完整 P1–P7 軸，沒有拿 FFLogs 秒數代替可選取。

判定參考固定 [PR DSW2](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaEncounter.DSW2.cs#L525-L566) 與 [PR P5 27526](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/Presets/Raids/EndwalkerUltimate/BozjaDelubrumTimeline.EndwalkerUltimate.cs#L777-L787)。草稿不發行。
