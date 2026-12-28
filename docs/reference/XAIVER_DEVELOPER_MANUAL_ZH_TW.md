# XaiverRotation 專用開發參考手冊

> 適用於 [XaiverRotation](../../README.md) 的獨立 Dalamud API 15 插件。本手冊只說明本專案的程式、資料格式、操作與驗收。實際入口以對應提交的原始碼為準。

## 1. 專案範圍

XaiverRotation 內建 21 個標準戰鬥職業的 PvE 循環：4 坦克、4 治療、6 近戰、3 遠程物理、4 遠程魔法。自動與手動為**選敵模式**，不是兩套職業循環：手動跟隨玩家選取的敵人，自動只在符合條件的已交戰敵人中挑選；進戰初選或已確認之前的有效可見敵人死亡、消失、不可選取或仍選著但已超出職業最大射程時，才允許一次可見選取。保留有效選取；沒有確認失效而手動清空或切換選取時不強制改回，無合格候選時只等待。自動循環不主動開怪、不控制移動。練習模式只顯示建議，不送出技能。PvP 職業參考是獨立的唯讀路徑，不接上 PvE 循環或練習模式。

[21 職業清單與循環回歸](../PVE_ROTATION_AUDIT_076.md) · [PvP 職業參考](../PVP_ARCHITECTURE.md)

## 2. 開發環境與目錄

使用 .NET 10 SDK 及 Dalamud API 15 開發參考檔。插件專案為 [XaiverRotation.Dalamud.csproj](../../src/DalamudPlugin/XaiverRotation.Dalamud.csproj)，產出的插件是 `XaiverRotation.dll`。

| 位置 | 責任 |
| --- | --- |
| [src/DalamudPlugin](../../src/DalamudPlugin) | 讀取遊戲狀態、控制會話、原生技能驗證、介面、提交技能。 |
| [src/RotationEngine](../../src/RotationEngine) | 決策規則、充能／狀態／插技、可測試的起手與時間軸。 |
| [tests/RotationEngine.SmokeTests](../../tests/RotationEngine.SmokeTests) | 職業、資源、冷卻、時間軸及生命週期的離線回歸。 |
| [tests/distribution](../../tests/distribution) | 發布檔案與執行路徑的回歸檢查。 |
| [web](../../web) | 本機時間軸編輯器。 |

<a name="xaiver-rotation"></a>

## 3. 職業循環與 GCD／oGCD

`Plugin.OnFrameworkUpdate` 更新戰鬥與時間軸，再由 `CombatAutoRotation` 管理 PvE 會話。它依職業派送至坦克、治療、近戰、遠程物理及法系執行器；機工士有專用執行器，但不另成一套專案。選敵、職業規則與送出技能要分離：

1. **讀狀態**：記錄目前職業、等級同步、角色、區域、有效目標、量譜、連段狀態以及技能開關。已提交的動作不是已生效的 Buff；需要觀測時要等客戶端狀態確認。
2. **選候選**：分開單體／範圍、GCD／oGCD。優先處理已開始的連段、即將過期的已確認變招、資源溢出及爆發窗口。缺資料時走保守回退或等候，不猜技能列號。
3. **驗證與送出**：核對原生變招、技能等級、冷卻、充能、目標、距離和動畫鎖。一般插技最多兩次，短 GCD 依職業規則限為單插；不能因為排到高優先度就跳過原生就緒。原生不接受的技能不列入戰鬥紀錄。
4. **診斷**：區分「建議」、「客戶端已接受」和「實際命中」。技能 HUD／紀錄不會證明伺服器命中。

新規則優先寫成純決策，接收明確數值，回傳候選或原因，不直接讀取遊戲物件。可先用 [Xaiver 職業 JSON 格式](../XAIVER_PROFILE_FORMAT.md) 建立離線情境；離線 JSON 不會替換遊戲中的職能執行器。

<a name="xaiver-irotation"></a>

### 3.1 `IRotation`：職業決策介面的寫法

[21 職循環原始碼索引](../../src/RotationEngine/Jobs)：每職同一份 `Rotation.cs` 內分成 PvE 決策與 PvP 離線規則；[共用引擎](../../src/RotationEngine/XaiverRotationEngine.cs) 按職業 ID 載入已編譯的規則。遊戲送招仍由 PvE 適配器處理，PvP 只供離線演練。

