# jf open 粉圓 2.1｜高解析度繁中繪字測試

[片頭前三句延長版，約 17.2 秒](../build/font/sc_001a-extended.mp4) · [原時間版，約 15.5 秒](../build/font/sc_001a-preview.mp4) · [試譯字幕](../samples/sc_001a.zh-TW.srt) · [字型設定](../config/typography.json) · [字元檢查](../build/font/coverage.json)

本機來源為 `D:\git\Fonts\jf-openhuninn-2.1.ttf`。測試程式以 DirectWrite 私有字型集合載入檔案，使用 Direct2D 在透明圖層繪製，未安裝系統字型。字型檔及含遊戲素材的預覽影片不放入版控。

## 試排基準

依 16:9 輸出高度等比換算字級，單位為像素。陰影輪廓與字級同步縮放。字幕使用白字黑邊，1080p 的輪廓寬度設為 3 px。

| 用途 | 1920 × 1080 | 2560 × 1440 | 3840 × 2160 |
|---|---:|---:|---:|
| [影片雙行字幕](../build/font/double-1080.png) | 48 | 64 | 96 |
| [選單](../build/font/menu-1080.png) | 32 | 43 | 64 |
| [HUD 中英混排](../build/font/hud-1080.png) | 26 | 35 | 52 |

已用 32 位元程式產生 18 個字型測試圖層，檢查非空和四周留白。片頭影片只用 1080p，合成自本機 Upscaled 影片的 00:02:05,400 至 00:02:22,600。Kilrah 暫譯「基拉星」。介面和雙行樣句僅供試排。

## P2 字幕時間校對

保留前三句的起點，依原音尾音、閱讀時間和下一句間隔調整消失時間。其餘字幕也要逐句校對，避免用同一個秒數延長整部影片。預覽工具會檢查起點、持續時間及下一句起點，包含預覽範圍之外的第 4 句。加上 `--original-timing` 可用英文時間碼重新產生比較版。

| 句次 | 開始 | 原結束 | 新結束 |
|---|---|---|---|
| 1 | 02:06,400 | 02:10,400 | 02:13,333 |
| 2 | 02:13,466 | 02:15,866 | 02:17,433 |
| 3 | 02:17,533 | 02:19,933 | 02:21,600 |

字型 Unicode 對照表有 11,988 個碼位。試排的 84 種字元、95 種 ASCII 可列印字元及 P1 三代原文的 72 種非換行字元全部涵蓋。一代繁中參考語料的 2,089 種字元中只缺「觉」，繁體「覺」有字形。這不保證未來三代全部譯文都不缺字，正式翻譯後需再掃描。

## 整合範圍

[繪字模組](../src/text/FontLayer.h) 已在獨立程式運作。測試片使用 FFmpeg 合成，遊戲內原生 SRT 仍由 libVLC 繪製，無法單靠 SRT 保證選用粉圓。三、四代尚未整合此模組。

三代可評估在 [Display_DX11_Functions.cpp](../references/wc3enh/wc3w_en/Display_DX11_Functions.cpp) 的影片與介面合成後、Present 前加入透明文字圖層。遊戲使用 RGBA 交換鏈，測試程式使用預乘 Alpha 的 BGRA 圖層，整合時需確認混色、視窗縮放及字幕軌切換，避免原字幕和中文重疊。效能測試前先快取重複文字，避免每幀重建排版。

## 重現

使用 Windows、Visual Studio x86 C++ 工具、Windows SDK、Python 3.12、fontTools 和 Pillow。影片預覽另需 FFmpeg。省略 `--game` 只檢查字型及產生圖層。

```powershell
.\tools\build_font_probe.cmd
python tools\font_preview.py --game 'D:\MyGames\Gog Galaxy\games\Wing Commander III 30th Anniversary Edition\Kilrathi_Saga'
```
