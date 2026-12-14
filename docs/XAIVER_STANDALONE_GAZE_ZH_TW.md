# 獨立副本機制試驗：凝視

首個範圍僅闇之世界安格拉曼紐的 Mortal Gaze（場地 151、副本 111、首領 0xE00、技能 3281）。參考 [Xeagate BMR 的副本資料](https://github.com/Xeagate/BossmodReborn/blob/f8b970830e34cdf174a34d81f919a412725c3f68/BossMod/Modules/RealmReborn/Alliance/A31AngraMainyu/A31AngraMainyuEnums.cs)的事件識別碼；Xaiver 的判定與測試另寫，沒有內嵌 BMR。

預設關閉；啟用後須為 Xaiver 自動模式，BMR/RSR 均未載入。本分支不接管手動按鍵或取消既有讀條，不改遊戲設定，亦未驗證真實自動面向成功。凝視窗口內暫緩自動循環與時間軸的新送招。絕龍詩龍眼依賴地圖事件與兩個不同來源，不能用此單一讀條分支猜測或宣稱支援。

實戰驗收：兩插件未載入，從正面/背面各接一次，確認讀條末段確實轉向、Xaiver 新出招未搶方向、沒有干擾手動模式或換場、下一輪可恢復，以及關閉遊戲自動面向設定時的結果。以上未驗前不稱為實戰通過。
