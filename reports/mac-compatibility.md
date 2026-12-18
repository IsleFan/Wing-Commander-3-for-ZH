# 《銀河飛將 3》正體中文化在 Mac 上的可行性

**Beta 1 僅提供 Apple 晶片 Mac 的 CrossOver 相容性測試包。** 原生 arm64 安裝與啟動工具以 macOS 13 為最低編譯目標。遊戲本體仍是 Windows 版，尚未在 CrossOver 實機試飛。詳見[玩家說明](mac-beta-readme.txt)。

## 建置與驗證

[GitHub Actions 建置紀錄](https://github.com/pmanyeh/Wing-Commander-3-for-ZH/actions/runs/50101970593)對應 `beta/mac-arm64-1` 的 `73617ba`。macOS 執行器以模擬資料測試副本建立、失敗清理、原版設定保留、檔案異動偵測和啟動參數，檢查架構與臨時簽章。尚未取得 Apple Developer ID 簽章或公證。編譯時不會上傳原版遊戲、存檔或整份 Windows ZIP。

本機合包需要已通過測試的 Windows Beta 1 ZIP 和相符的 `build/p10/launcher.tsv`。以[打包工具](../tools/package_mac.py)核對 Windows ZIP、啟動器的內嵌清單、Mac 工具內的清單雜湊與 377 個中文化檔案。下列下載命令適用於建置產物仍保留期間，已下載時只需執行第二行。

```powershell
gh run download 50101970593 -n MacHelper-arm64 -D build/mac-arm64
python tools/package_mac.py
```

兩個 ZIP 與 `SHA256SUMS.txt` 位於 `build/release`。請保留這次的 Windows ZIP、清單及 `MacHelper.zip`。重建 Windows 啟動器可能改變 ZIP 雜湊。之後換版時須同步更新合包工具的版本與雜湊，若清單改變則一併更新 `src/mac/Install.swift` 的 `manifestHash` 並重建。

## 為什麼要測 Windows 版

[GOG](https://www.gog.com/en/game/wing_commander_iii_heart_of_the_tiger_30th_anniversary_edition) 和 [Steam](https://store.steampowered.com/app/2008740/) 的 30 週年版均列 Windows 系統需求。這次的中文化對應 [P0 比對](phase-0.md)的 `Kilrathi_Saga` 增強版。實際讀取本機 `WC3W.EXE`、`wc3en.dll`、`libvlc.dll` 的 PE 標頭，三者都是 32 位元 x86（0x014C）。

影片的 UTF-8 SRT 可用其他播放器檢查。艦內介面、選項和座艙依賴增強版 DLL、Direct3D 11、Direct2D 及 [DirectWrite 私有字型集合](../src/text/FontLayer.h)。光看到中文影片無法證明整套介面能運作。DOSBox 和早年的 Mac 移植版無法直接套用這顆 DLL。

## 建議試驗順序

1. 在 M 系列 Mac 上使用已安裝 CrossOver 的環境，先用新容器測試 GOG 版，再測 Steam 版。圖形先留自動設定，若有異常再逐項比較。[CodeWeavers 手冊](https://support.codeweavers.com/user-guides/crossover-mac-user-guide)介紹容器與圖形選項。
2. 用 `WC3-ZH.app` 選取同一容器 C 槽中的原版，建立獨立中文副本。需驗證 32 位元程式及 `IDWriteFactory5` 能否載入兩套字型。Steam 版另需測 Steam 用戶端和啟動方式。

## 每個環境各跑一次

| 順序 | 驗證方式 | 若失敗先查 |
|---|---|---|
| 1 | 使用夥伴自己安裝的未修改版，從開場進到飛行甲板，再試一次模擬器 | 先紀錄原版相容性、黑畫面、音效及輸入問題 |
| 2 | 在可寫入的獨立副本測中文化，保留原版和存檔。用該目錄的 `WC3W.EXE` 帶入 `/movies_path=Master_FMVs_Upscaled\` | 啟動目錄、版本雜湊、是否載入同目錄的 `wc3en.dll` |
| 3 | 確認艦內提示為中文、整備頁有中英機名，縮小視窗後小字仍清楚 | `zh-TW\fonts` 的兩個 TTF、DirectWrite、Direct2D。可用相同環境執行附兩套字型的開發測試程式 `check_briefing.exe` 隔離字型問題 |
| 4 | 啟用字幕、保留英文軌，核對正體中文高畫質開場、對話選項反白與重播鎖定、跳躍提示 | libVLC、英文軌的中文 SRT、環境可用的中文字型。SRT 和選項各自繪製 |
| 5 | 試一次出擊、切 HUD、開通訊、返航、另存新檔、重啟讀檔 | D3D11、滑鼠擷取與死區、控制器轉接、寫入權限與設定位置 |

回報時附上 Mac 型號與晶片、macOS 版本、虛擬機或 CrossOver 版本、Windows 版本或容器設定、圖形後端、商店版本、第一個失敗步驟及截圖。若只通過部分環節，分別註記影片、介面、飛行和存讀檔的結果。
