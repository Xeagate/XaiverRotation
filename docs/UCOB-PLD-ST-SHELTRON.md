# 騎士 ST 候選 v2：自身盾陣

v1 不變。v2 使用相同 JSON；只把 `xaiverUcobPldStMitigation: 1` 改為 `2` 來標記候選。既有 9967 → 3540 仍是唯一可匯入的動作，其他三條由內建核對規則提供，不可用 JSON 任意換技能或王。

| 階段 | 實際王 | 讀條 |
|---|---|---|
| P1、P4 | 當階段的雙塔尼亞 | 9897 死刑 |
| P2、P4 | 當階段的奈爾 | 9910 凶鳥尖喙 |
| P3 | 同一巴哈姆特 Prime | 9941 夷為平地 |

BMR `30dea8fa2589a7c1a0fcc6ee1a3a640ac5d9959f` 的 `BossMod/Modules/Stormblood/Ultimate/UCOB/UCOBEnums.cs` 固定以上各 4 秒對玩家單體施法，`BossMod/ActionQueue/Tanks/PLD.cs` 固定自身 3542。Dalamud 的 `IBattleChara.CastTargetObjectId` 直接取 `GetCastInfo()->TargetId`，FFXIVClientStructs `8de5337fa4288a68ff049247619d52a4c92fbaaa` `CastInfo.cs` 宣告該欄為 `GameObjectId`。不使用當前選取對象的目標、仇恨名單或戰報命中者推定。原生查詢失敗時不做。

僅在出現新讀條、正確王實例、施法目標是本機騎士時提出盾陣；送出前重新確認同一讀條和實際目標，剩餘 0.35–2.4 秒，讀取即時忠義至少 50，沿用原生合法的自身能力技、調整技能 ID、插技、動畫鎖、技能開關與冷卻檢查。重複觀察不重送，同一時間不堆兩個防禦請求。無法證明的覆蓋與別人的減傷不推定。團滅、停止、單人死亡不補放；不自動換坦、不寫友方干預、不送無敵；剩餘 P5 仍沿用 v1 的單次幕簾。

離線 fixture 走同一 UCoB 觀察與最終送出判斷入口。SDK 編譯不等於已在真實副本核對原生 CastTargetObjectId 填值或實際技能伺服器確認。
