# Combat overlay label fit smoke test

The existing three-column button layout and 1.7em row height stay unchanged.
The native button keeps its ID and interaction; the visible captions are drawn
after the table at **one shared font scale**, using actual rectangles and measured
glyph widths. No label is independently enlarged or stretched. The widest
all-job caption reference and tightest cell bound the common readable size (tank-reference conservative cap 110%). Different jobs at the same dimensions use the same global reference.

```sh
python tests/NativeJobCombatLabelFit.SmokeTests/measure.py /usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc > /tmp/combat-fit.tsv
dotnet run --project tests/NativeJobCombatLabelFit.SmokeTests -- /tmp/combat-fit.tsv old # expected failure
dotnet run --project tests/NativeJobCombatLabelFit.SmokeTests -- /tmp/combat-fit.tsv new # expected pass
```

The measurement script uses actual Noto Sans CJK TC (TTC index 3) and a
conservative superset of source/dynamic labels from all job branches. All
labels are exercised at five font sizes and seven possible cell widths, rather
than incorrectly claiming each synthetic width is the exact per-job game
window. Each case uses a mixed-length grid, plus an all-short-caption comparison at the same native geometry to verify the same global scale, and a one-pixel cell-width difference. The C# runner links production `UniformLabelScale`. This is not a game render;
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
and dark inks, four font scales, and representative real captions within the
same three-column grid, including mitigation and pet summon options. Production uses the same native button call;
the headless test is not the compiled Dalamud client.

## Tank-size reference (previous 0.1.475)
`tank-reference.cpp` replays the original 135% cap, native three-column tank
layout and the existing compact minimum-size formula against all four tank
caption sets. Using upstream ImGui's CJK font sizing at 13, 16, 17, 20, 24 and
28 nominal em and normal/compact spacing, the old tank reference ratio was
1.139–1.35. The new common ceiling is a conservative 1.10 below that minimum,
not a claim to equal pixel size on a user's own installed font or custom
window dimensions. The shared all-job caption width can further lower the
entire grid together on tight cells. No control geometry is enlarged.

```sh
c++ -std=c++17 -O0 -I"$IMGUI" tests/NativeJobCombatLabelFit.SmokeTests/tank-reference.cpp \
 "$IMGUI"/{imgui,imgui_draw,imgui_widgets,imgui_tables}.cpp -o /tmp/tank-reference
/tmp/tank-reference /usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc
```
