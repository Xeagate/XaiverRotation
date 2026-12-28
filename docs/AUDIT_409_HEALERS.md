# .409 四治療職來源對照

Base 0.1.409.0 (`94a8d5fdb85526bacac93cc1baf9a65413a1dd2f`), RSR 7.5.8.35 (`0575b935d030c491e52787a44184588eedd20452`), AE 1.7.0 (`20c775dd73c4c98fb07f0ee67e647e7a7597aa19`), PR MasterPlayer public source (`a2caabed7895d911fe73189cfd238f0fac430faf`). Source comparison only, not live encounter validation.

| 職業 | PR 源碼 | 確認與不採用差異 |
|---|---|---|
| 白魔 | [WHM 86–138](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Healers/WHM.cs#L86-L138) | Sacred Sight, Misery, Holy, Assize, Lucid；原生等級及神速/資源檢查仍有。PR 在滿百合時有不同使用策略，非本方技能合法性錯誤。 |
| 學者 | [SCH 102–154](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Healers/SCH.cs#L102-L154) | Ruin II 移動、Aetherflow/ED及Broil/Bio原生等級變體；PR、RSR有46–53級單體使用 Art of War 威力差異，但使用者指定群體以可命中3目標為門檻，因此不擅自改例外。 |
| 占星 | [AST 74–117](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Healers/AST.cs#L74-L117) | Gravity、Combust、Malefic、Divination與Lightspeed對照，卡牌保留已選定合法目標；不同自選卡牌目標策略未取代現有功能。 |
| 賢者 | [SGE 102–167](https://github.com/PromeRotation/MasterPlayer/blob/a2caabed7895d911fe73189cfd238f0fac430faf/MechanicRuntime/Upstream/Autorotation/Standard/xan/Healers/SGE.cs#L102-L167) | Eukrasia、Phlegma、Toxikon、Dyskrasia、MP/充能及合法變體核對；維持手動預備 Eukrasia、現有資源控制，不將不同充能/治療安排當成故障。 |

未確認新的可重現技能卡死或等級/任務合法性缺陷。不修改四補師的優先順序或既有功能，保留共同三目標規則。實機驗收仍需進行。