[`IRotation`](../../src/DalamudPlugin/PvE/IRotation.cs) 是插件內部已接線的介面。[共用 PvE 控制器](../../src/DalamudPlugin/PvE/CombatAutoRotation.cs) 以它啟動、更新及停止內建的機工士、坦克、治療、近戰、遠程物理及法系執行器。它不是供外部 DLL 註冊的介面。

```csharp
internal interface IRotation
{
    string Status { get; }
    bool AllowsTargetless => false;
    bool Halted => false;
    bool Start(XaiverRotationActivation activation);
    void Update(IPlayerCharacter player, IBattleNpc? enemy);
    void Stop(string reason);
}
```

- `Start` 收到職業、單體／範圍、目標、是否為復活續接，以及戰鬥開始時間。執行器要清空舊的暫存與待送技能，不自己選敵或加入戰鬥。
- `Update` 只用目前遊戲狀態判定 GCD 與插技；控制器只在符合 PvE 會話條件時呼叫。治療職能可在缺敵時進行隊伍急救，其餘不執行。
- `Stop` 取消該執行器的會話；`Halted` 表示執行器發現風險要求停下。調整現有職業優先序時，直接在對應執行器或決策規則加回歸，不新增外掛載入點。
- [`IXaiverSemanticRotation`](../../src/RotationEngine/PvE/XaiverSemanticRotation.cs) 是機工士的離線決策介面。對同一份快照一次 `Evaluate`，讀取 `Gcd`、`FirstOffGcd`、`SecondOffGcd` 及推論原因，不會送遊戲技能。

以下是本專案類別的離線包裝範例，不依賴外部宿主：

```csharp
using XaiverRotation.Engine;

interface IOfflineRotation
{
    string Job { get; }
    XaiverSemanticRotationEvaluation Decide(XaiverMachinistState state);
}

sealed class MachinistRotationExample : IOfflineRotation
{
    private readonly IXaiverSemanticRotation rotation = new XaiverMachinistSemanticRotation();

    public string Job => rotation.Job;
    public XaiverSemanticRotationEvaluation Decide(XaiverMachinistState state) => rotation.Evaluate(state);
}
```

離線範例用 `IOfflineRotation` 避免與正式介面混淆。完整程式在 [RotationAndOpener](../examples/RotationAndOpener/Program.cs)。它用明確的模擬快照驗證「GCD 可用、沒有插技窗口」、「沒有目標」等情況。正式介面不強迫每個職業都使用機工士量譜；每職保留自己的即時判定。

<a id="xaiver-action-forms"></a>

### 3.2 `IRotation` 備註：技能形態、目標與 ID

`IRotation` 管的是職業執行器的生命週期，**不用另外替每個技能實作 `IRotation`**。寫 `Update` 或起手時，每個候選先標明四件事：**GCD／oGCD／道具、原技能與實際變招、作用目標、放行條件**。不把技能名稱或圖示當成判斷條件。

| 技能形態 | 在 Xaiver 的寫法 | 送出前還要確認 |
| --- | --- | --- |
| 一般 GCD（武器技、法術） | 內建循環回傳 GCD 候選；自動起手 JSON 寫在 `opener[]` 的 `gcd`、`actionId`、`gcdSeconds`。 | 原生公冷、技能自身冷卻／充能、連段、等級與同步。詠唱技能另判斷施法狀態，不因排到這格就強送。 |
| 短 GCD／狀態限定 GCD | 仍是 GCD，不是插技。例如烈焰彈用 `actionId: 36978`，起手格寫 `gcdSeconds: 1.5`。 | 需要實際超荷狀態；短格最多一個 oGCD。 |
| oGCD（能力） | 寫在該格的 `weaves[]`，填 `name`、`actionId`、`offsetSeconds`。例如雙將 `36979`、將死 `36980`。 | 原生能力就緒、充能、動畫鎖和下一個 GCD 的剩餘窗口。普通格最多兩插，並非保證兩插都能用。 |
| 倒數能力／詠唱預讀 | 對自己施放的倒數能力，例如整備，寫在 `countdown[]`；詠唱預讀另標 `precast: true`。 | 必須讀到有效原生倒數；預讀用當下的實際詠唱時間核對。瞬發攻擊不提前開怪。 |
| 道具（爆發藥） | 寫在 `countdown[]`，填 `itemId`；HQ 加 `hq: true`，不自行換算 HQ ID。這不是 GCD，也不算一般 oGCD。 | 只使用指定且支援的爆發藥，檢查品質、庫存、原生就緒和動作鎖。沒有就跳過，不換別的物品。 |
| 極限技、地面指定、指定個別隊友 | 不是自動起手 JSON 已支援的形態；不要當成一般能力硬填。 | 外掛式目標選項（焦點、滑鼠指向、目標的目標）也不是這個 JSON 的通用欄位；內建職業若已有專用支援，仍走各自的驗證路徑。 |

