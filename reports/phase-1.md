# 《銀河飛將 3》繁體中文化｜P1 工具驗證

2026-12-16 · GOG 60245125743161012 · Steam 26745319 · Windows 版 Kilrathi Saga Enhanced

**建議沿用波蘭專案的資源解析器和一代的字型轉換器，三代的影片字幕先使用現有英文軌。** 兩套安裝的文字擷取結果一致。封裝測試已通過檔案層級的驗證，遊戲內繁中顯示、實際讀取順序和可用行寬仍需實測。

[P0 雙平台比對](phase-0.md) · [驗證統計](phase-1.json) · [重跑工具](../tools/phase1.py)

## 1. 取得的版本與可用範圍

| 來源及本機位置 | 版本與授權依據 | 採用方式 |
|---|---|---|
| [paxiu1984 三代翻譯工具包](https://steamcommunity.com/sharedfiles/filedetails/?id=3835644944) · `references/polish/` | 作者在 Steam 的「For translators」及「Credits and license」列明 `Dla_tlumaczy` 工具為 GPL v3。整份波蘭文補丁另有非商用限制，壓縮包內未見獨立 GPL 授權檔。 | 只用核對過的解析、編碼與字型模組。保留原始 ZIP 及解出的譯者手冊與工具，不安裝波蘭文補丁。 |
| [lightgreentw/wc1_CHT](https://github.com/lightgreentw/wc1_CHT/tree/6114fb1ab65b5c9007ee0312edef03e72d9b5d1d) · `references/wc1_CHT/` | `6114fb1` · GPL v3。字型各有自己的條款，這次測的夜照飛附 `BDF/nightgazer_LICENSE.txt`。 | 實測 BDF 轉 CZHT，參考翻譯查表、混合繪字和中文折行。保留一代的人名、呼號表作為編輯參考。 |
| [mattwells77 三代 Enhancement Patch](https://github.com/mattwells77/Wing_Commander_III_Enhancement_Patch/tree/7be6298a0c1a4a13fc3be51feeafc8961333b85f) · `references/wc3enh/` | MIT · `wc3w_en_v0.16.2`（`7be6298`）。`version.h` 為 0.16.2.0，與 P0 的 DLL 版本號相同。 | 核對字幕、語言與繪製路徑。沒有重新編譯 DLL，也未驗證編譯成品逐位元組相同。 |

波蘭文 ZIP 的 SHA-256 為 `419425ad0754dd3792ee8580354dabeb465258990145b457e24ee80fcd713adf`。已驗證下載完整性及 ZIP 內各檔案 CRC。兩版均符合 `manifest.txt` 中 91 個既有檔案的大小與 CRC32，另 3 個新增目標均不存在。這只驗證原始資料相容性。第三方來源、字型產物和遊戲原文留在已排除版控的 `references/` 和 `build/`。

## 2. 資源解析與回寫實測

使用 `tre.py`、`rp.py`、`lzwx.py`、`lzwenc.py`、`iffx.py`、`units.py`、`fonts.py`。工具會先檢查 ZIP 雜湊，直接從 ZIP 載入指定模組。讀取原檔後，所有改動和測試封包只存在記憶體與專案暫存目錄。

| 檔案 | 未壓縮 | LZW | RefPack | 合計 | 可原樣重建的 FORM | 含候選文字的項目 |
|---|---:|---:|---:|---:|---:|---:|
| GAMEFLOW.TRE | 22 | 5 | 54 | 81 | 79 | 51 |
| MISSIONS.TRE | 115 | 17 | 115 | 247 | 219 | 119 |

- 328 個項目全部解碼，長度符合索引。22 個 LZW 項目另經重新壓縮及解碼，內容一致。其餘 30 個非 FORM 項目保留原始內容，未把它們列為解析失敗。
- 兩個 TRE 在無修改的情況下重新組裝，與原檔逐位元組一致。298 個內嵌 FORM、82 個 DATA 下的 IFF 及 GLOBALS.IFF 都通過解析後原樣序列化比對。
- 各選一個原本以 RefPack 壓縮的項目，將 GAMEFLOW 第 24 項的變長標題和 MISSIONS 第 138 項的固定欄位各改為 `P1 TEST`（索引從 0 起算）。測試封包把改過的項目改存為未壓縮資料。重新解包後，兩個測試值都可讀回，其餘項目的解碼內容全部相同。尚未在遊戲內啟動測試封包。
- `build.py`、`finalbuild.py`、`loose.py` 分別引用未附的 `tr`、`tr7`、`trall`，且多支腳本含作者的 Linux 絕對路徑。`verify.py` 也沒有完整處理 LZW。專案工具自行處理路徑、驗證與測試封裝，沒有直接執行上游建置腳本。

## 3. 實際擷取範圍

| 來源 | 候選位置 | 不重複字串 |
|---|---:|---:|
| GAMEFLOW.TRE | 1,663 | 89 |
| MISSIONS.TRE | 3,171 | 525 |
| DATA/GAMEFLOW，44 個 SCEN 加 VICTORY | 1,493 | 47 |
| DATA/PROFILE，34 個人物檔 | 594 | 334 |
| DATA/PROFILE/sound，2 個檔案 | 35 | 35 |
| DATA/OBJECTS，1 個檔案 | 0 | 0 |
| **合計，跨來源去重** | **6,956** | **672** |

`THRAKATC.IFF` 中相鄰的三個 MSGS 區塊各有 10 筆，依序是英、法、德。依手冊通用規則初次擷取有 6,976 筆。核對後只把英語區塊列入候選清單，另兩個區塊仍驗證能原樣回寫。篩選規則依這一版檔案的 SHA-256 生效，版本不同會停止。

**672 是目前能辨識的相異原文數量。** 同一句話可能出現在不同角色和場景，也可能同時存在於 TRE 和外部 IFF。翻譯應保留 `id` 對應的來源、項目、節點路徑及記錄序號，並保留格式代碼。此數字未涵蓋 P0 的影片字幕、其他 TRE、圖像、系統字串或未識別的區塊。

依 `units.py` 的寫入格式，`obj32` 及 `text40` 的文字上限為 31 位元組，`cock34` 為 19，`dmg16` 為 14，皆已預留結尾零值。建議把繁中譯文放在獨立 UTF-8 對照表，避免直接把長譯文塞入舊欄位。正式回填前還需驗證外部 IFF 與 TRE 的載入優先序。

## 4. 中文顯示與字幕

### 遊戲內文字

`GLOBALS.IFF` 的九組字型高度為 5、8、9、12、17、26 像素，索引表各有 260 至 770 項。索引數不等於可任意替換的字元數。波蘭版透過置換少量單位元組字碼加入字母，無法據此判定能容納繁中文字集。

以一代 `tools/bdf_to_czht_fnt.py` 加 `--target-charset unicode` 實測。12 像素粗體、15 像素各有 17,084 和 17,092 個非空字形，「銀河飛將」「虎之心」及抽測標點都有筆畫。兩者的 ASCII 可列印範圍皆無非空字形。英數沿用原生繪字或另配字型，另測 5 至 9 像素的狹窄區域。CZHT 格式需要對應的繪字程式，不能直接取代三代的 GLOBALS.IFF。

一代 [wc1cht.cpp](https://github.com/lightgreentw/wc1_CHT/blob/6114fb1ab65b5c9007ee0312edef03e72d9b5d1d/src/wc1cht.cpp) 的第 609、1507、1649、1809、1896 行分別可查 CZHT、翻譯查找、ASCII、折行與繪字。`wc1zh.trs` 使用一代自己的雜湊鍵，三代需要重建文字對照與畫面定位。

### 真人影片

- [Mod_Display.cpp 第 254–262 行](https://github.com/mattwells77/Wing_Commander_III_Enhancement_Patch/blob/7be6298a0c1a4a13fc3be51feeafc8961333b85f/wc3w_en/Mod_Display.cpp#L254-L262) 讀取 `ENABLE_SUBTITLES` 和 `LANGUAGE_REF`，接受 0、1、2。
- [libvlc_Movies.cpp 第 620–682 行](https://github.com/mattwells77/Wing_Commander_III_Enhancement_Patch/blob/7be6298a0c1a4a13fc3be51feeafc8961333b85f/wc3w_en/libvlc_Movies.cpp#L620-L682) 依英、德、法軌名選取字幕。第 507 行另以 marquee 顯示分支文字，第 1008 行停用飛行中小影片的字幕。只翻 SRT 無法涵蓋這些畫面。
- 本機有 FreeType 與字幕解碼外掛。`libvlc_Common.cpp` 的字型參數是註解，實際建立 VLC 執行個體時未指定中文字型。原版影片另走 `Mod_Movies.cpp` 的繪製流程。P2 先測母帶影片，無需先升級或更換 DLL。

**P2 驗收建議**　將獨立保存的 `sc_001a.zh-TW.srt` 在工作副本映射為 `sc_001a.en.srt`，啟用英文字幕軌。從 00:02:06,400 觀察首句，核對中英混排、雙行、標點及第 62–63 段，再測兩種畫質。保留原 INI 和存檔位置，結束時比對還原雜湊。

## 5. 重跑與產物

Python 3.12，使用已下載的參考資料。若從乾淨工作區重建，將上表兩個 Git 儲存庫放在所列位置並切換到指定提交，將作者 ZIP 原樣放到 `references/polish/Spolszczenie_WC3_Kilrathi_Saga.zip`。無需安裝波蘭文補丁。

```powershell
python -I tools/phase1.py 'D:\MyGames\Gog Galaxy\games\Wing Commander III 30th Anniversary Edition\Kilrathi_Saga'
python -I tools/phase1.py 'D:\SteamLibrary\steamapps\common\Wing Commander III\Kilrathi_Saga'
```

每次重跑都會更新 `build/p1/summary.json` 和 `build/p1/candidates.jsonl`。候選檔含原文，只供本機研究，請將譯文另存。兩平台的統計及候選檔分別逐位元組一致，候選檔 SHA-256 為 `2050bb711c8f9ac952e833da55e42752736164e476d7429f9683aa72227d5734`。兩邊各抽取 2,208 個相關檔案重新核對 P0 雜湊，均無變更。
