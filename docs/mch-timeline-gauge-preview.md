# MCH timeline action resource preview

Scope: timeline editor only. A selected executable skill row can be previewed; the node's job-options control previews the sole enabled, explicitly identified `queueaction` / `forceaction` MCH action in the same node. A toggle-only node, hint-only node or ambiguous group is not guessed. This does not add a condition to the timeline, persist a resource field, edit the combat overlay, or change native submission.

Numbers start from the current local PvE MCH gauges and describe one successful action, with currently observed combo/form/proc. They are not a forecast of what the gauge will be at the timeline timestamp. Free Hypercharge leaves Heat unchanged; normal Hypercharge takes 50 Heat; neither changes Battery. Rook/Queen need at least 50 Battery and use the full stored amount. A generator caps at 100 and lists overflow separately. Unknown status/skill does not carry a numeric prediction.

Sources cross-checked:
- [PromeRotation/MasterPlayer live MCH gauge and proc handling, pinned](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Ranged/MCH.cs#L90-L109), and [Hypercharge eligibility](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Ranged/MCH.cs#L314-L321).
- [PromeRotation/MasterPlayer action rows, pinned](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/ActionQueue/Ranged/MCH.cs#L8-L42).
- [Square Enix job guide](https://na.finalfantasyxiv.com/jobguide/machinist/) for resource amounts and conditional combo bonuses.

Manual acceptance after a verified client build: open the editor's action group, add a Machinist job-options action and one real queue/force action; compare current vs projected gauges; remove the real action and confirm no estimate; edit in another job and confirm no preview; confirm save creates no new JSON keys. Verify the free and paid Hypercharge states separately without letting native action execution change the observed snapshot in the authoring check.
