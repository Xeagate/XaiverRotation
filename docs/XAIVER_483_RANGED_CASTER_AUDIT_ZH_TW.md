# .483 遠程物理／法系七職業獨立查核

基準：`249cd6c03e58cb79c9632c4538b86506eb68fc03`。本紀錄是針對該提交的離線原始碼與原生介面模擬查核，不代表正式發行、實際命中、完整戰鬥或效能最佳化已驗收。

## 實際資料與驗收範圍

本次於查核時重新讀取 [AEAssist](https://github.com/AEAssistDev/AEAssist/tree/ee97472ec1d6634453877d11a0565208fbd605e1) 與 [RSR](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/tree/e02e7bb69403d176d42e29382df847e0eb1a7ea7) 預設主線各職實際規則檔，共 21 個 blob（AE 的 GCD／oGCD 各一份，RSR 的 Reborn 各一份）。並對照本專案原生 row、等級、技能開關、目標／範圍、共同 GCD、插技和確認收據。上游預測與本專案安全策略不同，不能把策略差異直接計為缺陷。

| 職業 | 上游比較重點 | 本次 .483 實測證據與限制 |
|---|---|---|
| 吟遊詩人 | Hawk／Barrage、詩歌循環、Iron Jaws、Apex／Encore、共享充能 | 實際 native queue 與舞者共 256/256；核心 Hawk/Barrage 256 狀態及 8 個相連選擇。此次追加同一原生收據的四次相連 GCD 觀測（下述）。歌與 120 秒策略已查對狀態及既有模型，未取得完整實戰軸。 |
| 機工士 | Air Anchor／Drill 工具期限、Wildfire／Hypercharge 配對、連擊、Heat／Battery／Queen | 保留 .481 既有兩項修正；實際選擇路線 1192/1192、低等熱能 73/73、Clean Shot 63/63、Reassemble 路線 8/8、原生充能證明。核心 8／12／14 分鐘 Queen 溢電與 10 分鐘近爆發軌跡通過；模型不是實際戰鬥紀錄。 |
| 舞者 | 標準／技巧舞步、SaberDance、Flourish、扇舞、爆發時序 | 同前述 native 256/256；核心獨立 60 秒開關 768/768、9 種 Saber 門檻、技巧舞步兩種準備路線與短 GCD；追加五次相連 GCD 觀測。未驗真實舞伴／傷害接受。 |
| 黑魔道士 | AF/UI、三連／瞬發、Thunder、Polyglot、Manafont／轉換 | Lv100 群攻冰相 923/923、AF1 123 原生條件＋372 實際路線、Polyglot 28/28、Capped Thunder 33/33、低 MP 回復及最終原生確認。保持使用者三目標門檻與既有 .479 修正，非完整單場連續施法／魔力實錄。 |
| 召喚士 | 寶石獸、Demi／三蠻神與各 rank、Ruin IV、Searing Light／Flash、Aetherflow | 實際 case27 原始選擇器，任務 53/54/57/58/59/60/70、寵物、原生 morph、移動、Favor／拒絕與級別測試；Flash 18/18、寵物觀測／設定測試 19/19。各階段來自模擬觀測，不是伺服器實際寵物動作紀錄。 |
| 赤魔道士 | Grand Impact、雙詠唱／Acceleration、Manafication、魔法劍與終結技 | 實際 classless priority 路線 31/31、Engagement 42/42、核心 Acceleration 1920＋640；保留先前修正的近戰完成、位移／目標、原生拒絕與同一佇列守門。未取得完整魔元戰鬥軌跡。 |
| 繪靈法師 | Starry Muse、調色、畫布／繪靈、Hammer、Rainbow／漆量 | 既有 RainbowCap 29/29 與 QuickHammer 29/29；新查核發現一項獨立手尾優先順序缺陷（見下）。繪圖完整素材、全場 burst 時序仍需實戰驗收。 |

交叉驗證：2200/2200 控制情境；4200 等級／任務群攻門檻，84 次同範圍失去目標及 84 次恢復，及 21 職業 native 目標消失／群攻 entry point。28 個針對上述職業及共用守門的既有 CI 命令均完成：首次核心建置在雲端出現未具體列錯的失敗，串行重建執行全核心測試返回 0；其餘 27 個命令返回 0。

## 本提交新增的測試（無正式程式變更）

沿用既有 CI 的 `python3 tests/NativeRangedGcdQueue.SmokeTests/run.py dotnet`，不再建重複 CI 步驟。以同一個模擬角色、目標、ActionManager 和真實 `XaiverOrdinaryGcdQueueReceipt`，逐次推進可觀測 GCD：

- BRD：Burst Shot → Refulgent Arrow → Burst Shot → Refulgent Arrow。
- DNC：Cascade → Fountain → Reverse Cascade → Cascade → Fountain。

9 個連續 GCD 觀測 × 4 驗證（新循環收據重設、正確 row、原生 preflight 許可、同循環重複被拒絕），新增 36 項。本組由 256/256 擴至 292/292。取樣的是原始 adapter 的真實選擇與共享佇列方法；模擬客戶端提供狀態遞進，沒有假裝伺服器已接受或命中。

## 另案候選（**不含於本提交**）

`6a1a9bdaae5f08d0dc43a6cdcf7cc3fa24feecec` 在同一 .483 基準確認 PCT 八個無職業標記的色彩 morph 共同一項問題：自己有 Inspiration 且 Starry/Hyperphantasia 即將進入既有優先級窗口時，實際 native-ready 選擇合法色彩接續，提前 GCD 狀態卻選 Hammer Stamp。原版 27/27 明確重現，候選 36/36，既有 RainbowCap／QuickHammer 各 29/29，完整 distribution 746/746。候選只暫留至真正原生可用時重新評估，不增加任何提前送技權限。此證據是優先順序不一致，不是測得 Hyperphantasia 或 DPS 損失。未發現第二項有充分舊版失敗證據的新問題，不將未證實項或上游風格差異湊成缺陷數。

## 上游實際 blob（依職業列 AE GCD／AE oGCD／RSR）

| 職 | AE GCD | AE oGCD | RSR Reborn |
|---|---|---|---|
| BRD | `a257d32eabca6ad81cacd34e9725a00d9312a7c5` | `d90d2fae11c84fcff4ab6d1d4fc38362882fed99` | `1cbadb0d0bf274afca620352bb90d49f0054a41f` |
| MCH | `212fbd065dab86dd2b2adc86995c2c1b3784376c` | `83c983ee1adde52ef544e8084e4d280fd4ac8da5` | `2823525a07129deb549f0c248e9325586685df6c` |
| DNC | `6ccf17b7d4f88e6ef803f3a55c455f7fe96e37d2` | `6d75e3b8cf93d9e416eaa64ad9426f265af57adf` | `c9eb60a0fa27b41ae578aeea0b1503cd1c908661` |
| BLM | `af33f2a7ef466d374ebd53ce18773cd3a9bf98ec` | `f6136fafd49f8012f40b20866d3c70fd642fe6f1` | `edbbabb558537cd359a04a5e37d718761925756c` |
| SMN | `1806148d0b2185b79147cb04f4130c969c763a7d` | `3debb392957a33721693d4547fabda174becc084` | `7cca5ed871ba866fd5c4b3ed0c768a61f4b2c676` |
| RDM | `94d7eca9c2d9882d54cf87d72b060589c002f770` | `72649bc246fd478e40242256c76c6be226134545` | `36fa6f88262f5bbe50b32f4cfc1819e9b181ed63` |
| PCT | `fa101772e31403d1aa7aedaf865661a84a1daf77` | `93007a63c685233b569c3c3caff3bf2fe715923f` | `a2a14404233dcad56084b8406f28ecb1117aa5a2` |
