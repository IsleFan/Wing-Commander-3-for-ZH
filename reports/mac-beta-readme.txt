《銀河飛將 3》正體中文化　P14 開發預覽
Apple 晶片 Mac 專用 · CrossOver 相容性測試

「飛行與遊戲設定」可勾選「滑鼠相對移動」並調整靈敏度，預設依游標位置轉向。
相對模式依賴 CrossOver 的游標回中功能，尚待實機測試。
在同一頁可切換「母帶升頻版（Upscaled，預設）」與「原始母帶版（Source）」。
首次套用 Source 需從原版額外複製影片，請預留 6 GB。切回升頻版會保留影片。

開始之前
• 需要 M 系列晶片、macOS 13 或以上、已安裝的 CrossOver.app，以及自己的
  GOG 或 Steam《Wing Commander III》Windows 30 週年版。預留 8 GB 空間。
• 原生 arm64 工具負責建立副本與啟動。遊戲和中文化 DLL 仍由 CrossOver 執行。
  本版尚未在 Mac 實機驗證完整遊戲。請勿用 DOS 版。
• 這是內部測試版，僅有本機簽章，沒有 Apple Developer ID 簽章或公證。
  若系統阻擋或檔案來源不明，請停止並回報提示，不必關閉系統安全保護。

第一次使用
1. 將 CrossOver.app 放在「應用程式」或個人「應用程式」資料夾。
   在同一個容器的 C 槽內安裝 Windows 原版。先確認原版可播放開場、進入
   飛行甲板，再關閉遊戲。先測 GOG 版較容易區分遊戲和商店程式的問題。
2. 在 Finder 完整解壓縮，保留 WC3-ZH.app、Files.tsv、Patch 和本說明在一起。
   開啟 WC3-ZH.app。如果要求選取測試包，請選含 Files.tsv 的資料夾。
3. 在 CrossOver 選擇遊戲所在容器，按 Open C: Drive，在 Finder 找到原版的
   Kilrathi_Saga 資料夾，可將資料夾拖入選取視窗。不要選 DOS 資料夾。
4. 確認容器名稱與目的地，再按「建立副本」。工具會在同一容器建立
   C:\WC3-ZH-P12，預設使用視窗模式。請保持英文字幕軌開啟。
5. 選「開始新遊戲」。下次再開啟工具，選同一個原版資料夾即可使用既有副本。
   「讀取存檔」可選副本內的手動存檔。進入值勤紀錄後按「返回」接續進度。
6. 「飛行與遊戲設定」可調整死區、轉向行程、反轉滑鼠 Y 軸、通訊底色、
   全螢幕啟動、畫面平滑、音樂播放及艦內轉場。操控裝置與遊戲內 Alt+O 共用。
   「停用輸入法」只作用於 CrossOver 內的遊戲主視窗，效果待實機驗證。
   Mitchell 密技只限本次啟動。

若副本建立成功但遊戲未啟動
在同一容器選 Run Command，執行以下命令，確保從副本目錄啟動。

cmd.exe /d /c "cd /d C:\WC3-ZH-P12 && WC3W.EXE /movies_path=Master_FMVs_Upscaled\"

若已成功匯入原始母帶版，可將上述命令中的 Master_FMVs_Upscaled 改為 Master_FMVs_Source。

本版不會帶入舊進度。移除或更新前，請將中文副本內的所有 .WSG 檔案
（含 WSG_NDX.WSG）、設定檔及 controllers 備份到容器外。請勿刪除原版。

請依序測試原版、中文化開場、艦內提示、對話選項、出擊、通訊、返航與存讀檔。
回報請附晶片型號、macOS、CrossOver 版本、圖形後端、商店版本、第一個出錯
步驟及畫面。若影片有中文但艦內或座艙沒有，請分別註明。請遮住個人資訊。

授權文件在 Patch/License_Files 和 Patch/zh-TW/fonts。未隨附 CrossOver 或遊戲。
CrossOver 操作手冊 https://support.codeweavers.com/user-guides/crossover-mac-user-guide
