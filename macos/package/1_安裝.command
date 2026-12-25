#!/bin/bash
# 《銀河飛將 III》正體中文版 macOS 安裝程式（WC3-ZH-@VERSION@-macOS）
# 用法：雙擊執行（以對話框操作）
#   進階：1_安裝.command --source <遊戲資料夾 或 GOG 安裝檔 .exe> [--yes]
source "$(dirname "$0")/runtime/tools/env.sh" || exit 1
cd "${ROOT:?}" || exit 1

SOURCE=""; YES=0
while [ $# -gt 0 ]; do
    case "$1" in
        --source) SOURCE="$2"; shift 2 ;;
        --yes) YES=1; shift ;;
        *) echo "未知參數：$1" >&2; exit 2 ;;
    esac
done

WORK="$(mktemp -d)" || exit 1
C=""   # Wine 的 C 槽；設定後，中途失敗會清掉未完成的副本（舊版本不受影響）
cleanup() {
    rm -rf "${WORK:?}"
    [ -z "$C" ] || rm -rf "${C:?}/wc3-gog" "${ENDIR:?}.new" "${ZHDIR:?}.new"
}
trap cleanup EXIT
say()  { echo "▶ $*"; }
fail() {
    echo "✖ $*"
    [ "$YES" = 1 ] || osascript -e 'on run a' -e 'display alert "安裝失敗" message (item 1 of a) as critical' -e 'end run' "$*" >/dev/null 2>&1
    exit 1
}
ask() {  # ask "訊息" "按鈕1" "按鈕2" ... → 印出按下的按鈕
    local msg="$1"; shift
    local btns; btns=$(printf '"%s",' "$@"); btns="${btns%,}"
    osascript -e "button returned of (display dialog \"$msg\" with title \"銀河飛將 III 中文版安裝\" buttons {$btns} default button 1)" 2>/dev/null
}
sha_ok() { [ "$(shasum -a 256 "$1" 2>/dev/null | cut -d' ' -f1)" = "$2" ]; }

# get <說明> <檔名> <網址> <sha256>：找已下載的檔案，沒有就下載；路徑放在 GOT
DL="$RT/downloads"
get() {
    local d
    for d in "$DL" "$ROOT" "$HOME/Downloads"; do
        if [ -f "$d/$2" ] && sha_ok "$d/$2" "$4"; then
            say "$1：使用已下載的 $d/$2"; GOT="$d/$2"; return
        fi
    done
    say "$1：下載 $2 …"
    mkdir -p "$DL"
    curl -L --fail --retry 2 --progress-bar -o "$WORK/download" "$3" ||
        fail "下載失敗（$1）。請確認網路後重試，或用瀏覽器下載 $3 ，放進「下載項目」後重新執行安裝。"
    sha_ok "$WORK/download" "$4" || fail "$1 的檢查碼不符，已捨棄。請重新執行安裝。"
    mv "$WORK/download" "$DL/$2"
    GOT="$DL/$2"
}
# 同一個 APFS 磁碟內用 clone 複製，幾乎不佔空間；不能 clone 時改一般複製
copy() { cp -cRp "$1" "$2" 2>/dev/null || ditto "$1" "$2"; }
ini_set() { LC_ALL=C sed -i '' "s/^$2=[0-9]*/$2=$3/" "$1" && LC_ALL=C grep -q "^$2=$3" "$1" || fail "設定 $(basename "$1") 的 $2 失敗"; }

echo "==== 《銀河飛將 III》正體中文版 macOS 安裝 ===="

# 1. 系統檢查（DXMT 0.81 的 winemetal.so 要求 macOS 15 以上）
OSV=$(sw_vers -productVersion)
[ "${OSV%%.*}" -ge 15 ] || fail "需要 macOS 15 Sequoia 以上（目前 $OSV）"
[ "$(sysctl -n hw.optional.arm64 2>/dev/null)" = 1 ] || fail "只支援 Apple 晶片（M1 以後）的 Mac"
/sbin/mount | grep -F "$(df "$ROOT" | awk 'END{print $1}') on " | grep -q '(apfs' || fail "請把安裝包放在 Mac 內建磁碟（或 APFS 格式的磁碟）再安裝"
say "macOS $OSV，Apple 晶片"
if ! arch -x86_64 /usr/bin/true 2>/dev/null; then
    if [ "$YES" = 1 ] || [ "$(ask "這台 Mac 尚未安裝 Rosetta 2（執行 Wine 必需）。要現在安裝嗎？" "安裝" "取消")" = "安裝" ]; then
        softwareupdate --install-rosetta --agree-to-license || fail "Rosetta 2 安裝失敗"
    else
        exit 0
    fi
