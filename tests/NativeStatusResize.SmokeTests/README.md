# Native Status resize smoke test

Headless geometry replay using Dear ImGui 1.91.9b, pinned upstream; no game or renderer.
It exercises the child layout and real previous-frame scrollbar calculation with a
synthetic font, native child-border/no-border themes, full/filtered menu, 610 and
850 widths, all heights 390–760, and four font scales. The actual status layout's
source contract is checked by `tests/distribution/test_status_resize_feedback.py`.

Use a local checkout of the public `ocornut/imgui` `v1.91.9b` tag:

```sh
IMGUI=/path/to/imgui
c++ -std=c++17 -O2 -I"$IMGUI" tests/NativeStatusResize.SmokeTests/layout.cpp \
  "$IMGUI"/{imgui,imgui_draw,imgui_widgets,imgui_tables}.cpp -o /tmp/xaiver-resize-test
/tmp/xaiver-resize-test old   # expected non-zero: 448 unstable and 5936 inaccessible horizontal rows
/tmp/xaiver-resize-test fixed # expected zero: stable and horizontal overflow accessible
```

This is a renderer-free reproducer, not an actual game screenshot or a compiled Dalamud client test.
