# 《銀河飛將 III》正體中文化交接

2026-12-21 · `main` · P11 Windows 開發預覽版

**Windows 主線試飛已進入最後幾關。** 玩家已確認救回塞維林後的返航通訊字幕同步。待最後任務與結局影片、字幕正常播完，再記錄本次路線通關。其他劇情分支、不同結局與 Apple 晶片 Mac 的測試分開追蹤。夥伴仍在測試 Beta 1，本輪沒有換包或發布新版。

## 接手後怎麼開始

本機直接執行 `build\p3\WC3-ZH.exe`。選取手動存檔並按「繼續遊戲」或「讀取選定紀錄」，進入「值勤紀錄」後按「返回」。複製過的存檔可能改變排序，請核對名稱。也可執行 `tools\continue_ship.cmd` 接續最近進度。單獨執行 `tools\preview_ship.cmd` 會從開場開始。

- **保留進度**　`build\p3\Kilrathi_Saga` 是日常試飛副本。重建前關閉遊戲與啟動器。若需重做副本，先另存整份存檔、索引與 INI。請勿清空 `build` 或直接改動 GOG、Steam 原版。
- **選擇來源**　首次建立副本時會搜尋兩個平台，同時找到就預選 GOG，可改選 Steam 或手動指定。已有副本時直接使用現有進度。切換來源不會覆寫副本。
- **讀檔排錯**　啟動器從存檔 `INFO` 取得光碟編號，搭配從零起算的欄位，例如 `-c2 -w0`。只傳 `-w` 曾造成視窗一閃即逝。若只看到中文、看不到值勤紀錄底圖，檢查 [ShipText.cpp](src/text/ShipText.cpp) 的啟動讀檔色盤初始化。

## 下一輪實飛驗收

| 優先 | 操作與判定 | 目前證據 |
|---|---|---|
| 1 | 飛箭式「設定 1400」時看航速旁的琥珀色提示。用提示鍵解除後，試鍵盤減速和滾輪。正常飛行時提示應消失，不能遮住設定值。 | 原版控制程式可重現持續後燃和側滑對油門的影響。獨立副本已模擬五種操作，九種高度通過排版測試。當次失控的確切原因仍待確認。 |
| 2 | 向勝利號申請降落，羅林斯說話時按 A。進入降落場景後，通訊影像、字幕和語音應停止，其他音效應保留。若降落遭拒，通話應繼續。 | 已用 `sc_79c` 和兩路靜音 DirectSound 緩衝區測試。尚未在任務中聽音確認。 |
| 3 | 從第 3、4 張光碟的實際進度啟動，確認值勤紀錄首幀、存檔名稱、呼號與返回後的任務。 | 第 1、2 張有實際讀檔紀錄，第 3、4 張只驗證過參數。 |
| 4 | 夥伴回報時記下平台、版本、任務、機型、輸入裝置、操作順序和畫面。若影片出錯，在重新啟動前保留副本的 `wc3w_en.log`。 | Windows 預覽版與 Beta 1 功能有差異。Apple 晶片 Mac 仍待 CrossOver 實機驗證。 |

**操作保持原樣。** 持續後燃按 Esc 下方的 `~` 鍵解除，無須 Shift。自動側滑按主鍵盤的 `/` 解除。按住型則放開 Tab、滑鼠右鍵或 Caps Lock。若無提示仍無法調速，記下「設定」與「航速」是否各自變動，再查按鍵狀態、控制器油門軸和任務限制。不要僅憑 1400 判定玩家誤按。

**另有一筆影片日誌待查。** 本機曾記錄 `sc_95` 分支 3 找不到 `sc_095d.mp4`。已比對 GOG、Steam 和試飛副本的 `Master_FMVs_Upscaled`，三處都只見 a、b、c。尚未確認實際劇情影響。若能重現，先核對場景分支與原版回退流程。這與玩家已確認恢復的 `sc_084` 艦橋影片分開追蹤。

## 已完成與程式入口

