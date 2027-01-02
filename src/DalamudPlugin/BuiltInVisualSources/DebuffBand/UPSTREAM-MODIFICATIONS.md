# Modified source notice
2026-12-30, Xaiver isolated compatibility candidate (not published).
Original creator: xozpLe4f. Original modified program is AGPL-3.0; original LICENSE and font licenses unchanged. The separate MIT protocol copyright/license is included.

Changed: DebuffBand/DebuffBand.csproj, DebuffBand/Drawing/BandList.cs, DebuffBand/Plugin.cs

Removed/replaced: DebuffBand/DebuffBand.json

Added: DebuffBand/MIT-PROTOCOL-LICENSE.txt, DebuffBand/ReadVisualCompanion.cs, DebuffBand/TimelineCueRows.cs, DebuffBand/VisualCompanionProtocol.cs, DebuffBand/XaiverDebuffBandCompanion.json

Corresponding source and build commands retained. Original renderer remains attributable to the original author.

### 1.2.0.2 independent timeline placement (unpublished)
Separate nullable timeline coordinates preserve the previous opposite-lane position until explicitly saved. Preview reuses the upstream placement visual and timeline BandList with isolated synthetic cue; original true-debuff placement and original drawing/animation assets remain unchanged. Only peace-state logged-in living players can edit; combat/unsafe state/disposal cancels draft without saving or reopening. Live timeline keeps background draw-list only, without interactive windows. No action, movement or targeting authority. The standalone AGPL LICENSE and MIT protocol notice remain.

### Built-in real status timer integration (2027-01-02)
Modified Reading/DebuffTracker.cs, Drawing/BandList.cs, Drawing/BandWords.cs and Drawing/PlateBand.cs. In the host's real negative-status lane only, the displayed number is refreshed from the current local-player status list immediately before drawing, with exact status/source/parameter/stack matching. Missing, expired or ambiguous samples suppress the numeric label during the existing icon grace/exit animation. Existing minute/second rounding, animation, tracker lifetime, timeline cues and preview numbers remain unchanged. All four designs share numeric quantization. Original authorship and licenses retained; reviewed source-byte pins updated explicitly.