fi

# 2. 解除本安裝包的隔離屬性（從網路下載的檔案會有）
xattr -dr com.apple.quarantine "$ROOT" 2>/dev/null

# 3. 既有安裝
if [ -f "$ZHDIR/WC3W.EXE" ] && [ "$YES" != 1 ]; then
    [ "$(ask "已經安裝過了。要重新安裝嗎？（存檔與設定會保留，請先關閉遊戲）" "重新安裝" "取消")" = "重新安裝" ] || exit 0
fi

# 4. 選擇遊戲來源
if [ -z "$SOURCE" ]; then
    KIND=$(ask "請選擇你的《Wing Commander III 30th Anniversary Edition》來源：

• 遊戲資料夾：已安裝好、裡面有 Kilrathi_Saga 的資料夾
• GOG 安裝檔：setup_….exe（.bin 檔要放在同一個資料夾）" "遊戲資料夾" "GOG 安裝檔" "取消")
    case "$KIND" in
        "遊戲資料夾") SOURCE=$(osascript -e 'POSIX path of (choose folder with prompt "選擇遊戲資料夾（裡面有 Kilrathi_Saga）")' 2>/dev/null) ;;
        "GOG 安裝檔") SOURCE=$(osascript -e 'POSIX path of (choose file with prompt "選擇 GOG 安裝檔 setup_….exe")' 2>/dev/null) ;;
        *) exit 0 ;;
    esac
    [ -n "$SOURCE" ] || exit 0
fi
if [ -d "$SOURCE" ]; then
    SOURCE="$(cd "$SOURCE" && pwd -P)"
    [ -f "$SOURCE/Kilrathi_Saga/WC3W.EXE" ] && SOURCE="$SOURCE/Kilrathi_Saga"
    [ -f "$SOURCE/WC3W.EXE" ] || fail "這個資料夾裡找不到 Kilrathi_Saga/WC3W.EXE：$SOURCE"
    case "$SOURCE/" in "$ROOT/"*) fail "請選擇原本的遊戲資料夾，不要選安裝包裡面的副本" ;; esac
    MODE=folder; NEED=10
elif [ -f "$SOURCE" ] && [[ "$SOURCE" == *.[eE][xX][eE] ]]; then
    SOURCE="$(cd "$(dirname "$SOURCE")" && pwd -P)/$(basename "$SOURCE")"
    MODE=installer; NEED=25
else
    fail "無法辨識的來源：$SOURCE"
fi
say "遊戲來源：$SOURCE"
FREE=$(df -g "$ROOT" | awk 'END{print $4}')
[ "$FREE" -ge "$NEED" ] || fail "磁碟空間不足：需要約 $NEED GB，目前剩 $FREE GB"

# 5. Wine 引擎與 DXMT（先在暫存資料夾組好再放到定位）
if [ -f "$ENGINE_DIR/wswine.bundle/.wc3-ready" ]; then
    say "Wine 引擎已安裝"
else
    get "Wine 引擎（約 166 MB）" WS12WineSikarugir10.0_8.tar.xz \
        https://github.com/Sikarugir-App/Engines/releases/download/v1.0/WS12WineSikarugir10.0_8.tar.xz \
        2a6bcf2a3bf13cddf825599b6bc1e3659cbf71e1282c6d77141a92f6ac8d4c68
    WINE_TAR="$GOT"
    get "DXMT 顯示元件（約 35 MB）" dxmt-v0.81.tar.gz \
        https://github.com/3Shain/dxmt/releases/download/v0.81/dxmt-v0.81.tar.gz \
        476e59eccd974c3dc74510ea8a9d8d923684414ff1a67c3c76d919cc05eccbe3
    say "解開 Wine 引擎…"
    NEW="${ENGINE_DIR:?}/new"
    rm -rf "${NEW:?}"
    mkdir -p "$NEW" "$WORK/dxmt"
    tar -xJf "$WINE_TAR" -C "$NEW" && tar -xzf "$GOT" -C "$WORK/dxmt" || fail "解開 Wine 引擎失敗"
    # Wine 內建的 D3D11 會讓遊戲全黑，換成 DXMT（D3D11 → Metal）
    W="$NEW/wswine.bundle/lib/wine"; D="$WORK/dxmt/v0.81"
    for a in i386-windows x86_64-windows; do
        for d in d3d11 dxgi d3d10core winemetal; do cp "$D/$a/$d.dll" "$W/$a/$d.dll" || fail "安裝 DXMT 失敗"; done
    done
    cp "$D/x86_64-unix/winemetal.so" "$W/x86_64-unix/" || fail "安裝 DXMT 失敗"
    touch "$NEW/wswine.bundle/.wc3-ready"
    rm -rf "${ENGINE_DIR:?}/wswine.bundle"
    mv "$NEW/wswine.bundle" "$ENGINE_DIR/" || fail "安裝 Wine 引擎失敗"
    rm -rf "${NEW:?}"
    # 只刪安裝程式自己下載的壓縮檔，使用者放的保留
    rm -f "${DL:?}/WS12WineSikarugir10.0_8.tar.xz" "${DL:?}/dxmt-v0.81.tar.gz"
