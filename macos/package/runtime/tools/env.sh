# 共用環境變數（由安裝／啟動腳本 source）
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd -P)"
[ -f "$ROOT/runtime/tools/env.sh" ] || { echo "無法判斷安裝包位置" >&2; exit 1; }
RT="$ROOT/runtime"
# Wine 引擎：Sikarugir Wine 10.0 rev 8 ＋ DXMT 0.81，由安裝程式下載。
# 官方 Wine 10/11 在 Apple Silicon 上執行 32 位元程式會隨機當機（WineHQ bug 60494），所以不用。
ENGINE_DIR="$RT/wine/sk10"
export DYLD_FALLBACK_LIBRARY_PATH="$ENGINE_DIR/libs:/usr/lib"
export WINEPREFIX="$ROOT/prefix"
export WINEDEBUG="${WINEDEBUG:--all}"
export WINEDLLOVERRIDES="mscoree,mshtml="
export PATH="$ENGINE_DIR/wswine.bundle/bin:$PATH"
ENDIR="$WINEPREFIX/drive_c/GOG Games/Wing Commander III/Kilrathi_Saga"   # 英文版
ZHDIR="$WINEPREFIX/drive_c/WC3-ZH-@VERSION@"                              # 正體中文版

play() {  # play <遊戲資料夾>
    if [ ! -f "$1/WC3W.EXE" ]; then
        osascript -e 'display alert "尚未安裝" message "請先執行「1_安裝.command」。"' >/dev/null 2>&1
        echo "尚未安裝，請先執行「1_安裝.command」"; exit 1
    fi
    cd "$1" || exit 1
    echo "遊戲執行中，請勿關閉此視窗（遊戲內按 Command+X 再按 Y 離開）"
    DXMT_LOG_PATH=none wine WC3W.EXE '/movies_path=Master_FMVs_Upscaled\' >"$ROOT/遊戲紀錄.log" 2>&1
    wineserver -k
    echo "已結束，可以關閉此視窗"
}
