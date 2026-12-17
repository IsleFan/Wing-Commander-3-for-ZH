# 《銀河飛將 3》P3｜勝利號艦內互動提示

[啟動測試版](../tools/preview_ship.cmd) · [47 條譯文](../translations/zh-TW/ship.tsv) · [譯名表](../translations/zh-TW/glossary.tsv) · [字型設定](../config/typography.json)

## 試玩

1. 在檔案總管連按兩下 `tools\preview_ship.cmd`。啟動的是 GOG 版的獨立副本，使用高畫質影片，設定與存檔留在 `build\p3\Kilrathi_Saga`。
2. 在 Origin 標誌與開場影片各連按兩下滑鼠左鍵即可跳過。若想重看開場，保留了 P2 的正體中文 SRT。影片字幕字型仍由 libVLC 選擇。
3. 在飛行甲板按右鍵切換互動點。畫面下方會顯示「前往飛航管制室」。按左鍵進入後，將游標移到「霍布斯」身上，應顯示 **和「霍布斯」交談**。移到沒有互動的地方，提示會消失。
4. 可將視窗最大化。按 Alt + F4 離開。下次從 GOG 或 Steam 啟動仍是原版。

## 實測結果

| 項目 | 結果 |
| --- | --- |
| 艦內譯文 | P1 的 GAMEFLOW 封裝與外部檔案合計 3,110 筆 TITL 記錄，去重後 47 條，全部有譯文。部分人名及呼號為暫譯 |
| 實機 1018 × 758 | 初版已確認往返飛行甲板的提示與「霍布斯」的交談提示。測過靜態背景、人物動畫、移出、重新選取及艙室轉場 |
| 實機 2880 × 1694 | 最大化後確認「參加任務簡報」置中、描邊正常，還原視窗後可繼續操作 |
| 游標重疊 | 兩種視窗尺寸都確認紅色十字顯示在「前往飛航管制室」的末字上方。小視窗另確認游標移開後文字與描邊恢復，並測過「前往升降梯」和 **和「霍布斯」交談** 之間的切換 |
| 離線字型檢查 | 480、758、1080、1694、2160 五種高度各繪製 47 條，235 次皆有字形且未碰到圖層邊緣 |
| 安裝檔案核對 | GOG、Steam 各核對 P0 清單中 Kilrathi_Saga 的 4,159 個檔案，SHA-256 全部相符 |

依[翻譯規範](../translations/zh-TW/README.md)，19 條提示已為 21 處呼號加上引號。更新後重新建置並完成上述 235 次離線字型檢查。

P3 實機只走訪開場後的飛行甲板與飛航管制室。其餘提示已檢查譯文和字形，仍待進入對應場景確認。[P4 的影片字幕與對話選項](phase-4.md)沿用同一個啟動程式與測試副本。主終端機內頁、飛行 HUD 尚待處理，Steam 版也未另行啟動測試。

## 繪製方式

[ShipText.cpp](../src/text/ShipText.cpp) 只接手 Gameflow 的艦內提示。原遊戲決定互動位置與英文標題，測試版按完整原文查表。每次繪字時記錄原字形改變的像素，保留遊戲自己的畫面資料。上傳顯示時，若至少八成字形像素仍吻合，就在顯示副本還原背景，最後疊上中文。這讓只更新一次的靜態畫面及每幀重畫的角色動畫都能跟隨游標。若遮擋過多、文字未知或字型載入失敗，可能看到原文。

中文使用 DirectWrite 私有字型集合，讀取本機的 `D:\git\Fonts\jf-openhuninn-2.1.ttf`。依遊戲畫面高度換算，1080 高時使用 32 px、2 px 黑邊，最小字級 18 px。標題、位置或視窗尺寸改變時才重新產生文字貼圖。測試版也補上增強補丁中 Direct3D 常數緩衝區指標及數量的初值，解決本機重新編譯後的啟動閃退。

遊戲把游標畫在 640 × 480 的畫面裡。為免後疊的文字蓋住游標，[ShipCursor.h](../src/text/ShipCursor.h) 會把文字及描邊的像素對回遊戲座標，在游標附近比對原始背景。重疊處的文字暫時透明，移開後恢復原本的透明度。建置時會執行[游標測試](../tools/check_ship_cursor.cpp)，用五種尺寸檢查十字形輪廓、停留、移出及遠處畫面變動。

## 重建

本機已建置完成。使用 Visual Studio 的 x86 C++ 工具、Windows SDK、Python 3.12、Pillow、fontTools 及 P1 的 `build/p1/candidates.jsonl`。建置工具檢查本次測試的 WC3W.EXE 雜湊，修改僅套用在建置目錄。保留原始碼及遊戲檔在本機。

| 相依項目 | 本機目錄與版本 |
| --- | --- |
| [Wing Commander III Enhancement Patch](https://github.com/mattwells77/Wing_Commander_III_Enhancement_Patch/tree/7be6298a0c1a4a13fc3be51feeafc8961333b85f) | `references/wc3enh`，v0.16.2，MIT 授權檔已複製到測試版 License_Files |
| [libvlcpp](https://github.com/videolan/libvlcpp/tree/3f9e8d1546771984be7393f660abe4e96e9a93d4) | `references/libvlcpp`，v3.0.0 |
| [VLC 3.0.21 Win32](https://download.videolan.org/pub/videolan/vlc/3.0.21/win32/) | 從 7z 封裝取出 `references/vlc-3.0.21/sdk` |

僅首次建立新副本時執行 `python tools/stage_ship.py "遊戲路徑\Kilrathi_Saga"`。已有副本時工具會停止，避免蓋掉存檔。退出測試版後，修改譯文或字型設定再依序執行下列指令。

```powershell
.\tools\build_ship.cmd
.\tools\build_font_probe.cmd
python tools/check_ship.py
.\tools\preview_ship.cmd
```