**作用目標和範圍形態要分開。** 自動起手以目前選定的敵人為預設；像整備、超荷、后型自走人偶等自身能力，在戰鬥格加 `self: true`。內建循環還要區分單體、目標中心範圍、自身中心範圍、前方扇形或直線，不能只用總敵人數判斷。命中範圍和作用目標不是同一件事；也不要把「對目前選定敵人」和「替玩家切換目標」混為一談。

**原技能 ID、當前變招 ID、狀態 ID 不可互換。** 機工士的迴轉飛鋸是 `25788`，變招掘地飛輪是 `36981`；掘地飛輪可用狀態 `3865` 只拿來讀 Buff，不能填 `actionId`。槍管加熱 `7414` 是自身 oGCD；同一按鈕變成全金屬爆發 `36982` 後，後者是傷害 GCD，不能放回 oGCD 格。

- **內建 `IRotation`**：從原按鈕呼叫 `GetAdjustedActionId`，只接收該步預期的形態；同時檢查技能開關、原生就緒和目標。見[機工士執行器的變招與提交路徑](../../src/DalamudPlugin/PvE/MachinistAutoRotation.cs)。
- **自動起手 JSON**：每步寫實際想放的技能 ID，例如掘地飛輪直接填 `36981`。解析器不會把 `25788` 猜成掘地飛輪，也不透過中、日、英文名稱查找技能。條件不符時就等候或跳過，不拿另一招替代。見[自動起手寫法](XAIVER_TIMELINE_OPENER_ZH_TW.md#automated-opener)及[時間軸執行器](../../src/DalamudPlugin/XaiverTimelineExecutor.cs)。

在機工士執行器內，判定「現在是不是掘地飛輪」可以這樣寫（`manager` 是已驗證非空的 `ActionManager*`）。這只是候選判定，不代替後面的原生就緒檢查：

```csharp
const uint chainSaw = 25788;
const uint excavator = 36981;
uint adjusted = manager->GetAdjustedActionId(chainSaw);
bool isExcavatorCandidate = adjusted == excavator && Plugin.AllowsSkill(chainSaw, adjusted);
```

以下是可放入 `opener` 陣列的**單格示例**；前一格應先安排迴轉飛鋸，不能把這一格單獨當成第一招：

```json
{
  "gcd": "掘地飛輪",
  "actionId": 36981,
  "gcdSeconds": 2.5,
  "weaves": [
    { "name": "后型自走人偶", "actionId": 16501, "offsetSeconds": 0.7, "self": true }
  ]
}
```

開發驗收至少覆蓋「原形態可用／預期變招可用／Buff 過期或等級同步導致變招不可用」、「普通雙插／短格拒絕第二插」及「道具缺貨」。**只有客戶端接受才推進成功步驟和計入已用插技；接受不等於已命中或已觸發 Buff。**

<a name="xaiver-controls"></a>

## 4. 指令與介面

`/xaiver` 開啟主視窗；快捷列巨集可使用 `/xaiver manual` 設為手動選敵、`/xaiver auto` 設為自動選敵，或 `/xaiver stop` 關閉。保留舊的 `/xaiver start`（手動）與 `/xaiver toggle`（啟停切換）。`/xaiver control` 開啟小型控制，`/xaiver float` 切換懸浮窗，`/xaiver hud` 只切換技能 HUD，`/xaiver timeline` 開啟時間軸，`/xaiver hotkeys` 開啟巨集頁。角色或環境不符時由會話檢查阻擋；不要從畫 UI 的函式送技能。

技能開關按職業儲存，不影響玩家手動施放。介面使用繁體中文；技能顯示採用[台版官網譯名](FFXIV_SKILL_NAMES_ZH_TW.md)，不改技能 ID 或執行鍵。升級時須保留既有指令和設定鍵。

「設定 → 顯示」的霧面與半透明外觀由 Xaiver 自行用 ImGui 繪製。半透明效果來自底色、邊框與高光的疊層，不擷取遊戲畫面，也沒有即時折射。安裝包不內附其他插件的元件、渲染器、著色器或素材；遊戲內仍須由 Dalamud API 15 載入，Dalamud 不包含在安裝 ZIP。

「設定 → 顯示」的底色濃度將 0–100 映射至有可讀性下限的半透明程度，不是把面板完全隱藏。明暗比較是介面內建樣本，不讀取遊戲畫面。調整半透明外觀時保留深淺配色、浮窗位置與使用者控制；跨場景的最終可讀性須實機確認。

<a name="xaiver-opener"></a>

### 插技檢查與技能提交分開

`XaiverWeaveBudget.Check` 讀取當下的公冷剩餘、插技次數、動畫鎖和技能鎖定時間，回傳可用或拒絕原因；既有 `CanWeave` 呼叫用同一套檢查。機工士的短公冷傷害插技保留獨立的較短窗口，仍不可雙插。先判定「窗口是否允許」，接著才由原生技能路徑確認技能是否可用、並在實際接受後更新插技次數。戰鬥狀態中的「窗口可用，本次未送出技能」不代表某個技能一定沒充能；它只確認時間條件足夠，沒有宣稱知道原生拒絕原因。

## 5. 起手與戰鬥生命週期

`XaiverCombatTimeline` 掌握觀測到的進入戰鬥邊緣；`XaiverInCombatOpener` 定義內建序列。以機工士為例，滿等單體可按空氣錨、鑽頭、迴轉飛鋸、掘地飛輪的條件路徑執行；已有符合條件的空氣錨狀態時可從鑽頭開始。只有進入戰鬥後前 5 秒內可進入流程，每場一次。切換目標不把未完成的序列帶過去；若原生無法進行，須有短等候上限或回到一般循環。起手獨立於電量、熱量、機器人與野火的即時判定，不是固定秒數照表送技能。這個內建工具序列目前只屬於機工士，非其他職業的行為承諾。

新增起手時，至少測試：準時進入、太晚啟動、失敗後回退、同場切換模式重啟、切敵和退戰後重新開始；不加入預拉或倒數排招。

### 5.1 用狀態寫起手，不用固定秒數排招

1. **進入戰鬥資格**：以現有 PvE 會話及原生狀態確認角色、職業、區域、目標與等級。機工士的 `BeginOpener` 先檢查單體、滿等、野火已就緒、熱量 0–30 與電量 0–20。
2. **一場只進入一次**：讀到合適的第一步後才呼叫 `TryClaimOpener`。以觀測到的進入戰鬥時間為準，同場不能二次領取，5 秒後就走一般循環。
3. **每次只處理目前步驟**：用該步驟的原生變招、距離、技能開關與就緒狀態驗證。原生接受才把進度交給 `AdvanceOpener`；不能把「候選存在」當作已施放。若預期變招還沒出現，現有掘地飛輪分支最多短等，超過就回一般循環。
4. **遇到變更就清掉**：切敵、退戰、死亡、換職、換區都不沿用舊起手。練習模式的提示與實際成功進度分開，不模擬開怪或倒數施放。

下面用假時間重播門檻與第一步。範例中的 `actionAccepted: true` 是**測試輸入**；正式循環不得用固定的 `true` 取代原生回傳值。

```csharp
var battle = new XaiverCombatTimeline();
battle.ObserveCombat(10, 50, inCombat: true, now: 10_000);

var step = XaiverMachinistLivePolicy.BeginOpener(
    level: 100, area: false, wildfireRecast: 0, heat: 0, battery: 0);

if (step != XaiverMachinistOpener.Done &&
    battle.TryClaimOpener(10, 50, now: 10_100))
{
    Console.WriteLine(XaiverInCombatOpener.Label(step)); // 空氣錨
    step = XaiverMachinistLivePolicy.AdvanceOpener(step, actionAccepted: true);
    Console.WriteLine(XaiverInCombatOpener.Label(step)); // 鑽頭
}
```

從專案根目錄執行：

```text
dotnet run --project docs/examples/RotationAndOpener
```

預期會顯示 `GCD=ContinueCombo`、沒有插技，並列出「空氣錨 → 鑽頭 → 迴轉飛鋸 → 掘地飛輪」。範例也會檢查同場二次起手被拒絕、超時回退、某步未被接受便停止，以及下一場重新判定。整段不連遊戲、不送按鍵。

### 5.2 復活銜接與團滅重設

- **個人倒下**：控制器立即停用執行器，丟棄舊的連段推測、結印或發牌請求，只保留原本選的自動／手動模式與會話身分；不在倒下時送技能。
- **同一場復活**：角色已復活且重新進入戰鬥後，必須還有同一場的證據。若倒下時本機戰鬥旗標曾掉落，須觀察到原敵人仍在與自己隊伍交戰，不能只看隊友在打別隻怪。新的執行器以 `Resuming=true` 起動，再讀原生冷卻、量譜和合法變招；機工士不再領取起手。
- **團滅**：由衛月的副本團滅事件停掉循環、清除戰鬥紀錄與本場覆寫；一般提示規劃仍保留，但要另行預備；只有原本啟用的同一自動起手規劃，才在復活、退戰及原生舊倒數結束後自動重新預備。若無法確認是原戰鬥達 10 秒，也採保守重設並提示重新啟動。不自動復活或重開戰鬥。

<a name="xaiver-timeline"></a>

## 6. Xaiver 時間軸

[時間軸起手寫法與職業範例](XAIVER_TIMELINE_OPENER_ZH_TW.md)：倒數用藥、手動預讀與進入戰鬥後的 GCD／oGCD 提示。另見[時間軸內的獨立起手](XAIVER_TIMELINE_OPENER_ZH_TW.md#independent-opener)，包含同一進入戰鬥零點與銜接一般循環的 JSON。

資料解析、遊戲觀測與播放分離。普通技能提示不會自動施放；明確開啟的[自動起手](XAIVER_TIMELINE_OPENER_ZH_TW.md#automated-opener)是獨立的受限執行路徑。白名單職業設定由使用者另外勾選，例如詩人歌長僅套用當場，離開戰鬥後還原。

以下是可直接匯入的 **Xaiver 編輯器 v1 JSON**：進入戰鬥 5 秒顯示文字提醒。

```json
{
  "schemaVersion": 1,
  "title": "Xaiver 測試軸",
  "durationSeconds": 10,
  "events": [
    {
      "id": "check-5",
      "name": "觀察第 5 秒的狀態",
      "startSeconds": 5,
      "durationSeconds": 1,
      "category": "manual"
    }
  ]
}
```

在「時間軸規劃」匯入檔案或貼上明文 JSON，在脫戰時預備下一場，進入 PvE 戰鬥後才開始。事件必須在時間軸的長度內；時間從實際觀測到的進入戰鬥起算，不是倒數。開發新節點時，在 `XaiverTimelineJobNodes` 加入型別、職業與驗證規則，禁止未知欄位被當成可執行指令。未指定來源的讀條同步只觀察目前選取的敵人；可用 `CastStart.NpcNameId` 加技能 ID 指定其他敵方 NPC；死亡、換職／換區等環境變更皆應停止，不補播很久以前的提示。

<a name="xaiver-verification"></a>

## 7. 測試、打包與驗收

```text
dotnet run --project tests/RotationEngine.SmokeTests
python -m unittest discover -s tests/distribution
node --test web/tests/*.test.mjs
dotnet build src/DalamudPlugin/XaiverRotation.Dalamud.csproj -c Release
```

Windows 可執行 [scripts/verify.ps1](../../scripts/verify.ps1)。循環變更要有單體、範圍、不同同步等級、沒有目標、資源上限、變招及爆發測試；時間軸則要測有效時刻、超界、未支援節點、停止和清除狀態。CI 通過且版本遞增才更新安裝來源；發布時核對提交、API 15、ZIP、雜湊和 `repo.json`。只改文件不發新安裝包。**國際服實際出招、延遲、團輔對齊及副本轉場另行驗收，不用 CI 結果代替。**

安裝方式與發布驗收流程請見[安裝及建置指南](../DALAMUD_PLUGIN.md)。
