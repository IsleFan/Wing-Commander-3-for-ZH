# 《銀河飛將 III》正體中文化交接

2026-12-22 · 1.0.0 正式包 · Windows 與 Apple 晶片 Mac（CrossOver）

**交付檔**　本機 `build/release/1.0.0/` 內有 `WC3-ZH-1.0.0-Windows.zip`、`WC3-ZH-1.0.0-Mac-AppleSilicon-CrossOver.zip` 及 `SHA256SUMS.txt`。兩包均已驗證 ZIP、SHA-256、使用說明與操作速查卡，377 個中文化檔案逐一相同。發行檔不納入 Git，另於 GitHub Release 發布。

**版本辨識**　Windows 正式包與[輕量安裝](reports/phase-15.md) Preview2 的 SHA-256 相同。先前未含輕量安裝的同版號 Windows 包已移至 `build/release/archive/1.0.0-before-light/`。Mac 採完整獨立安裝，請看 [Mac 使用須知](reports/mac-readme.txt)。

**Windows 主線已通關（瑞秋線）。** 玩家確認在 Alt+O 選擇搖桿並儲存後，Xbox 左類比可正常操控。通關後加入的輸入法、全螢幕及操控選項另外驗證。其他劇情分支、不同結局與 Apple 晶片 Mac 仍分開追蹤。夥伴使用的 Beta 1 未變。

## 接手後怎麼開始

[P14 影片版本](reports/phase-14.md) 在「遊戲設定」切換母帶升頻版與原始母帶版。預設仍用 Upscaled，首次選 Source 時從原版複製並校驗，另需約 6 GB。Windows 遊戲與影片鑑賞室共用選擇。Mac 於 1.0.0 建置時已執行 Actions。

[P13 平台存檔](reports/phase-13.md) 在 Windows「存檔管理 → 平台存檔同步」加入手動雙向複製，並可按副本及平台選擇離開遊戲後自動匯出。預設關閉。兩種隔離目錄已驗證 39 筆進度與索引往返、備份及衝突保護。尚未驗證平台實際上傳或跨機還原。Steam 同時監看本機 GOG 使用的 Roaming 位置，實測前請保留獨立備份。

[P12 啟動器紀錄](reports/phase-12.md) 涵蓋多副本、手動存檔備份與還原、遊戲設定、艦內轉場、操作說明、影片鑑賞、診斷與本機套件更新。**獨立字幕設定、遊戲檔案檢查與修復已擱置。** 原有通訊底色設定保留。

本機直接執行 `build\p3\WC3-ZH.exe`。選取手動存檔並按「繼續遊戲」或「讀取選定紀錄」，進入「值勤紀錄」後按「返回」。複製過的存檔可能改變排序，請核對名稱。也可執行 `tools\continue_ship.cmd` 接續最近進度。單獨執行 `tools\preview_ship.cmd` 會從開場開始。

- **保留進度**　`build\p3\Kilrathi_Saga` 是日常試飛副本。重建前關閉遊戲與啟動器。若需重做副本，先另存整份存檔、索引與 INI。請勿清空 `build` 或直接改動 GOG、Steam 原版。
- **選擇來源**　首次建立副本時會搜尋兩個平台，同時找到就預選 GOG，可改選 Steam 或手動指定。已有副本時直接使用現有進度。切換來源不會覆寫副本。
- **讀檔排錯**　啟動器從存檔 `INFO` 取得光碟編號，搭配從零起算的欄位，例如 `-c2 -w0`。只傳 `-w` 曾造成視窗一閃即逝。若只看到中文、看不到值勤紀錄底圖，檢查 [ShipText.cpp](src/text/ShipText.cpp) 的啟動讀檔色盤初始化。

## 下一輪實飛驗收