| 範圍 | 狀態及定位 |
|---|---|
| 字幕與字型 | [P10 校稿](reports/phase-10.md) 相對 P9 `bdf5942` 修訂 89 段、133 則，總計 370 段、2,510 則。兩套字型從副本的 `zh-TW\fonts` 載入，來源與雜湊列於 [typography.json](config/typography.json)。 |
| 啟動器 | [Windows 原始碼](src/launcher) 與 [試裝紀錄](reports/beta-launcher.md)。飛行設定寫入副本 `wc3w_en_ingame.ini`，通話背景預設 55% 不透明度。Mitchell 只套用本次啟動。 |
| 座艙與選單 | [P11 測試紀錄](reports/phase-11.md) 涵蓋 Alt+O 按住按鈕、離開提示避讓、米契爾呼號與艦內轉場。航速提示和自動降落通訊處理在 [FlightText.cpp](src/text/FlightText.cpp)，提示文案和排版在 [FlightText.h](src/text/FlightText.h)。 |
| 影片與通訊 | 玩家已確認艦橋影片、通訊換字及片尾字幕殘留修正。含 `sc_141` 在內的八段通訊校時在 [flight.py](tools/flight.py)，播放器交接在 [prepare_ship.py](tools/prepare_ship.py)。通訊語音可由 WC3 單獨播放，停止 VLC 並不足以消音。 |

## 重建與驗證

從乾淨工作區開始時，按 [P1](reports/phase-1.md) 產生 `build/p1/candidates.jsonl`，依 [P3](reports/phase-3.md) 準備固定版本的 wc3enh、libvlcpp、VLC 3.0.21 Win32 SDK、原版遊戲與字型。只在首次建立副本時執行 `python tools/stage_ship.py "原版路徑\Kilrathi_Saga"`。開發工具使用 Windows、Visual Studio x86 C++、Windows SDK、.NET Framework、Python 3.12、Pillow 與 fontTools。

已有副本時，在專案根目錄執行下列命令。完整建置會重新產生 `build/p3/src`、測試 DLL、同步字幕並重建啟動器內嵌清單。修改請放在 `src`、`tools` 或 `translations`。只替換 DLL 會使啟動器的雜湊檢查失敗。

```powershell
.\tools\build_ship.cmd
python tools/check_portable_fonts.py
python tools/check_movies.py
python tools/review_movies.py bdf5942
```

本機已通過 1,277 個飛行文字鍵、40 組儀表樣本、字幕與字型檢查。獨立副本可由啟動器載入 `SCEN0024`。最近一次建置前後共 28 個存檔、索引及設定檔的雜湊一致。專案內的 [飛行回歸測試](tools/check_flight.cpp) 可隨建置重跑。另做的情境模擬與日誌在本機 `build/p11`，未納入 Git。

## 發版邊界

- **Beta 1**　Windows 與 Mac ZIP 在本機 `build/release`，已核對 `SHA256SUMS.txt`。保留這兩包、`build/p10/launcher.tsv` 與 `build/mac-arm64/MacHelper.zip`。遊戲原檔、存檔、SDK 和測試包均不入庫。
- **Windows 預覽**　需要另外打包時，完整建置後執行 `python tools/build_launcher.py --beta`，輸出至 `build/p11`。發給夥伴前先以乾淨副本試裝 GOG 和 Steam，核對 [玩家說明](reports/beta-readme.txt) 與本次版本。
- **Mac**　只支援 Apple 晶片。原生 arm64 工具透過 CrossOver 啟動 Windows 遊戲。現有 [Actions 工作流程](.github/workflows/mac-beta.yml) 可手動執行，自動觸發限 `beta/mac-arm64-1` 指定路徑變更。推送 `main` 不會重建 Mac。下一版先同步清單、[Swift 雜湊](src/mac/Install.swift)與[合包工具](tools/package_mac.py)，再按 [Mac 建置紀錄](reports/mac-compatibility.md) 驗證。Beta 1 工具尚未公證。
