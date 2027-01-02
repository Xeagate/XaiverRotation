# Exact received party damage effects
Public pinned game table:
https://raw.githubusercontent.com/xivapi/ffxiv-datamining/5d45773d35a859bf2ea25c20616554cb508bc5ae/csv/en/Status.csv
Git blob `7ee2272db8cbb331b817f72f1539173614f62d19`.

- 1239 Embolden: magic damage (own RDM effect).
- 1297 Embolden: damage dealt (actual received party effect).
- 2722 Radiant Finale: playing marker.
- 2964 Radiant Finale: damage dealt (actual received damage effect).

Official guides explain the distinct self/party effects and duration:
https://na.finalfantasyxiv.com/jobguide/redmage/
https://na.finalfantasyxiv.com/jobguide/bard/

Source-linked SMN case27 replay: old 1297/2964 do not release otherwise
ready Searing Light; old non-damage marker/own-only status incorrectly
release it. Native readiness, explicit preferences, valid durations, and the
existing six-second fallback are unchanged. Real received Divination still
works. MCH uses this same selector for real raid buffs, including its existing
Full Metal Field wait. BLM/DRK consume the same positive observation. Own
RDM and BRD marker handling remains unchanged. No timeline V4/V5 modification.
