《銀河飛將 III》正體中文版  1.0.0
Apple 晶片 Mac  /  macOS 13 以上  /  CrossOver

開始前
  • 請自備 CrossOver，以及 GOG 或 Steam 的 Windows 30 週年版。DOS 版不適用。
    套件不含原版遊戲、影片或 CrossOver。啟動器為原生 arm64，遊戲由 CrossOver 執行。
  • 建議預留 8 GB。選用原始母帶影片時再預留 6 GB。兩種畫質共用同一份進度。
  • 啟動器採用本機簽章，沒有 Apple Developer ID 簽章或公證。若 macOS 阻擋執行，
    請核對來源並回報提示，保留原有安全設定。完整遊戲流程仍待 Mac 實機驗證。

第一次使用
  1. 將 CrossOver.app 放在系統或個人的「應用程式」資料夾。
     在同一個容器的 C 槽安裝原版。先確認開場及飛行甲板可正常顯示，再關閉遊戲。
  2. 用 Finder 完整解壓縮。保留 WC3-ZH.app、Files.tsv、Patch 在同一層。
     開啟 WC3-ZH.app。如需選擇套件資料夾，請選包含 Files.tsv 的目錄。
  3. 在 CrossOver 選擇遊戲所在容器，按 Open C: Drive。在 Finder 找到原版遊戲的
     Kilrathi_Saga 資料夾，可直接拖入選取視窗。
  4. 核對容器名稱和目的地，按「建立副本」。中文版位於容器的 C:\WC3-ZH-1.0.0。
     原版及 Beta 1 副本會保留。程式不會自動匯入舊進度。
  5. 選「開始新遊戲」。請保持字幕開啟並選擇 English，中文使用英文字幕軌。
     下次開啟時選相同的原版資料夾，即可回到既有的中文副本。
  6. 選「讀取存檔」，選副本內的 00000000.WSG 至 00000099.WSG 手動存檔。
     進入「值勤紀錄」後按「返回」。請勿選取索引 WSG_NDX.WSG。

備份與轉移
  關閉遊戲後，將手動存檔、WSG_NDX.WSG、INI、SFOSAVED.DAT 和 controllers
  備份到容器外。要從 Beta 1 帶入舊進度，先備份新舊兩邊的檔案。從容器內
  C:\WC3-ZH-Beta-1 將手動存檔連同索引整組複製到 C:\WC3-ZH-1.0.0。
  若已有新進度，請先決定要保留哪一組。詳見隨附使用說明第 2 頁。

若副本建立成功但遊戲未啟動
  在同一個 CrossOver 容器按 Run Command，執行以下命令。

  cmd.exe /d /c "cd /d C:\WC3-ZH-1.0.0 && WC3W.EXE /movies_path=Master_FMVs_Upscaled\"

  若已匯入原始母帶版，可將 Master_FMVs_Upscaled 改為 Master_FMVs_Source。
  回報問題時請附晶片型號、macOS 與 CrossOver 版本、圖形後端、商店來源和操作步驟。
  請遮住個人資訊，不要附上遊戲檔案或影片。

隨附文件
  01_使用說明與新增功能.pdf    Mac 安裝、操控、備份及存檔轉移
  02_操作速查卡.pdf            鍵盤、滑鼠、手把及飛行搖桿，使用 Windows 遊戲鍵名
  新增功能.txt                 中文化範圍、Mac 設定及平台差異

感謝參與試飛、校對及分享系列譯名的玩家。遊戲名稱、角色及商標屬原權利人所有。
wc3enh 授權見 Patch/License_Files/wc3enh-MIT.txt。隨附字型授權見 Patch/zh-TW/fonts。
