# 低等黑魔群體缺魔恢復（隔離候選）

基準：正式 0.1.448.0 d497e9f8279ba7dde36c491746fe3f9155cdae33，tree bef1f5054a0315f2245079c6539eb1620cd02cec。

來源：[官方黑魔職業指南](https://na.finalfantasyxiv.com/jobguide/blackmage/)、[AE PR #347](https://github.com/AEAssistDev/AEAssist/pull/347) 的 BlackMageLevelSyncRecoveryTests、原生 CasterAutoRotation 以及本專案固定 Action identity。官方職業說明採 Lv100 tooltip，不可直接視為低同步效果；35級 Aspect Mastery III 與 AE 低等同步測試明確區分冰火層數轉換。冰結術 Lv1/400 MP、冰凍 Lv12/800 MP、烈炎 Lv18/1500 MP，異屬性在現有元素時可免費施放，而低於35級由 AF 使用冰凍可能只清除 AF，不會立即進入冰。Transpose 為 Lv4 瞬發自體能力，Manafont Lv30 職業任務。

原 .448 群體路徑把冰凍「已解鎖」視為能進冰，因此 AF MP<800 不符合星極移轉的既有選擇條件；同時一般 GCD 真空閒時不能選 oGCD。本文不宣稱曾取得實機原生記錄，也不將 AE 模擬數值當本機事件。

本候選僅在實戰群體模式、Lv18–34、AF且非UI、MP<800、本人/目標有效時；先嘗試已學會且原生可用的 Manafont，再 Transpose。保留真公冷可插技或公冷已完全空閒兩種時機；提前 GCD 佇列不送能力，只保留下一合法空檔。兩列身份、解鎖、開關、原生冷卻與狀態、自身、動畫鎖及 GCD clock 均須確認；沿用同一實際送技入口。若已提交需等待真實相位或 MP，Manafont 保留600ms、Transpose 1200ms；已接受冰系進出相位 GCD 為實際調整詠唱加有界1700ms（包括早期佇列移交、相位觀測），觀察 AF 消失即清除。真實 native 拒絕僅短回退500ms後重試，現有正常技能退路保留，不憑推測修改 MP/相位。

中高等、單體、UI既有策略、neutral當前可用冰系 fallback、其他職、原生團減與個人減傷、各安全開關不改。AE #354 屬獨立移動機制/分攤安全落點，未導入。

測試：NativeBlmLowAoeRecovery 直接連結規則和原生 readiness；run-route.py 抽取實際 CasterAutoRotation 低等候選與最終重查區塊，通過合成 actor/target/技能、邊界、真空閒/合法插技/佇列拒絕、既有 Manafont 等待。原有完整 SMN selector regression、核心分流、發行檢查及 CI API15 建置分別驗證。未啟動遊戲，未取得實戰資料；不可據此稱實戰完成。
