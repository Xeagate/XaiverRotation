# DMU 靜止炸彈：遊戲接線與證據界線

預設關閉。需在正確副本、角色和戰鬥的已授權規劃上，輸入已經驗證的原生有序事件。這次沒有註冊事件來源或原生 hook，不會在遊戲內啟動停手，也不會輸入跳躍、轉向或寫入目標。

* PR MasterPlayer：固定提交 `a2caabed7895d911fe73189cfd238f0fac430faf`，`Presets/Raids/DawntrailUltimate/BozjaEncounter.DMUP4.cs` 的 Grand Cross、狀態觀測、完成與炸彈段落。P4 柯夫卡開始、Neo Exdeath 的 2056／0x461–0x462、同階段較後的 5546 指派及玩家失去狀態分開處理；本作 payload 另要求可驗證的實際狀態 token。
* Dalamud 公開 Status 快照有 StatusId、Param、RemainingTime、SourceId。快照出現／消失不能區別資料缺失、範圍脫離、覆寫及原生事件先後。FFXIVClientStructs 的 StatusManager.SetStatus／RemoveStatus 簽名本身不建立封包來源與時序；ActionEffectHandler.Receive 雖註記接受伺服器封包，仍不能證明 47892 的效果收到時間就等於 PR 使用的施法結束，特別是同一幀的出現順序。
* Xaiver 現有 BossMod IPC 只有路線、移動狀態與提示等能力，沒有本機玩家 Grand Cross 指派的來源回執。CI 安裝的是該次 Dalamud API 15 開發檔，不足以證明未驗證的私有函數攔截在實戰的穩定性。

驗證路徑：既有時間軸匯入、預備與播放 → 型別化事件 → 共用停手狀態。遊戲端共用停止路徑不呼叫原生送技、不啟動一般循環/自動準備，並只讓 BossMod 放棄 Xaiver 自己的走位請求。不得修改玩家全域設定。已取消的技能不補送；確認同一 5546 解除後才退出停手。