fi

# 6. 中文化（原作者的發行檔，未修改）
get "中文化 @VERSION@（約 6 MB）" WC3-ZH-@VERSION@-Mac-AppleSilicon-CrossOver.zip \
    https://github.com/pmanyeh/Wing-Commander-3-for-ZH/releases/download/v@VERSION@/WC3-ZH-@VERSION@-Mac-AppleSilicon-CrossOver.zip \
    @CHT_SHA@
rm -rf "${RT:?}/WC3-ZH"
mkdir -p "$RT/WC3-ZH"
ditto -x -k "$GOT" "$RT/WC3-ZH" || fail "解開中文化失敗"
MANIFEST="$RT/WC3-ZH/Files.tsv"; PATCH="$RT/WC3-ZH/Patch"
[ -f "$MANIFEST" ] && [ -f "$PATCH/wc3en.dll" ] || fail "中文化內容不完整"

# 7. 建立 Wine 環境
wineserver -k 2>/dev/null
if [ ! -f "$WINEPREFIX/system.reg" ]; then
    say "建立 Wine 環境（第一次約需 1 分鐘）…"
    wine wineboot -i >/dev/null 2>&1
    wineserver -w
    [ -f "$WINEPREFIX/system.reg" ] || fail "Wine 環境建立失敗"
fi
C="${WINEPREFIX:?}/drive_c"

# 8. 準備遊戲檔案（放在 .new，全部完成才換掉舊的）
rm -rf "${C:?}/wc3-gog" "${ENDIR:?}.new" "${ZHDIR:?}.new"
if [ "$MODE" = installer ]; then
    say "解開 GOG 安裝檔（約 14 GB，需要幾分鐘）…"
    mkdir -p "$C/wc3-gog"
    ( cd "$(dirname "$SOURCE")" && wine "$RT/tools/innoextract.exe" -e -q -d 'C:\wc3-gog' "$(basename "$SOURCE")" ) >"$WORK/inno.log" 2>&1
    wineserver -w
    EXE=$(find "$C/wc3-gog" -iname WC3W.EXE -path '*Kilrathi_Saga*' -print -quit)
    [ -n "$EXE" ] || { tail -5 "$WORK/inno.log"; fail "解開安裝檔失敗。請確認所有 .bin 檔和 .exe 放在同一個資料夾。"; }
    SOURCE="$(dirname "$EXE")"
