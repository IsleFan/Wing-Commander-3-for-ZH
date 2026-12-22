"""Render the release guide with ReportLab and the same Noto Sans TC family as the quick card."""
import argparse
from pathlib import Path

from reportlab.lib.colors import HexColor
from reportlab.lib.utils import ImageReader
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen.canvas import Canvas
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "output/pdf"
W, H = 595, 842
INK, TEAL, SEA, GOLD = "#102A40", "#00696D", "#7CE9D6", "#FFCE69"
BODY, MUTED, RULE, MIST = "#18364D", "#486378", "#C7D8DF", "#EAF6F5"
WHITE = "#FFFFFF"


class Guide:
    platform = "Windows"
    pages = 4

    def __init__(self, fonts):
        for face, name in [("B", "Bold"), ("R", "Regular")]:
            pdfmetrics.registerFont(TTFont(face, str(fonts / f"NotoSansTC-{name}.ttf")))
        OUT.mkdir(parents=True, exist_ok=True)
        self.path = OUT / f"銀河飛將III_使用說明與新增功能_{self.platform}.pdf"
        self.c = Canvas(str(self.path), pagesize=(W, H), pageCompression=1, invariant=True)
        self.c.setTitle("銀河飛將 III｜正體中文版使用說明與新增功能")
        self.c.setAuthor("銀河飛將 III 正體中文化")
        self.c.setSubject(f"{self.platform} 30 週年版｜安裝、操作、存檔與疑難排解")
        self.badge = ImageReader(Image.open(ROOT / "src/launcher/WC3-ZH.ico"))

    def box(self, x, y, w, h, color):
        self.c.setFillColor(HexColor(color))
        self.c.rect(x, H-y-h, w, h, fill=1, stroke=0)

    def text(self, x, y, value, size=11, face="R", color=BODY, width=None):
        length = pdfmetrics.stringWidth(value, face, size)
        if length > (width if width is not None else W-36-x) + .1:
            raise ValueError((value, length, width))
        self.c.setFillColor(HexColor(color))
        self.c.setFont(face, size)
        self.c.drawString(x, H-y, value)

    def page(self, number, title, caption):
        if number > 1:
            self.c.showPage()
        self.c.bookmarkPage(str(number))
        self.c.addOutlineEntry(title, str(number))
        self.box(0, 0, W, 115, INK)
        self.box(0, 112, W, 3, SEA)
        self.c.drawImage(self.badge, 33, H-93, 72, 72, mask="auto")
        self.text(121, 33, "銀河飛將 III     /     WING COMMANDER III     ·     正體中文版", 10, "B", GOLD)
        self.text(120, 69, title, 25, "B", WHITE)
        self.text(121, 94, caption, 10, "R", SEA)
        self.box(36, 794, 523, 1, RULE)
        self.text(36, 815, f"30 週年版    /    {self.platform.upper()}     •     1.0.0", 9, "B", MUTED)
        self.text(511, 815, f"{number:02}  /  {self.pages:02}", 9, "B", TEAL)

    def head(self, y, title, tag):
        self.box(36, y, 4, 18, TEAL)
        self.text(48, y+14, title, 15, "B", INK)
        self.text(555-pdfmetrics.stringWidth(tag, "B", 9), y+13, tag, 9, "B", TEAL)

    def step(self, y, num, title, *lines):
        self.box(36, y, 28, 25, INK)
        self.text(43, y+17, num, 11, "B", SEA)
        self.text(78, y+17, title, 13, "B", INK)
        for i, line in enumerate(lines):
            self.text(78, y+40+i*18, line)

    def row(self, y, topic, *lines):
        self.box(36, y-1, 523, .65, RULE)
        self.text(36, y+20, topic, 11.5, "B", TEAL, 120)
        for i, line in enumerate(lines):
            self.text(164, y+20+i*17, line, 10.8)

    def note(self, y, title, *lines):
        self.box(36, y, 523, 43+17*len(lines), MIST)
        self.text(50, y+22, title, 12, "B", TEAL)
        for i, line in enumerate(lines):
            self.text(50, y+42+i*17, line, 10.7, width=494)

    def build(self):
        self.page(1, "安裝與第一次出擊", "第一次玩從這裡開始。已有舊版中文副本，請先看第 4 頁。")
        self.head(143, "開始前，先確認遊戲版本", "PRE-FLIGHT")
        self.text(36, 188, "請先安裝 GOG 或 Steam 的《銀河飛將 III》Windows 30 週年版。DOS 版無法使用。")
        self.text(36, 208, "適用 Windows 10、11。輕量安裝請預留 100 MB，完整獨立安裝請預留 7 GB。")
        self.box(36, 231, 523, 49, INK)
        for x, label in [(51, "解壓縮整包"), (188, "選原版來源"), (325, "建立中文副本"), (472, "開始遊戲")]:
            self.text(x, 261, label, 12, "B", WHITE)
        for x in (147, 284, 432):
            self.text(x, 261, "→", 14, "B", SEA)
        self.step(302, "01", "關閉遊戲，將整包解壓縮",
                  "選一個可寫入、位於原版遊戲目錄以外的新資料夾。請讓 WC3-ZH.exe 和 Patch",
                  "留在同一層，再雙擊 WC3-ZH.exe。字型已隨附，不必安裝到系統。")
        self.step(388, "02", "到「遊戲檔案」選擇來源",
                  "兩個平台都有安裝時，啟動器會優先選取 GOG。想用 Steam，請改選對應路徑。",
                  "找不到遊戲時，按「手動選擇資料夾」，選安裝目錄或其中的 Kilrathi_Saga。")
        self.step(474, "03", "選擇安裝方式，確認是否「匯入原版遊戲進度」，再按安裝按鈕",
                  "輕量安裝限同一 NTFS 磁碟，請勿改寫共用的 TRE 資料或 MP4 影片。要跨碟",
                  "或完全隔離原版，請選完整獨立安裝。兩種方式都會分開保存中文設定和進度。")
        self.step(560, "04", "查看共用與新增的檔案大小，開始新遊戲或繼續進度",
                  "選「繼續遊戲」會先進入「值勤紀錄」。按「返回」就能回到艦上。",
                  "想讀較早的存檔，請在啟動器核對日期與名稱，再按「讀取選定紀錄」。")
        self.note(667, "為什麼開了中文版，影片還是沒有中文字幕？",
                  "在遊戲內開啟字幕，語言選 English（英文）。本套件使用英文字幕軌顯示正體中文。",
                  "若從商店直接執行原版，請先結束遊戲，再從中文啟動器開啟。")

        self.page(2, "除了中文化，還能做什麼？", "按左側選單找功能。部分選項沿用遊戲原有能力，啟動器讓你在起飛前就能調整。")
        self.head(142, "從勝利號到座艙", "FEATURES")
        self.row(181, "開始遊戲", "直接讀取進度和原有呼號，省去每次從新遊戲走到終端機的步驟。",
                 "想試原版 Mitchell 密技，可在啟動前勾選，只對這一次生效。")
        self.row(239, "遊戲檔案", "自動尋找 GOG 與 Steam。想把不同進度分開，按「另建中文副本」。",
                 "之後請用「切換中文副本」選擇進度。改選原版來源不會切換副本。")
        self.row(297, "存檔管理", "將整組手動紀錄匯出為 ZIP，或複製至平台的本機存檔資料夾。",
                 "可以選擇在遊戲正常退出後自動複製。第一次設定請先看第 4 頁。")
        self.row(355, "遊戲設定", "設定全螢幕、介面與座艙平滑、增強版音樂。按 Alt + Enter 可在",
                 "遊戲中切換顯示方式。預設只在遊戲視窗停用輸入法，避免按鍵失效。")
        self.row(413, "飛行設定", "選滑鼠、鍵盤或搖桿，調整滑鼠轉向和通話底色。座艙會在航速旁",
                 "提示持續後燃及自動側滑狀態，並標出解除按鍵。")
        self.row(471, "影片鑑賞室", "輸入中文台詞或影片編號，即可搜尋 370 段有中文字幕的影片。",
                 "可暫停、拖曳進度，按 Esc 返回。清單含未經歷的分支與結局。")
        self.row(529, "操作說明", "依航行、戰鬥、通訊等類別搜尋快捷鍵。手把配置和不同搖桿的",
                 "按鍵編號，請參閱隨包速查卡第 3、4 頁。")
        self.head(610, "想快點走到下一個艙室？", "TRANSITIONS")
        self.text(36, 655, "「遊戲設定」裡的「艦內轉場動畫」可選沿用設定、按滑鼠左鍵略過，或自動略過。")
        self.text(36, 676, "只略過電梯與進出艙室的銜接片段。劇情和對話選項照常播放。")
        self.note(703, "左鍵略過的用法", "先在艦上主終端機的「控制設定」開啟轉場動畫。進入艙室後，放開左鍵再點一次。")

        self.page(3, "操控、通訊與影片", "先套用適合自己的操控方式，再開啟遊戲。完整按鍵配置見隨包操作速查卡。")
        self.head(141, "飛行設定", "CONTROLS")
        self.row(180, "手把與飛行搖桿", "接好裝置，再選「操控裝置 → 搖桿／手把 → 套用設定」。",
                 "按 Alt + J 檢查左類比 X、Y 軸與按鍵。自訂配置以遊戲內設定為準。")
        self.row(241, "傳統滑鼠", "游標離中心越遠，轉向越快。微調時反應太慢，可先降低滑鼠死區。",
                 "轉向行程越短，滑鼠移動較短距離就能達到最大轉速。")
        self.row(302, "相對移動（FPS）", "移動滑鼠時才輸入轉向，停手就停止輸入。可先試 75% 靈敏度。",
                 "此模式不使用滑鼠死區與行程，仍受戰機本身的轉速上限影響。")
        self.row(363, "通話字幕", "用「通話底色不透明度」預覽效果。0% 完全透明，100% 為實色。",
                 "預設 55%。另已調整部分通訊字幕時間、片尾殘字與語音銜接。")
        self.note(433, "手把可以開火，但機頭不會轉？", "若 Alt + J 的測試十字會動，請回到手動飛行，按 Alt + O 選「搖桿」並儲存。")
        self.head(526, "遊戲設定 → 影片版本", "MASTER FMVs")
        self.row(564, "母帶升頻版", "Upscaled（預設）使用 AI 增強影像，人物輪廓較銳利。",
                 "建立中文副本後即可使用。")
        self.row(623, "原始母帶版", "Source 保留未經 AI 升頻的母帶畫面。第一次選取後按「套用設定」，",
                 "確認原版路徑。輕量安裝可共用影片，完整獨立安裝另需 6 GB。")
        self.note(700, "切換畫質不必重玩", "兩種畫質在同一份中文副本內共用進度。鑑賞室會跟著切換，已匯入的影片會保留。")

        self.page(4, "備份、更新與疑難排解", "先保留一份副本以外的存檔備份，再做跨平台複製、更新或移除。")
        self.head(142, "選擇要保留的進度", "SAVE DATA")
        self.row(180, "先匯出 ZIP", "「存檔管理 → 匯出 ZIP」可帶走手動存檔及名稱索引。請把 ZIP 存在",
                 "副本外。設定及控制器配置需另存 INI、SFOSAVED.DAT 和 controllers。")
        self.row(242, "還原與匯入", "選「還原本機備份」或「匯入存檔 ZIP」。確認後會先備份現有紀錄，",
                 "再整組取代。副本內的備份存放在 WC3-ZH-Backups。")
        self.row(304, "平台存檔同步", "關閉遊戲並等平台下載完畢。「複製到」會取代原版的本機進度，",
                 "「從…匯入」會取代中文副本。兩者都會整組取代，請仔細看方向。")
        self.note(374, "平台雲端狀態請在 GOG 或 Steam 確認",
                  "啟動器只複製本機檔案。「離開遊戲後自動複製」預設關閉，開啟後有新進度且",
                  "正常退出才會複製。遇到衝突時先看日期與路徑，建議先選一個平台使用。")
        self.head(479, "沿用舊副本或改用輕量安裝", "UPDATE")
        self.text(36, 522, "先關閉遊戲並備份。把新版解壓縮到新資料夾，用新版啟動器開啟「更新與關於」，")
        self.text(36, 542, "按「選擇舊副本」，選舊版的 Kilrathi_Saga。核對路徑後按「套用並切換」。")
        self.text(36, 562, "若顯示中文化檔案相同，請在「遊戲檔案」按「切換中文副本」，之後用新版啟動器。")
        self.text(36, 582, "要改用輕量安裝，請先匯出存檔，再選輕量安裝並按「另建中文副本」，最後匯入存檔。")
        self.head(592, "遇到問題時", "TROUBLESHOOTING")
        self.row(630, "航速卡住", "看航速旁的提示。持續後燃請再按 Esc 下方的 ~ 鍵（不用 Shift），",
                 "自動側滑請再按主鍵盤的 /。若是按住型操作，先放開對應按鍵。")
        self.row(693, "回報問題", "從「疑難排解」匯出診斷報告。請附上商店版本、解析度、所在任務、",
                 "操作步驟及截圖。分享前請先遮住個人資料和不想公開的路徑。")
        self.c.save()
        print(self.path)


