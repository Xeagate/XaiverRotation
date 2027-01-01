# Xaiver Rotation

**繁體中文職業循環、戰鬥控制與時間軸**

Xaiver Rotation 是適用於 Final Fantasy XIV 的獨立 Dalamud API 15 插件，提供 21 個一般戰鬥職業的 PvE 技能循環與職業專屬設定，並整合戰技懸浮窗、自動減傷、時間軸規劃與離線循環演練。

## 本版本授權及完整原始碼

自 0.1.461 起，原版四款戰鬥色帶及六款開戰倒數整合在同一插件，整合散布版本採 [GNU AGPL-3.0](LICENSE)；先前獨立的 Xaiver MIT 程式碼與原授權聲明保留於 [原 MIT 授權](LICENSE-MIT-XAIVER.txt)，其他元件與字型各依原授權。這並非刪除原有 MIT 權利或作者聲明。

完整對應原始碼與安裝包位於相同版本目錄，無須付費或另行申請；[0.1.463.0 對應原始碼](https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/0.1.463.0/XaiverRotation-CorrespondingSource.zip) 於正式發布時同步提供。發布前的候選分支本身已包含完整對應原始碼。安裝包內的授權、作者、來源和修改說明另見 [內建視覺授權說明](BUILT-IN-VISUALS-NOTICE.md)。

## 主要功能

- **職業循環**：各職業的技能優先順序、資源、能力技及爆發安排；個別技能與功能可開關。
- **戰鬥控制**：手動或自動目標模式、戰技懸浮窗、熱鍵與技能提示。
- **防禦支援**：獨立的坦克自動無敵、各職業自動團減及死刑預判；支援與 Xaiver B.M.R 的預測資料協作。
- **時間軸**：起手與副本時間軸規劃、編輯、提示及戰鬥紀錄。
- **練習工具**：離線 PvE 循環演練、PvP 情境演練與唯讀職業參考。不在 PvP 自動執行技能；不支援特殊職業。

**驗收狀態：** 各版本的編譯、離線測試與分發驗證以正式發布紀錄為準。國際服實機與各副本的驗收仍持續進行。

**0.1.432 變更說明：** 以獨立原生團傷來源保留合法團減，並補強暗黑騎士傷殘的精確遠距備援。四坦普通四人副本使用原減傷權限及可逐職設定的拉怪預防型減傷，預設2敵／100% HP，仍須同一敵群連續原生 HP 下降證據；不宣稱等價於 RSR 的玩家攻擊歷史。武僧單木人超過 5 米未使用萬象鬥氣圈的實戰回饋尚未重現；5–10 米離線原生連結測試已涵蓋，新增匿名判定紀錄供實戰釐清，不宣稱已修復該現象。插件作者欄改為 `Xaiver｜Maintained by Xiaoye`，原著作權、致謝、授權及品牌不變。

## English documentation

Xaiver Rotation is a standalone Final Fantasy XIV plugin for Dalamud API 15 with PvE combat rotations, per-job controls, defensive options, timeline planning and offline practice for all 21 standard combat jobs. PvP tools are offline or read-only. In-game verification is ongoing.

## Supported jobs

| Role | Jobs |
| --- | --- |
| Tank (4) | Paladin (PLD), Warrior (WAR), Dark Knight (DRK), Gunbreaker (GNB) |
| Healer (4) | White Mage (WHM), Scholar (SCH), Astrologian (AST), Sage (SGE) |
| Melee DPS (6) | Monk (MNK), Dragoon (DRG), Ninja (NIN), Samurai (SAM), Reaper (RPR), Viper (VPR) |
| Physical ranged DPS (3) | Bard (BRD), Machinist (MCH), Dancer (DNC) |
| Magical ranged DPS (4) | Black Mage (BLM), Summoner (SMN), Red Mage (RDM), Pictomancer (PCT) |

See the [21-job review and in-game test checklist](docs/XAIVER_21_JOB_REVIEW_ZH_TW.md) for known verification gaps.

## Install and update in game

1. Open `/xlsettings`. Under **Experimental → Custom Plugin Repositories**, add and save this URL:

   ```text
   https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/repo.json
   ```
2. Open `/xlplugins`, search for **XaiverRotation**, and install it.
3. Use the same window for updates. You do not need to replace the ZIP manually.

