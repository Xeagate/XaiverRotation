# XaiverRotation 的獨立性與依賴範圍

- **遊戲內：** Xaiver 自行維護 Dalamud 插件、循環引擎、PvE 接線、PvP 離線模型、時間軸及介面。遊戲內版需要 FFXIV 與 Dalamud API 15。沒有其他戰鬥插件的專案參考或必要載入步驟，也不包裝其他插件的 DLL。
- **本機開發：** .NET 10 用於編譯和循環測試；Node.js 用於本機時間軸編輯器和網頁測試。只有插件專案使用 Dalamud 開發 SDK；循環引擎、離線測試和測試台不啟動遊戲宿主。
- **資料：** 插件以遊戲原生技能資料判定技能 ID、職業及就緒狀態。官方職業指南是核對依據，不是執行期依賴。開發用的[機工士資料匯入工具](GLOBAL_MCH_ACTION_DATA_GATE.md)是可選的資料準備步驟，不是遊戲版啟動流程。PTL 相容匯入只讀取資料，不載入或呼叫來源插件。
- **發布：** 安裝包應只有 Xaiver 插件及循環引擎兩個 DLL、插件資訊、圖示與授權文件，可另包含偵錯符號及 .NET 依賴描述。[發布紀錄](https://github.com/Xeagate/XaiverRotation/blob/plugin-dist/latest.json)記錄對應原始碼版本及雜湊。
- **品牌與字型：** 遊戲內和插件清單的品牌使用 Xaiver，插件識別仍為 `XaiverRotation`。繁體中文字型取自 Dalamud 提供的字型資源，Xaiver 不在安裝包內另行散布字型檔。品牌名稱與著作權聲明用途不同；維護介面或套件品牌時，不得移除依法或依授權須保留的聲明。
- **授權與歷史：** [LICENSE](../LICENSE) 隨套件保留。專案 Git 歷史保留早期的比較依據；舊版巡檢文件中的攻略連結只供核對當時的測試背景。上述檢查不等同於對所有歷史提交的完整程式碼來源鑑定。若日後加入外部素材或程式，必須先核對授權，並保留必要的聲明。

目前的規則與驗收見[全職業 PvE 巡檢](XAIVER_21_JOB_REVIEW_ZH_TW.md)、[PvP 離線架構](XAIVER_PVP_ARCHITECTURE_ZH_TW.md)與[指令生命週期](reference/XAIVER_COMMAND_LIFECYCLE_ZH_TW.md)。

離線回歸可用 `dotnet run --project tests/RotationEngine.SmokeTests`、`python3 -m unittest discover -s tests/distribution` 和 `node --test web/tests/*.test.mjs`。Windows 實際套件建置見[建置說明](DALAMUD_PLUGIN.md)。