class MacGuide(Guide):
    platform = "Mac"
    pages = 2

    def build(self):
        self.page(1, "在 Mac 上開始遊戲", "Apple 晶片  /  macOS 13 以上  /  CrossOver  /  Windows 30 週年版")
        self.head(143, "先確認原版能在 CrossOver 中執行", "PRE-FLIGHT")
        self.text(36, 188, "請自備 CrossOver 及 GOG 或 Steam 的 Windows 30 週年版。遊戲與影片由原版提供。")
        self.text(36, 208, "預留 8 GB，選用原始母帶版再預留 6 GB。若系統共用檔案區塊，實際用量可能較少。")
        self.box(36, 231, 523, 49, INK)
        for x, label in [(51,"試跑原版"),(188,"解壓縮整包"),(325,"選擇原版目錄"),(472,"建立副本")]:
            self.text(x,261,label,12,"B",WHITE)
        for x in (147,284,432):
            self.text(x,261,"→",14,"B",SEA)
        self.step(302,"01","準備 CrossOver 容器",
                  "將 CrossOver.app 放在「應用程式」。在容器的 C 槽安裝遊戲，確認能播放",
                  "開場並進入飛行甲板，然後關閉遊戲。請記住這個容器的名稱。")
        self.step(388,"02","解壓縮並開啟 WC3-ZH.app",
                  "請讓 WC3-ZH.app、Files.tsv 和 Patch 留在同一層。若要求選擇套件資料夾，",
                  "請選剛才解壓縮的目錄。若 macOS 阻擋，請先核對來源，保留系統安全設定。")
        self.step(474,"03","選擇原版的 Kilrathi_Saga 資料夾",
                  "在 CrossOver 選擇容器，按 Open C: Drive。在 Finder 找到原版資料夾，拖進",
                  "選取視窗。確認容器及路徑後按「建立副本」，等待驗證完成。")
        self.step(560,"04","開始新遊戲或讀取存檔",
                  "下次請選同一個原版目錄。按「讀取存檔」，從中文副本選手動紀錄，例如",
                  "00000000.WSG。進入「值勤紀錄」後按「返回」。請勿選取 WSG_NDX.WSG。")
        self.note(667,"中文版存在哪裡？",r"在同一個容器的 C:\WC3-ZH-1.0.0。選「開啟副本」即可在 Finder 查看檔案。",
                  "原版及舊版進度會保留在原處。要手動轉移存檔，請先看第 2 頁。")
        self.page(2,"飛行設定與存檔備份","關閉遊戲後，從啟動器選「飛行與遊戲設定」。按「套用設定」儲存變更。")
        self.head(143,"選擇適合自己的操作方式","CONTROLS")
        self.row(185,"操控裝置","可選鍵盤、滑鼠或搖桿／手把。手把能開火卻無法轉向時，",
                 "在飛行中按 Alt + O，選「搖桿」並儲存。按 Alt + J 測試軸向。")
        self.row(246,"滑鼠微調","傳統模式可調整死區與轉向行程。勾選「滑鼠相對移動」後，",
                 "停手就停止輸入轉向。可先試 75% 靈敏度，再依手感調整。")
        self.row(307,"通訊與顯示","可調整通訊底色不透明度、全螢幕、畫面平滑及輸入法。",
                 "速查卡使用 Windows 鍵名，實際按鍵和裝置對應視容器設定而定。")
        self.head(381,"影片和艦內移動","MOVIES")
        self.row(424,"影片版本","預設為 AI 增強的母帶升頻版。選原始母帶版並套用設定，",
                 "首次須匯入影片。切換畫質保留進度。遊戲內請開啟英文字幕軌。")
        self.row(485,"艦內轉場","可沿用遊戲設定、按滑鼠左鍵略過或自動略過。若選左鍵，",
                 "先在艦上終端機開啟轉場動畫。劇情與對話選項仍會播放。")
        self.head(555,"從舊版帶入手動存檔","SAVE DATA")
        self.text(36,598,"關閉遊戲，先把新舊兩邊的 .WSG 檔案分別備份到容器外。複製舊版的手動存檔")
        self.text(36,619,"00000000.WSG 至 00000099.WSG 中已有的檔案，連同索引 WSG_NDX.WSG 整組放入新副本。")
        self.text(36,640,"若兩邊都有進度，請先決定要保留哪一組。混用索引及存檔可能造成紀錄名稱錯置。")
        self.note(680,"相容性與問題回報","本版使用本機簽章，未經 Apple 公證。CrossOver 實機遊戲流程仍待驗證。",
                  "若遇到問題，請附晶片型號、系統與 CrossOver 版本、商店來源、重現步驟和畫面。")
        self.c.save()
        print(self.path)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("fonts", type=Path, help="Directory containing NotoSansTC-Regular.ttf and NotoSansTC-Bold.ttf")
    parser.add_argument("--mac", action="store_true", help="Build the Apple silicon / CrossOver guide")
    args = parser.parse_args()
    (MacGuide if args.mac else Guide)(args.fonts).build()