[Current release and build record](https://github.com/Xeagate/XaiverRotation/blob/plugin-dist/latest.json) · [Installation and build guide](docs/DALAMUD_PLUGIN.md)

## In-game controls

| Command or setting | Purpose |
| --- | --- |
| `/xaiver` | Open the main window. Choose job presets, single-target or AoE mode, and individual action toggles. |
| `/xaiver manual` | Select Manual mode and follow your selected target. The legacy `/xaiver start` command remains an alias. |
| `/xaiver auto` | Select Auto mode using the current job's targeting preference. |
| `/xaiver toggle` | Toggle the rotation. Manual targeting follows your selected target; Auto selects an eligible enemy already in combat. Selecting a mode out of combat does not initiate combat. |
| `/xaiver control`, `/xaiver float` | Open the compact control panel or toggle the floating controls. |
| `/xaiver hotkeys` | Open the hotbar macro page, with Start and Stop controls and copyable commands. |
| `/xaiver hud` | Toggle the action HUD. It does not start the rotation. |
| `/xaiver timeline` | Open timeline planning, opener preview, and the combat log. Ordinary timeline nodes display cues only. Native timelines that explicitly define and arm an executable opener can submit native actions. |
| **Job Rotation Solver** | Open the [offline solver and read-only PvP reference](docs/reference/XAIVER_PVP_PRACTICE_ZH_TW.md) from the sidebar or the selected job’s offline workspace. Includes PvE rotation, PvP practice, and the PvP job reference. None submits game actions. |
| **Settings → General / Auto & Target** | Set experimental manual PvE macro queueing under General. Configure practice mode, target priority and automatic True North under Auto & Target. The last option lets an eligible manually pressed /ac use the normal game queue without another plugin. Leave other macro queue modules off. It does not chain actions, shorten locks, or change /xaiver toggle. |
| **Settings → Display** | Choose a color scheme and a self-drawn opaque or translucent appearance. Translucency is a visual style, not live scene refraction. |
| **Job & Rotation → Bard → Job Configuration** | Configure how long to stay in each song before switching. |
| `/xaiver jobs`, `/xaiver options` | Open role-based job and plugin settings. Per-job changes can override the auto-target priority and melee True North defaults. Job Configuration can open a separate floating panel for the current job’s burst, interrupt, and self-protection settings. |

## Development and offline tools

[Rotation diagnostics and timeline record export](docs/XAIVER_DIAGNOSTICS_AND_EXPORT_ZH_TW.md) · [Timeline execution comparison](docs/XAIVER_TIMELINE_INSPECTION_ZH_TW.md) · [Scoped cast anchors](docs/XAIVER_TIMELINE_RUNTIME.md) · [PTL diagnostics, templates and job combat options](docs/XAIVER_PTL_AND_COMBAT_OPTIONS_ZH_TW.md) · [Next action HUD and post-combat stop](docs/XAIVER_NEXT_ACTION_AND_POST_COMBAT_ZH_TW.md) · [Presentation and timeline display](docs/XAIVER_PRESENTATION_OPTIONS_ZH_TW.md) · [System options](docs/XAIVER_SYSTEM_OPTIONS_ZH_TW.md) · [Job and plugin options](docs/XAIVER_JOB_AND_PLUGIN_OPTIONS_ZH_TW.md) · [Manual skill macro queue](docs/XAIVER_MANUAL_MACRO_QUEUE_ZH_TW.md) (Traditional Chinese).

### Rotation source by job

Open the [21-job source index](src/RotationEngine/Jobs). Jobs are grouped into Tank, Melee, Physical Ranged, Magical Ranged, and Healer. Each job folder contains one `Rotation.cs` with separate PvE and PvP regions. The [shared rotation engine](src/RotationEngine/XaiverRotationEngine.cs) loads those compiled job bindings; the installation does not require external rule files. PvP rules are for offline practice only.

- **PvE:** [Shared decision engine](src/RotationEngine/PvE) · [Dalamud rotation adapters](src/DalamudPlugin/PvE)
- **PvP:** [Offline simulator and action catalog](src/RotationEngine/PvP) · [Read-only job reference and offline practice panels](src/DalamudPlugin/PvP)

The [XaiverRotation developer manual](docs/reference/XAIVER_DEVELOPER_MANUAL_ZH_TW.md) documents the architecture, timeline, and verification in Traditional Chinese. See the [installation and build guide](docs/DALAMUD_PLUGIN.md) for setup.

- **Xaiver Timeline Editor:** Open it from the plugin’s Timeline Planning tab or use the local browser editor. See the [Traditional Chinese guide](docs/reference/XAIVER_PR_TIMELINE_EDITOR_ZH_TW.md) and [importable PR example](docs/examples/timeline/xaiver-pr-cast-sync.json).
- **In-game timeline editor:** Open **Xaiver時間軸 → 時間軸編輯** to edit and validate PTL drafts or native openers without opening a browser. Applying a validated draft never arms it.
- **Optional offline web editor (development):** Run [start-timeline.cmd](scripts/start-timeline.cmd) on Windows, or run `node web/server.mjs` and open [the local editor](http://127.0.0.1:4173/ptl.html).
- **Machinist test bench:** Run [start-mch-testbench.cmd](scripts/start-mch-testbench.cmd) or `dotnet run --project tools/MchTestBench` to replay Machinist burst and resource scenarios. This is a dedicated test tool, not the scope of the plugin.
- **Build and regression:** Use the .NET 10 SDK and [Dalamud API 15 setup](docs/DALAMUD_PLUGIN.md). On Windows, run `.\scripts\verify.ps1`. See [GitHub Actions](https://github.com/Xeagate/XaiverRotation/actions) for checks, including the [Chromium editor regression](docs/XAIVER_PTL_AND_COMBAT_OPTIONS_ZH_TW.md#ptl-browser-regression).

### Standalone project, host requirements

XaiverRotation ships its own plugin and rotation engine; it does not require another combat plugin. The release includes `XaiverRotation.dll`, `RotationEngine.dll`, and Xaiver's manifest, icon, and license. **Dalamud API 15 is still required** to load the plugin in game. The .NET SDK and Node.js are development tools, not extra plugin dependencies. The standalone offline editor and .NET rotation tests do not load the Dalamud game host.

See the [dependency and provenance notes](docs/XAIVER_PROJECT_INDEPENDENCE_ZH_TW.md). The combined release is [AGPL-3.0 licensed](LICENSE); earlier separately licensed Xaiver MIT material retains its [original MIT license](LICENSE-MIT-XAIVER.txt). XaiverRotation is not affiliated with Square Enix.
