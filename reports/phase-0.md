# 《銀河飛將 3》30 週年版｜GOG 與 Steam 檔案比對

2026-12-16 · Windows · Kilrathi Saga Enhanced

**兩套安裝可以共用一份繁中翻譯和一套資源處理工具。** 同一場景的英文字幕在兩平台、兩種母帶畫質下逐位元組相同。安裝時保留各自的設定檔，依實際檔案雜湊判斷相容性。此結論適用於本次掃描的版本，尚未驗證遊戲內中文顯示。

| 本機版本 | GOG | Steam |
|---|---|---|
| 遊戲 ID | 1784225157 | 2008740 |
| Build ID | 60245125743161012 | 26745319 |
| 安裝檔案數 | 4,217 | 4,203 |
| 檔案總位元組 | 15,400,964,987 | 15,397,729,312 |
| 平台獨有檔案 | 17 | 3 |

## 逐檔結果

按安裝根目錄的相對路徑配對，比較檔案大小與 SHA-256。共用目錄 36 個，另有 4 個 GOG、1 個 Steam 獨有目錄。目錄列只比較路徑，檔案數不含目錄。

| 相同路徑 | 完全相同 | 內容不同 |
|---|---:|---:|
| `Kilrathi_Saga/` | 4,158 | 1 |
| `DOS/` | 22 | 0 |
| `Extras/` | 19 | 0 |
| 合計 | 4,199 | 1 |

這份 GOG 安裝根目錄包含 DOS 版和四個啟動批次檔。其他 GOG 獨有檔案是平台資料、捷徑、圖示及移除程式等。Steam 獨有的是 `installScript.vdf` 和兩個 `SteamInput/` 檔案。

### 唯一不同的共用檔案

`Kilrathi_Saga/wc3w_en.ini` 只有第 8 行不同。依檔案註解和隨附的 `wc3w_en_readme_v0.16.2.txt`，`UAC_AWARE` 控制存檔與部分設定是否改存到使用者資料夾。

| GOG | Steam |
|---|---|
| `UAC_AWARE=2`，一律轉至 `%appdata%\wc3w_en` | `UAC_AWARE=0`，停用這項轉存功能 |

兩份安裝內的 `wc3w_en.ini` 和 `wc3w_en_ingame.ini` 都記載 `ENABLE_SUBTITLES=0`、`LANGUAGE_REF=0`。這是安裝目錄的設定值，遊戲實際啟動時可能另讀使用者設定。中文化安裝程式應保留玩家設定，避免以整份 INI 覆蓋。

### 中文化相關資源

兩版的 `WC3W.EXE`（檔案版本 `1,2F`）、`wc3en.dll`（`0.16.2.0`）、`libvlc.dll` 與 `libvlccore.dll` 均相同。`Kilrathi_Saga/` 下 17 個 TRE、84 個 IFF、1,882 個 MP4 和 2,088 個 SRT 均跨平台相同，涵蓋 `GAMEFLOW.TRE`、`MISSIONS.TRE`、`GLOBALS.IFF` 及 `DATA/` 下的角色與場景資源。

## 字幕可以共用到什麼程度

比對兩平台的 `Master_FMVs_Source/subtitles/` 及 `Master_FMVs_Upscaled/subtitles/` 共 4,176 份 SRT。按完整檔名分成 1,044 組，全部都有四份相同的 SHA-256，字幕編號、起訖時間和內文也相同。下表只計一次，未重複加總四套檔案。

| 語言 | 檔案 | 時間段 | 內文非空 | 空白 | 含非 UTF-8 內容的檔案 |
|---|---:|---:|---:|---:|---:|
| 英文 | 348 | 2,502 | 2,338 | 164 | 2 |
| 德文 | 348 | 2,502 | 2,337 | 165 | 252 |
| 法文 | 348 | 2,502 | 2,305 | 197 | 294 |

以英文時間軸做繁中底稿，保留空白段落的編號及時間。164 個英文空白段落中，134 個在檔尾，30 個在檔案中間。空白不一定表示漏譯。德、法字幕各有 304、295 個檔案的時間軸與英文不同，校對時應按場景和時間核對。

| 優先校對 | 觀察及建議 |
|---|---|
| `sc_001a.en.srt` 第 63 段，00:06:46,000 | 片頭英文軌混入德文，與德文第 63 段相符，開頭多一個星號。連同第 62 段聽原音，避免重複翻譯。 |
| `sc_084g.en.srt` 第 2 段，00:00:01,666 | 西班牙文稱呼 Señor 含舊字碼。保留原始位元組，轉碼時確認 ñ 正確。 |

第一個測試場景可選 `sc_001a.en.srt`。全片 135 段，125 段有字，首段從 00:02:06,400 開始。兩個平台各測一次 Source 和 Upscaled，檢查中文缺字、標點、折行、同步及還原。此範圍不含 Original FMVs 和 DOS 的字幕機制。

## 重現與查核

使用 Python 3.12 以上，在專案根目錄執行下列 PowerShell 指令。輸出預設寫入 `reports/`，重跑會更新兩份 CSV。可用 `--out` 指定其他輸出目錄。本頁為本次人工整理的紀錄。

```powershell
python tools/compare.py --gog 'D:\MyGames\Gog Galaxy\games\Wing Commander III 30th Anniversary Edition' --steam 'D:\SteamLibrary\steamapps\common\Wing Commander III'
```

- [逐檔大小與 SHA-256](inventory.csv) 包含兩邊獨有的檔案及目錄。以 `status` 篩選 `different`、`gog_only` 或 `steam_only`。
- [字幕比對與校對清單](subtitles.csv) 以 `copies` 和 `distinct_sha256` 檢查四份檔案是否齊全且相同。`empty_ids` 和 `non_utf8_ids` 列出參照檔的字幕編號。
- [唯讀比對工具](../tools/compare.py) 使用 Python 標準函式庫。只讀取遊戲，不啟動遊戲，不寫入遊戲目錄。報表不包含影片、原文字幕或遊戲執行檔。
