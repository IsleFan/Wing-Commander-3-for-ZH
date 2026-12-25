#!/bin/bash
# 打包 macOS 安裝包 WC3-ZH-<版本>-macOS.zip（輸出在 build/macos-package/，已在 .gitignore）
# 用法：macos/build_package.sh [中文化版本] [中文化 Mac zip 的 SHA-256]
#   預設 1.0.0。新版的 SHA-256 見原作者發行頁的 SHA256SUMS.txt。
# 第三方檔案從官方來源下載並比對 SHA-256，快取在 build/macos-package/cache/。
# 遊戲、中文化、Wine 引擎與 DXMT 都不打包，由安裝程式在使用者電腦上處理。
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
VERSION="${1:-1.0.0}"
CHT_SHA="${2:-5fb48d71c52f8b5e6b7effdccbc2c276ea2741af798afe49511a9c610ca83472}"
[ "$VERSION" = 1.0.0 ] || [ $# -ge 2 ] || { echo "其他版本需要一併提供 SHA-256" >&2; exit 2; }
DIST="$(dirname "$HERE")/build/macos-package"; CACHE="$DIST/cache"; NAME="WC3-ZH-$VERSION-macOS"; STAGE="$DIST/$NAME"
mkdir -p "$CACHE" "$DIST"
TMP="$(mktemp -d)"; trap 'rm -rf "${TMP:?}"' EXIT

fetch() {  # fetch <檔名> <網址> <sha256>
    [ -f "$CACHE/$1" ] || curl -L --fail --silent --show-error -o "$CACHE/$1" "$2"
    [ "$(shasum -a 256 "$CACHE/$1" | cut -d' ' -f1)" = "$3" ] || { echo "$1 的 SHA-256 不符，請刪除 $CACHE/$1 後重試" >&2; exit 1; }
}
INNO=innoextract-1.9-windows.zip
WINE=wine-staging-11.21-osx64.tar.xz       # 只取裡面的 dylib，給 Sikarugir 引擎用
fetch $INNO https://github.com/dscharrer/innoextract/releases/download/1.9/$INNO 6989342c9b026a00a72a38f23b62a8e6a22cc5de69805cf47d68ac2fec993065
fetch $WINE https://github.com/Gcenx/macOS_Wine_builds/releases/download/11.21/$WINE d7bcd5abf4df27aae397a7898aef074fea4a2e0b51e0a55aa9659517bbf9d452

# 1. 範本（@VERSION@、@CHT_SHA@ 換成實際值）
[ ! -e "$STAGE/prefix" ] || { echo "$STAGE 裡有已安裝的遊戲，請先移走" >&2; exit 1; }
rm -rf "${STAGE:?}"
ditto "$HERE/package" "$STAGE"
find "$STAGE" -name .DS_Store -delete
find "$STAGE" -type f -exec env LC_ALL=C sed -i '' "s/@VERSION@/$VERSION/g; s/@CHT_SHA@/$CHT_SHA/g" {} +
chmod +x "$STAGE"/*.command

# 2. innoextract
ditto -x -k "$CACHE/$INNO" "$TMP/inno"
cp "$TMP/inno/innoextract.exe" "$STAGE/runtime/tools/"
mkdir -p "$STAGE/runtime/licenses/innoextract"
cp -R "$TMP/inno/license/"* "$TMP/inno/README.txt" "$TMP/inno/VERSION.txt" "$STAGE/runtime/licenses/innoextract/"

# 3. 引擎用的 dylib：Wine 11.21 套件 lib/ 下的 dylib，加上 GStreamer 的 GLib／GStreamer 函式庫
LIBS="$STAGE/runtime/wine/sk10/libs"; mkdir -p "$LIBS"
tar -xJf "$CACHE/$WINE" -C "$TMP"
L="$TMP/Wine Staging.app/Contents/Resources/wine/lib"
find "$L" -maxdepth 1 -name '*.dylib' -exec cp -a {} "$LIBS/" \;
for n in libffi.7 libglib-2.0.0 libgmodule-2.0.0 libgobject-2.0.0 libgstaudio-1.0.0 libgstbase-1.0.0 libgstreamer-1.0.0 \
         libgsttag-1.0.0 libgstvideo-1.0.0 libiconv.2 libintl.8 liborc-0.4.0 libpcre2-8.0 libz.1; do
    [ -e "$LIBS/$n.dylib" ] || cp -L "$L/GStreamer.framework/Versions/1.0/lib/$n.dylib" "$LIBS/"
done

# 4. 壓縮
cd "$DIST"
rm -f "$NAME.zip" "$NAME.zip.sha256"
ditto -c -k --sequesterRsrc --keepParent "$NAME" "$NAME.zip"
shasum -a 256 "$NAME.zip" | tee "$NAME.zip.sha256"
