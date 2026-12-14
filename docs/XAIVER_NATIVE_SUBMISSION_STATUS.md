# Xaiver：跨副本本人狀態施放限制

一般 PvE 副本與高難可共用的只是遊戲已定義的技能類別限制。比對 RSR 7.5.8.22 的 [BasicCheck](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/3ed2d390f2e6a80b8c7251f0f2a04a820a3f23a3/RotationSolver/Engine/Actions/ActionBasicInfo.cs#L431-L451)，另以固定遊戲資料表 [Status](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv) 與 [ActionCategory](https://github.com/xivapi/ffxiv-datamining/blob/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/ActionCategory.csv) 核對 5／6／7／620 與類別。

只有當前 PvE 副本、進戰、本人活著、本人狀態有效、且實際調整後的技能類別確認時，阻擋 Xaiver 自己這一次的新送出：沉默只擋魔法，封戰技只擋戰技，失憶只擋能力技。既有原生可用性仍生效；不替未知類別、舊資料、特殊動作或異常倒數做推測。選取敵人或觀察他人狀態不會關閉本人技能。

AE、RSR、BMR 與自訂名單均不直接觸發此閘門。綁足、動靜劍、禁詠唱機制、炸彈、死亡與斷線不是同一套規則。此變更不取消已詠唱技能，不送解除、不選目標、不操作移動、不控制其他插件、不改手動輸入或練習預覽。每次重新檢查本人當前狀態，不儲存延後送出的請求或上一輪標記；原循環和時間軸的本來時效照舊。

尚未進遊戲；以腳本及精確 CI 驗證各類互斥及異常倒數、非本人、無關 ID 的不觸發。