12 月 22 日已更新日常副本，舊版在 `build/p12/before-input-20261222-124255`。核對 377 個中文化檔案，40 個 WSG、3 個 INI、1 個 DAT 和 1 個手把配置未變。請在中文輸入法啟用時測試起飛、通訊、Alt+Tab 切回與呼號輸入。從「飛行設定」切換操控裝置，再與 Alt+O 交叉驗證。詳見 [P12](reports/phase-12.md)。

**優先試滑鼠相對移動**　日常副本已更新，舊版在 `build/p12/before-relative-mouse-20261221-163255`。預設沿用傳統搖桿。開啟「飛行設定」→「滑鼠控制模式」→「相對移動（FPS）」，先試 75% 或 100%。瞄準遠方目標，檢查微移、停手、反向、右鍵滾轉與油門、Alt+O、導航圖和切回視窗。模擬測試與讀檔通過，尚待實際飛行。詳見 [P12](reports/phase-12.md)。

| 優先 | 操作與判定 | 目前證據 |
|---|---|---|
| 1 | 箭矢式「設定 1400」時看航速旁的琥珀色提示。用提示鍵解除後，試鍵盤減速和滾輪。正常飛行時提示應消失，不能遮住設定值。 | 原版控制程式可重現持續後燃和側滑對油門的影響。獨立副本已模擬五種操作，九種高度通過排版測試。當次失控的確切原因仍待確認。 |
| 2 | 向勝利號申請降落，羅林斯說話時按 A。進入降落場景後，通訊影像、字幕和語音應停止，其他音效應保留。若降落遭拒，通話應繼續。 | 已用 `sc_79c` 和兩路靜音 DirectSound 緩衝區測試。尚未在任務中聽音確認。 |
| 3 | 從第 3、4 張光碟的實際進度啟動，確認值勤紀錄首幀、存檔名稱、呼號與返回後的任務。 | 第 1、2、4 張有實際讀檔紀錄，第 3 張只驗證過參數。 |
| 3 | 主終端機開啟轉場，分別試左鍵與自動略過電梯、進出艙室，確認劇情和對話仍正常。影片鑑賞室請另試聲音、跳轉和連播。 | 轉場觸發邏輯測試通過，鑑賞室已靜音連播兩次並核對畫面與中文字幕。 |
| 4 | 夥伴回報時記下平台、版本、任務、機型、輸入裝置、操作順序和畫面。若影片出錯，在重新啟動前保留副本的 `wc3w_en.log`。 | Windows 預覽版與 Beta 1 功能有差異。Apple 晶片 Mac 仍待 CrossOver 實機驗證。 |

**操作保持原樣。** 持續後燃按 Esc 下方的 `~` 鍵解除，無須 Shift。自動側滑按主鍵盤的 `/` 解除。按住型則放開 Tab、滑鼠右鍵或 Caps Lock。若無提示仍無法調速，記下「設定」與「航速」是否各自變動，再查按鍵狀態、控制器油門軸和任務限制。不要僅憑 1400 判定玩家誤按。

**另有一筆影片日誌待查。** 本機曾記錄 `sc_95` 分支 3 找不到 `sc_095d.mp4`。已比對 GOG、Steam 和試飛副本的 `Master_FMVs_Upscaled`，三處都只見 a、b、c。尚未確認實際劇情影響。若能重現，先核對場景分支與原版回退流程。這與玩家已確認恢復的 `sc_084` 艦橋影片分開追蹤。

## 已完成與程式入口

