# XaiverRotation: install and build

XaiverRotation is an independent Dalamud API 15 plugin. It covers all 21 standard combat jobs for PvE; PvP job reference is read-only and limited jobs are not supported. The in-game interface is Traditional Chinese.

## Install and update

1. Open `/xlsettings` → **Experimental → Custom Plugin Repositories** and add:
   ```text
   https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/repo.json
   ```
2. Open `/xlplugins`, search for **XaiverRotation**, and install it. Use the same window for future updates.
3. If you had a local development DLL enabled, disable that entry first to avoid loading two copies.

[Published version, source commit and checksum](https://github.com/Xeagate/XaiverRotation/blob/plugin-dist/latest.json) · [API 15 build history](https://github.com/Xeagate/XaiverRotation/actions)

## Local development installation

Use the packaged `XaiverRotation/latest.zip` from the **XaiverRotation-Dalamud-API15** CI artifact, not the outer artifact archive. Extract it into a dedicated folder and keep the package contents together. Add `XaiverRotation.dll` in `/xlsettings` → **Experimental → Dev Plugin Locations**, then enable it through `/xlplugins` → **Dev Tools → Installed Dev Plugins**.

## Controls

- `/xaiver` opens the main window; `/xaiver manual` selects Manual mode (the existing `/xaiver start` is an alias), `/xaiver auto` selects Auto mode, and `/xaiver stop` and `/xaiver toggle` keep their existing behavior.
- Manual selection follows the player's target. Auto mode ranks eligible already-engaged enemies without replacing the player's target. The rotation does not initiate combat or move the character.
- `/xaiver control` opens compact controls, `/xaiver hud` toggles the action display and `/xaiver timeline` opens timeline planning and the combat record.
- In **設定 → 通用**, practice mode shows suggestions without submitting actions. **設定 → 顯示** contains the color and translucent appearance settings.
- The PvP job reference reads data only. Neither live PvE rotation nor practice suggestions are sent in PvP.

## Appearance and package contents

Xaiver draws its matte and translucent panels with its own ImGui drawing code. The translucent style uses layered fills, borders, and highlights. It does not capture or refract the scene behind the window. The installation package does not include another plugin's renderer, shaders, assets, or components. Dalamud is the only required plugin host and is not bundled in the ZIP.

## Build and acceptance

Use .NET 10 and the installed API 15 development references:

```text
dotnet run --project tests/RotationEngine.SmokeTests
python -m unittest discover -s tests/distribution
node --test web/tests/*.test.mjs
dotnet build src/DalamudPlugin/XaiverRotation.Dalamud.csproj -c Release
```

See the [Xaiver developer manual](reference/XAIVER_DEVELOPER_MANUAL_ZH_TW.md) for runtime boundaries and regression criteria. Verify client load, appearance, actions, level sync, target changes, and encounter transitions in game. A successful CI build is not a Global in-game acceptance result.

### 坦克戰技懸浮窗快捷選項

騎士、戰士和暗黑騎士的懸浮窗保留「120 爆發」「打斷」「內丹」，並增加各職業已接線的技能開關。騎士另可獨立開關遠距離聖靈與投盾，不改動近身聖靈。暗黑騎士的「單體」與「AOE」共用原本的職業模式，群體技能仍須三個有效目標。
技能選項只允許或禁止既有行為，不把按鈕當成直接施放，也不繞過移動、距離、充能或技能條件。參考圖中尚未接線的策略、位移、爆發藥及自動調停等不列為可用功能。

### 騎士 70 級同步循環

在 68–71 級，如果已解鎖的近距離安魂祈禱就緒或即將就緒，退到近戰距離外時不浪費與它搭配的戰逃反應；回到範圍就照原生判定使用。若前一輪戰逃結束時錯過安魂祈禱，且所觀測冷卻仍在 30–40 秒，可當輪補回，不硬等下一次戰逃；不推測增益或跳過原生檢查。等級同步保留已解鎖的聖靈，不要求聖環、贖罪或悔罪。恰好三個有效近敵時，已獲得且可使用的瀝血劍 不再因群體模式一律略過；更多目標保留群體技優先。技能等級與範圍依[官方騎士指南](https://na.finalfantasyxiv.com/jobguide/paladin/)。這些案例已離線重測，尚待 70 級遊戲內驗收。
