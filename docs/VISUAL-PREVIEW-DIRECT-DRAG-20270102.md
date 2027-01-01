# Isolated direct band-preview positioning candidate

Base tested formal Rotation .464 source tree
e173b0ffa39ddea43dfa0acd5f47361f63ba2767. No new version, install,
release or other gameplay behavior.

Actual status window: 戰鬥特效與倒數 → 四款戰鬥提示效果 →
預覽負面狀態 or 預覽時間軸. Each single Preview button opens the
existing interactive positioning draft and stable original-renderer sample.
The redundant second position button for these two bands is removed.
Drag the displayed frame, then 儲存位置; 停止預覽（取消） discards
only the unsaved draft. Reopening uses the saved lane-specific position.
Reset and save-failure handling are retained. Countdown keeps its distinct
timed animation preview and explicit position editor. Original renderers,
transition styling, saved JSON schema, and independent coordinates are
unchanged.

The interactive ImGui hitbox remains exclusive to the peace-state draft.
Closing the settings panel, combat, unsafe transition, disable, cancel/save,
or sample error revokes the draft; live displays are not interactive.
The source-linked UI command and original draft state tests cover entry,
movement, lane isolation, failed save, reset, cancel, unsafe scope and
countdown compatibility. Actual in-game appearance and pointer interaction
still require live user acceptance; no game session touched.