fi
say "複製遊戲檔案…"
mkdir -p "$ENDIR.new"
for f in "$SOURCE"/*; do
    n=$(basename "$f")
    [ "$n" = Master_FMVs_Source ] && continue      # 原始母帶影片（5.4 GB）沒有中文字幕，不複製
    copy "$f" "$ENDIR.new/$n" || fail "複製 $n 失敗"
done
chmod -R u+w "$ENDIR.new"
rm -rf "${C:?}/wc3-gog"

# verify <類別> <資料夾>：依中文化附的 Files.tsv 平行核對 SHA-256
verify() {
    rm -f "${WORK:?}"/sum.*
    awk -F'\t' -v k="$1" -v o="$WORK/sum." '$1==k && $3!="-" {print $3 "  " $2 > (o NR%8)}' "$MANIFEST"
    ( cd "$2" && printf '%s\0' "$WORK"/sum.* | xargs -0 -n1 -P8 shasum -a 256 -c 2>/dev/null ) >"$WORK/result"
    [ "$(grep -c ': OK$' "$WORK/result")" = "$(cat "$WORK"/sum.* | wc -l | tr -d ' ')" ] && return
    grep -v ': OK$' "$WORK/result" | head -5
    return 1
}
say "核對遊戲檔案（約 6 GB）…"
verify game "$ENDIR.new" || fail "遊戲檔案不完整、已被修改，或不是 30 週年紀念版（GOG／Steam）。請用未修改的原版重新安裝。"

# 9. 修正卡頓：替兩個舊檔補上 NX 相容旗標（各改 1 個位元組）。
#    少了它，Wine 會把所有記憶體設成可執行，影片在 Apple 晶片上只剩約 5 fps。
nx() {
    printf '\001' | dd of="$ENDIR.new/$1" bs=1 seek=223 conv=notrunc 2>/dev/null
    sha_ok "$ENDIR.new/$1" "$2" || fail "修正 $1 失敗"
}
nx WC3W.EXE   c5cea06e240f1c229c1c4b46471e7d28c57e38b2e27f6bdd8a34cd2501a3cd8a
nx XANLIB.DLL e79b6b05c884708f05d7fe1ebda2c9e6556a92c94f1392e77bf2adeb6bdf77ed
# 修正卡死：開啟「音樂增強」時，進過場影片的瞬間切出全螢幕，遊戲會永遠等音樂停止。改用原本的音樂播放方式。
ini_set "$ENDIR.new/wc3w_en.ini" ENABLE_MUSIC_ENHANCEMENTS 0

# 10. 中文版：複製一份英文版再套用中文化
say "套用中文化…"
copy "$ENDIR.new" "$ZHDIR.new" || fail "建立中文版失敗"
ditto "$PATCH" "$ZHDIR.new" || fail "套用中文化失敗"
verify patch "$ZHDIR.new" || fail "中文化檔案核對失敗"
# 修正啟動失敗：Wine 沒有回報 32 位元程式的 NUMA 群組數量，wc3en.dll 會讀到殘留值而越界，
# 有些環境一啟動就結束。把兩處讀取改成 0（DLL 會當成 1 個群組，Mac 都是 1 個）。
LC_ALL=C perl -0777 -pi -e '
    $n += s/\x0f\xb7\x43\x1e(?=\x33\xf6\x66\x85\xc0)/\x31\xc0\x90\x90/g;
    $n += s/\x0f\xb7\x46\x1e(?=\x33\xdb\x89\x5d\xec\x66\x85\xc0)/\x31\xc0\x90\x90/g;
    END { exit($n == 2 ? 0 : 1) }' "$ZHDIR.new/wc3en.dll" || fail "修正 wc3en.dll 失敗"
if [ -d "$ZHDIR" ]; then      # 重新安裝：帶回存檔與設定
    say "保留既有存檔與設定…"
    for f in "$ZHDIR"/*.WSG "$ZHDIR"/*.ini "$ZHDIR/SFOSAVED.DAT"; do
        [ ! -f "$f" ] || cp -p "$f" "$ZHDIR.new/" || fail "保留存檔失敗，舊版本沒有更動"
    done
    [ ! -d "$ZHDIR/controllers" ] || ditto "$ZHDIR/controllers" "$ZHDIR.new/controllers" || fail "保留設定失敗，舊版本沒有更動"
fi
ini_set "$ZHDIR.new/wc3w_en.ini" UAC_AWARE 0          # 存檔放在中文版資料夾，和英文版分開
ini_set "$ZHDIR.new/wc3w_en.ini" ENABLE_MUSIC_ENHANCEMENTS 0   # 重新安裝會帶回舊設定，所以再設一次（原因見步驟 9）
for f in wc3w_en.ini wc3w_en_ingame.ini; do
    ini_set "$ZHDIR.new/$f" ENABLE_SUBTITLES 1        # 中文字幕使用英文字幕軌
    ini_set "$ZHDIR.new/$f" LANGUAGE_REF 0
done

# 11. 影片字幕字型：Wine 的中文後備字型固定找 Noto Sans CJK SC，沒有就顯示方框，改指向粉圓體
FONT=jf-openhuninn-2.1
cp "$PATCH/zh-TW/fonts/$FONT.ttf" "$C/windows/Fonts/" || fail "安裝字型失敗"
wine reg add 'HKLM\Software\Microsoft\Windows NT\CurrentVersion\Fonts' /v "$FONT (TrueType)" /t REG_SZ /d "$FONT.ttf" /f >/dev/null 2>&1 &&
wine reg add 'HKCU\Software\Wine\Fonts\Replacements' /v 'Noto Sans CJK SC' /t REG_SZ /d "$FONT" /f >/dev/null 2>&1 || fail "登記字型失敗"
wineserver -w

# 12. 換上新版本（從這裡開始不再清理 .new，避免誤刪剛帶過去的存檔）
C=""
rm -rf "${ENDIR:?}" "${ZHDIR:?}"
mv "$ENDIR.new" "$ENDIR" && mv "$ZHDIR.new" "$ZHDIR" || fail "放置遊戲檔案失敗"

say "安裝完成。雙擊「2_啟動 中文版.command」開始遊戲"
[ "$YES" = 1 ] || osascript -e 'display dialog "安裝完成！

請雙擊「2_啟動 中文版.command」開始遊戲。" with title "銀河飛將 III 中文版安裝" buttons {"好"} default button 1' >/dev/null 2>&1
exit 0
