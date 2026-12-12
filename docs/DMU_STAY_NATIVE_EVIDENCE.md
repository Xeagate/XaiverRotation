# DMU 靜止炸彈：遊戲接線與證據界線

預設關閉。需在正確副本、角色和戰鬥的已授權規劃上，輸入已經驗證的原生有序事件。這次沒有註冊事件來源或原生 hook，不會在遊戲內啟動停手，也不會輸入跳躍、轉向或寫入目標。

* PR MasterPlayer：固定提交 `a2caabed7895d911fe73189cfd238f0fac430faf`，`Presets/Raids/DawntrailUltimate/BozjaEncounter.DMUP4.cs` 的 Grand Cross、狀態觀測、完成與炸彈段落。P4 柯夫卡開始、Neo Exdeath 的 2056／0x461–0x462、同階段較後的 5546 指派及玩家失去狀態分開處理；本作 payload 另要求可驗證的實際狀態 token。
* Dalamud 公開 Status 快照有 StatusId、Param、RemainingTime、SourceId。快照出現／消失不能區別資料缺失、範圍脫離、覆寫及原生事件先後。FFXIVClientStructs 的 StatusManager.SetStatus／RemoveStatus 簽名本身不建立封包來源與時序；ActionEffectHandler.Receive 雖註記接受伺服器封包，仍不能證明 47892 的效果收到時間就等於 PR 使用的施法結束，特別是同一幀的出現順序。
* Xaiver 現有 BossMod IPC 只有路線、移動狀態與提示等能力，沒有本機玩家 Grand Cross 指派的來源回執。CI 安裝的是該次 Dalamud API 15 開發檔，不足以證明未驗證的私有函數攔截在實戰的穩定性。

驗證路徑：既有時間軸匯入、預備與播放 → 型別化事件 → 共用停手狀態。遊戲端共用停止路徑不呼叫原生送技、不啟動一般循環/自動準備，並只讓 BossMod 放棄 Xaiver 自己的走位請求。不得修改玩家全域設定。已取消的技能不補送；確認同一 5546 解除後才退出停手。


## BMR 公開介面與內部事件（交叉核對）

* `Xeagate/BossmodReborn` 與 `FFXIV-CombatReborn/BossmodReborn` 的 `BossMod/Framework/IPCProvider.cs` 本次比對 blob 皆為 `8b2021e5a281a642bfbce7d31bf6144b061a38c3`。第 241–254 行的 `BossMod.Hints.SpecialModeIn` / `SpecialModeType` 只傳回提示時間及模式；沒有本機玩家實例、狀態行和 token、Grand Cross 發話者或解除。即使兩值看似合理，也只可作提示，不能觸發／解除停手。
* 兩者的 `BossMod/Framework/WorldStateGameSync.cs` 相同 blob `a3007ee75fca4959ae09ac124ceda5e6aec9dd17`。第 564–586、705–717 行讀取每個角色的 status slot 並將差異變成內部 OpStatus；第 1417 行將 ActionEffect 加入分角色事件佇列，與 status 掃描不同。這證明 BMR 內部排序契約不是提供 Xaiver 原生 IPC 來源，也不能把快照列出次序當成封包先後。
* Xaiver 的 `Dalamud.NET.Sdk/15.0.0` / `DalamudApiLevel 15` 是 API 版本；CI 下載的是當次 unversioned `dalamud-distrib/latest.zip`，不是私有方法符號或遊戲版面契約。這份草稿沒有新增任何私有攔截、BMR 依賴或原生事件橋接。

離線回放禁止未知／Status 快照／BossMod 提示來源驅動停手，也拒絕同幀可能反序的真話狀態與炸彈指派。真正的 adapter 仍需提供：本次副本及玩家、可證實的 P4 啟用和施法完成、真話狀態的精確 NPC 與參數、同組 5546 gain/loss 時序、每玩家同一指派的 token。已證實的 loss 才能恢復，不以提示消失或時間經過取代。
