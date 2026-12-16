# 《銀河飛將 3》P2｜片頭正體中文字幕

[播放完整粉圓預覽](../build/p2/sc_001a.zh-TW.mp4) · [正體中文 SRT](../translations/zh-TW/subtitles/sc_001a.zh-TW.srt) · [原編號與時間對照](opening.csv) · [譯名表](../translations/zh-TW/glossary.tsv)

片長約 11 分 22 秒。前兩分鐘是片頭配樂，首句出現在 **02:06.400**。本階段涵蓋 `sc_001a`，從基拉星到布萊爾登上勝利號為止。

依[翻譯規範](../translations/zh-TW/README.md)，第 34、45、94、109、120 則已補上呼號引號。第 17 則的「天使」原本就有引號。125 則字幕的起訖時間與換行均維持不變。

## 看哪個版本

- **粉圓預覽**以 Upscaled 版為底，使用 jf open 粉圓 2.1、48 px 白字、3 px 黑邊，透過 DirectWrite 產生透明圖層後合成到本機預覽。直接播放 MP4 即可。此檔含遊戲畫面及原音，留在本機的 build 目錄。
- **遊戲實測**使用獨立副本與原始影片，透過內建 libVLC 的英文軌載入 UTF-8 正體中文 SRT。字型由播放器選擇。此路徑已能顯示正體中文，尚未指定粉圓。兩種方式都沒有改寫原始遊戲安裝。

## 建議看片段

| 片中時間 | 校對重點 |
|---|---|
| 02:06–02:22 | 前三句沿用確認過的延長版文字和時間碼。 |
| 04:16–04:31 | 基拉西人提到「天使」與「虎之心」，檢查兩行字幕。 |
| 04:49–05:06 | 「遊俠」悼念同袍，布萊爾接著反問「安寧」。 |
| 06:45–06:50 | 英文原檔第 63 段誤混德文。依原音將第 62、63 段重分為正體版第 57、58 段。 |
| 08:09–08:47 | 新聞播報的密集資訊與連續反問。 |
| 09:34–11:10 | 登艦交談、「霍布斯」的處境與僚機對話。 |

## 驗證紀錄

1. 聽過全片原音，135 個原始位置中 125 個有文字。10 個空白位置未聽到需補譯的台詞，保留在對照表。播放用 SRT 連續編號，共 110 則單行、15 則雙行。最密集的一句每秒 6.74 個字，統計不含標點及空白。各段起訖不重疊。
2. 兩種畫質的原始 AAC 音訊雜湊相同。預覽保留原音，影片為 1920 × 1080、30000/1001 fps，共 20,431 格，與 Upscaled 原片一致。粉圓字型涵蓋此稿 462 種字元。
3. 解碼完整預覽，每則檢查出現前一格、首格、中間格、最後一格、消失後一格。以白字與黑邊的亮度差驗證圖層，625 次檢查全部通過。此測試驗證字幕依 SRT 顯示，語音斷句仍以看片校對為準。
4. 在 GOG 檔案建立的測試副本分別啟動 Source 和 Upscaled，目視確認兩者皆能顯示中文，Upscaled 另確認雙行。首次直接啟動曾遇到 WC3EN.dll 錯誤，改以副本資料夾為工作目錄啟動成功。已關閉測試視窗。Steam 以原檔比對與腳本驗證，未另啟遊戲。兩個平台各核對 8 個相關檔案，與 P0 雜湊一致。

## 在本機重現

測試副本只準備片頭所需的母帶影片，請用於片頭校對。兩次啟動請分開執行。啟動器會切入測試目錄，預設使用 Upscaled，副本的存檔及設定留在副本內。

```powershell
.\tools\preview_opening.cmd
.\tools\preview_opening.cmd Source
```

以下是開發用重建指令。需要 Python 3.12、Pillow、fontTools、NumPy、FFmpeg、FFprobe 和 [字型測試環境](typography.md)。本次使用 Intel Quick Sync，沒有相應硬體時可移除 `--qsv`。

```powershell
$game = 'D:\MyGames\Gog Galaxy\games\Wing Commander III 30th Anniversary Edition\Kilrathi_Saga'
.\tools\build_font_probe.cmd
python tools/opening.py "$game" --video --qsv
python tools/check_opening_video.py "$game"
```

首次建立測試副本用 `python tools/stage_opening.py "$game"`。目前已建立，工具遇到現有副本會停止，避免覆蓋設定。若譯文更新，另將正體 SRT 複製到測試副本兩個畫質目錄內的 `subtitles/sc_001a.en.srt`。本階段未製作正式安裝程式，也未修改其他場景。
