# 通用減傷：敵方技能 ID 來源與分類（候選）

文文指定日常一般副本也能使用；採用數字 Action ID（AID），不依技能名稱、語言或當前所選敵人名稱。分類只代表候選，不能單獨授權施放。

## 固定來源與比對

- RSR 7.5.8.30，commit [299c6d0](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/299c6d0deacff321f6113c1be956de309f42911d/RotationSolver/Engine/Data/Resources/ActionLists.cs)：死刑31、範圍850 個唯一 AID（不是全副本機制資料庫）。
- AE 資源固定版 [TankDeathSentence.json](https://github.com/aeassist-acr/Resource/blob/d5313f30df88570497d564714abc733a37daf565/TankDeathSentence.json)，Git blob SHA1 744fcf504deaa24eaf5efce60c4515e1fb588e29 核對相符、599 個唯一正整數，包含全部31個 RSR 死刑 AID。
- AE 同版 [AoeActions.json](https://github.com/aeassist-acr/Resource/blob/d5313f30df88570497d564714abc733a37daf565/AoeActions.json)，Git blob SHA1 13577281b650fa1d2f5f19db30764828977d3fb4、2015 個唯一 AID；與 RSR 範圍清單重疊833個。它包含範圍傷害，**不等於全體必吃傷害**，不整包納入自動團減。
- 分類衝突 AID：24522、30710、33077、36093、36384、41138。同時屬 AE 死刑及 RSR 範圍，沒有足夠證據直接分類，兩個自動分類都排除（不影響玩家手動操作）。結果為 593 個死刑候選、844 個範圍候選、6 個歧義候選。
- 絕巴哈的 9897、9910、9941 由原本專用的 phase/actor/recipient 驗證軸處理，不加入通用目錄。UI 編輯的參考清單也不改成自動授權，不從本機 RSR/AE 設定、網路或可變動名單在戰鬥時載入。

## RSR 行為差異

[StateUpdater](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/299c6d0deacff321f6113c1be956de309f42911d/RotationSolver/Updaters/StateUpdater.cs#L165-L266) 分離團減與單體減傷，亦依實際多怪仇恨/血量處理日常；[BossMod 設定](https://github.com/FFXIV-CombatReborn/RotationSolverReborn/blob/299c6d0deacff321f6113c1be956de309f42911d/RotationSolver/Configuration/Configs.CombatAndTarget.cs#L590-L616) 讀取 BMR 時預設團傷提前5秒、死刑提前3秒，僅使用有效倒數。不複製 RSR 以 CastTarget==Target 當死刑的寬鬆條件；不將任何未知單體讀條猜成高傷害。

日常一般怪多靠實際近身仇恨與血量；無 BMR 時仍需可驗證的敵方讀條、AID、受擊對象等證據。團傷分類候選需透過可信全體判斷，不能單以範圍 AID 判定「全隊命中」。自動減傷候選與既有手動和專用時間軸隔離。未取得實戰資料，不聲稱整份 AID 已在每個副本實測。
