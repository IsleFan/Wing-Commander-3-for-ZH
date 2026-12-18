# 《銀河飛將 3》P10｜字幕校稿、字型移機與試飛

[中文啟動器與試裝結果](beta-launcher.md) · [繼續遊戲](../tools/continue_ship.cmd) · [從開場啟動](../tools/preview_ship.cmd) · [影片統計](movies.csv) · [Mac 可行性與測試順序](mac-compatibility.md) · [P9 座艙儀表](phase-9.md)

## 接續進度

目前可以直接開啟本機 `build\p3\WC3-ZH.exe`。下拉選單會列出儲存時間與存檔名稱，可接續最近一筆、改讀其他進度或開始新遊戲。啟動器和以下兩個批次檔使用同一份測試副本。

連按兩下 `tools\continue_ship.cmd`，或執行 `tools\preview_ship.cmd continue`。遊戲會載入最近修改的手動存檔和其中的呼號。若停在「值勤紀錄」，按「返回」即可接著玩，也可以在這裡改讀其他紀錄。若想重新輸入呼號，照舊開 `tools\preview_ship.cmd`。

[選檔工具](../tools/latest_ship_save.ps1)使用 Windows PowerShell，唯讀檢查獨立測試副本的第 1 至 100 欄。依檔案修改時間選取，排除索引和任務暫存，檢查外框長度、版本及玩家資料區塊。複製或還原備份可能改變排序。找不到符合條件的存檔就提示並停止。這些檢查不能保證每筆內容都完好。

Windows 啟動器與快速續玩會從存檔 `INFO` 區塊讀取光碟編號（檔案位移 24 的小端序整數，範圍 1–4），再傳入 `-c` 和從 0 起算的 `-w` 欄位編號。只傳欄位會讓第 2 張光碟的存檔在啟動時直接退出，即使遊戲回傳成功代碼。這裡的光碟編號對應 `WC3.CON` 中的資料組，無須實體換片。

獨立副本已驗證 `-c1 -w14`、`-c2 -w20` 和 `-c2 -w0` 分別載入 `SCEN0013`、`SCEN0023` 和 `SCEN0024`，均顯示「值勤紀錄」。另測過 Mitchell、覆存較前面的欄位、光碟編號無效、空檔、截斷檔及最後一欄。第 3、4 張光碟只驗證參數產生，尚未以實際進度試玩。

## 這次試飛看哪裡

兩個入口共用 `build\p3\Kilrathi_Saga` 的測試副本和存檔。這次建置前後三份 INI 的 SHA-256 相同，`wc3w_en_ingame.ini` 的 `[MOUSE]` 保留 `DEAD_ZONE=0`。

1. **出發前**。看艦上人物對話，留意語句是否讀得完、末字會不會提早消失。若重播有選項的片段，確認不能選的那一項維持深灰色，游標未被字幕擋住。
2. **整備和出擊**。縮小和放大視窗，查看中英機名、武器數量及誘餌。進座艙後微移滑鼠，再切換 HUD 和通訊。檢查「自動」「鎖定」燈號、頻道、武器、導航及通訊字幕。若遇到星系跳躍，留意目的地有無缺字。
3. **返航後**。確認勝利號評語、降落許可及值勤紀錄。用空白欄位另存，重新啟動再讀檔。回報問題時，附上任務、機型、台詞或畫面、視窗大小及當時操作，方便定位分支。

## 字幕校稿結果

以 [P9 提交 bdf5942](https://github.com/pmanyeh/Wing-Commander-3-for-ZH/commit/bdf594221aad74c6c8a1ab38a0ed40ca36939872) 為基準。首輪優先處理短時間內字數偏多的字幕，並依前後句調整對話語氣、斷句及譯名。開場 `sc_001a` 不變。新增黑鬃、卡利班、德利烏斯、太陽系與洛維亞塔的[譯名對照](../translations/zh-TW/glossary.tsv)。

| 項目 | P9 | P10 首輪 |
|---|---:|---:|
| 影片段數 | 370 | 370 |
| 字幕則數 | 2,510 | 2,510 |
| 每秒至少 7 字 | 112 | 0 |
| 每秒至少 7.5 字 | 67 | 0 |
| 最高每秒字數 | 7.893 | 6.993 |

變更分布在 89 段影片，共 133 則。126 則修改文字，9 則延後消失 210 至 400 毫秒，其中 2 則兩者都有調整。全部起點不變，沒有提早結束。每秒字數按漢字、字母及數字計算，忽略標點和空格。7 字用來篩選校稿對象，原有建置上限仍為 8 字。這次已核對時碼、片長、換行、字形及呼號引號，未逐句回聽所有分支。

## 字型與建置

建置時依 [typography.json](../config/typography.json) 讀取兩套本機字型並核對 SHA-256。新版 DLL 從 `WC3W.EXE` 所在目錄的 `zh-TW\fonts` 載入粉圓 2.1 與 Fusion Pixel 10px，執行時不需要開發者的磁碟路徑。影片字幕和跳躍提示仍由 libVLC 選字型。

本機離線驗證通過。370 份字幕已逐檔比對測試副本，684 次選項試繪通過。艦內游標、重播選項、終端機、整備、簡報、40 組儀表樣本與 1,268 個飛行文字鍵通過建置測試。另將簡報測試程式與兩套字型移至含中文與空格的暫存路徑，從另一個目錄啟動，七種高度均能繪製。輪流移除任一字型都如預期失敗。這項測試僅驗證 Windows 本機的路徑與繪字，尚未在另一台電腦或 Mac 跑過完整遊戲。

```powershell
.\tools\build_ship.cmd
python tools/check_portable_fonts.py
python tools/review_movies.py bdf5942
.\tools\build_font_probe.cmd
python tools/check_movies.py --render
```

[校稿比較工具](../tools/review_movies.py)將逐句差異寫入本機 `build/p10/changes.csv`，可用影片編號和字幕序號定位。若兩版重新切分了字幕，需人工核對句界。

## Beta 隨附字型

保留原始 TTF 與各自的版權聲明、授權全文，放在 `Kilrathi_Saga\zh-TW\fonts\`，玩家不用安裝字型。兩套字型均採 [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/)。建置時依 [typography.json](../config/typography.json) 的清單從 [licenses/fonts](../licenses/fonts) 複製文件，移機測試會核對副本。

| 字型原檔 | 隨附文件 | 上游版本 |
|---|---|---|
| `jf-openhuninn-2.1.ttf` | `jf-openhuninn-2.1-OFL.txt`、`Apache-2.0.txt`（字形來源 Kosugi Maru） | [justfont v2.1](https://github.com/justfont/open-huninn-font/blob/v2.1/LICENSE) |
| `Fusion_Pixel_10px.ttf` | `Fusion_Pixel_10px-OFL.txt` | [TakWolf 2026.05.07](https://github.com/TakWolf/fusion-pixel-font/blob/2026.05.07/LICENSE-OFL) |

**Windows Beta 1 已在本機打包，尚未上傳。** [試裝紀錄](beta-launcher.md)涵蓋 GOG 和 Steam 兩版。ZIP 內含啟動器、說明與 377 份中文化相關檔案。原版遊戲、影片、個人設定及存檔均由玩家本機提供。
