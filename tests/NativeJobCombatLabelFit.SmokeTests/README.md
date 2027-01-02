# Combat overlay label fit smoke test

The existing three-column button layout and 1.7em row height stay unchanged.
The native button keeps its ID and interaction; only the visible label uses the
measured current font and actual rectangle. The target is 78% width when
physically possible while maintaining normal proportions and edge clearance.
Short labels are height-limited and must not be horizontally stretched.

```sh
python tests/NativeJobCombatLabelFit.SmokeTests/measure.py /usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc > /tmp/combat-fit.tsv
dotnet run --project tests/NativeJobCombatLabelFit.SmokeTests -- /tmp/combat-fit.tsv old # expected failure
dotnet run --project tests/NativeJobCombatLabelFit.SmokeTests -- /tmp/combat-fit.tsv new # expected pass
```

The measurement script uses actual Noto Sans CJK TC (TTC index 3) and a
conservative superset of source/dynamic labels from all job branches. All
labels are exercised at five font sizes and seven possible cell widths, rather
than incorrectly claiming each synthetic width is the exact per-job game
window. The C# runner links production `LabelScale`. This is not a game render;
the regular core smoke and distribution tests also check policy/wiring.

For the renderer-free upstream ImGui adapter replay, use local Dear ImGui
`v1.91.9b` sources (same method as the resize smoke):

```sh
IMGUI=/path/to/imgui
c++ -std=c++17 -O0 -I"$IMGUI" tests/NativeJobCombatLabelFit.SmokeTests/render.cpp \
  "$IMGUI"/{imgui,imgui_draw,imgui_widgets,imgui_tables}.cpp -o /tmp/combat-render-test
/tmp/combat-render-test /usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc
```

It compares native old/custom IDs, hit rectangles, click receipts, disabled
read-only behavior, text vertex colors and clip bounds across synthetic light
and dark inks, four font scales, and representative real captions, including
new mitigation split labels. Production uses the same native button call;
the headless test is not the compiled Dalamud client.