| 範圍 | 狀態及定位 |
|---|---|
| 系列譯名 | [譯名表](translations/zh-TW/glossary.tsv) 與[採用原則](translations/zh-TW/README.md#系列譯名)以 WC1 正體中文版對照表為優先，三代台灣手冊補充。人物身分與軍階依三代原文，Temblor Bomb 沿用「震波彈」。本輪修訂 41 部影片的 60 則字幕，時間碼未變。 |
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

本機已通過 1,277 個飛行文字鍵、40 組儀表樣本、字幕與字型檢查。P12 的 GOG、Steam 乾淨副本均通過 [啟動器測試](tools/CheckLauncher.cs)。獨立副本從 36 筆手動存檔選出第 4 張光碟進度，實際載入 `SCEN0043` 和值勤紀錄。日常副本更新前後共 40 個存檔、索引及 INI 的雜湊一致。舊執行檔和 DLL 備份在本機 `build/p12/before-p12-20261221-160804`。專案內的 [飛行回歸測試](tools/check_flight.cpp) 可隨建置重跑。

## 發版邊界

### Windows 1.0.0

僅製作預覽包時，最後一步改用 `python tools/package_windows.py --preview`。正式包已含輕量安裝及完整獨立安裝。

使用已完成建置的隔離副本 `build/p12`，並備妥 `output/pdf` 內含手把與飛行搖桿的 30 週年版速查卡。在獨立 PowerShell 工作階段執行以下命令。指南產生器需要 ReportLab、Pillow 和 Noto Sans TC 靜態字型。

```powershell
$env:WC3_P12_ISOLATED = '1'
python tools/build_launcher.py --check "GOG 安裝目錄\Kilrathi_Saga" --check "Steam 安裝目錄\Kilrathi_Saga"
python tools/build_player_guide.py "D:\git\Fonts\Noto_Sans_TC\static"
python tools/package_windows.py
```

兩平台皆通過獨立安裝、更新及回復、存檔往返、影片版本切換與鑑賞室測試。另從 ZIP 解壓至含中文及空格的新路徑，確認啟動器顯示 1.0.0、辨識兩份原版、預選 GOG，正常關閉後檔案未變。兩份 PDF 各四頁。打包程式會核對內嵌清單及 ZIP 內容，拒絕覆蓋同版號的不同檔案。

### Apple 晶片 Mac 1.0.0

建置分支 `build/mac-arm64-1.0.0`（`4632707`）只更新 Mac 原始碼、圖示及工作流程。[Actions 建置](https://github.com/pmanyeh/Wing-Commander-3-for-ZH/actions/runs/51019500076) 通過 arm64 編譯、模擬安裝、回復、設定與啟動參數測試。合包後已比對 App 內容及執行權限。限 macOS 13 以上，需 CrossOver。啟動器採本機簽章，尚未公證，完整遊戲流程待實機驗證。

使用與 Windows 相同的隔離副本。重建後若清單有變，須先同步 Swift 中的 SHA-256，再重新編譯。以下下載步驟只需在尚未取得該次產物時執行。

```powershell
gh run download 51019500076 -n MacHelper-arm64 -D build/production/mac-arm64
python tools/build_player_guide.py "D:\git\Fonts\Noto_Sans_TC\static" --mac
python tools/package_mac.py --helper build/production/mac-arm64/MacHelper.zip
```

### 先前版本

12 月 22 日已同步系列譯名至日常試飛副本。舊檔備份在 `build/p12/before-wc1-terms-20261222-105531/old`。更新後核對 377 個中文化檔案，37 個 WSG、3 個 INI 及 1 個 DAT 內容未變。獨立副本由「繼續遊戲」載入第四張光碟的 `SCEN0043` 與值勤紀錄，尚未實飛複核新譯名。

- **Beta 1**　Windows 與 Mac ZIP 在本機 `build/release`，已核對 `SHA256SUMS.txt`。保留這兩包、`build/p10/launcher.tsv` 與 `build/mac-arm64/MacHelper.zip`。遊戲原檔、存檔、SDK 和測試包均不入庫。
- **Windows 預覽**　完整建置後執行 `python tools/build_launcher.py --beta`，輸出至 `build/p12`。本機已產生 Windows 預覽 ZIP，未發布。[玩家說明](reports/beta-readme.txt)。
- **Mac P12**　當時僅在本機修改飛行與遊戲設定、Mitchell 及光碟參數。後續已併入 1.0.0 建置。先前的 [Mac 建置紀錄](reports/mac-compatibility.md) 留供參考。
