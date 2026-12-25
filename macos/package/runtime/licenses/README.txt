本安裝包使用的第三方元件與授權
================================

本安裝包「不含」任何《Wing Commander III》遊戲檔案。遊戲需由使用者自備正版
（GOG 或 Steam 的 Windows 版 30th Anniversary Edition）。遊戲名稱、角色及商標歸原權利人所有。
本安裝包為玩家自製，與 Electronic Arts、Origin Systems、GOG、Valve、Apple、CodeWeavers 無關。

【安裝時才下載，不隨安裝包附帶；下載後以 SHA-256 核對】

1. Wine 10.0（Sikarugir 建置，rev 8）— 安裝到 runtime/wine/sk10/wswine.bundle
   授權：GNU LGPL 2.1 以上  https://www.winehq.org/license
   來源：https://github.com/Sikarugir-App/Engines （v1.0）
   原始碼：https://github.com/Sikarugir-App/wine 、https://gitlab.winehq.org/wine/wine
   安裝時的改動：d3d11、dxgi、d3d10core、winemetal 換成下列 DXMT 的檔案。

2. DXMT 0.81 — 安裝到上述引擎內
   授權：GNU LGPL 2.1 以上
   來源與原始碼：https://github.com/3Shain/dxmt （v0.81，未修改）

3. 《銀河飛將 III》正體中文化 @VERSION@ — 解開到 runtime/WC3-ZH
   原作者：https://github.com/pmanyeh/Wing-Commander-3-for-ZH （發行版 v@VERSION@，未修改）
   內含 wc3enh（MIT，見 runtime/WC3-ZH/Patch/License_Files/wc3enh-MIT.txt）、
   粉圓體與 Fusion Pixel 字型（SIL OFL 1.1，見 runtime/WC3-ZH/Patch/zh-TW/fonts）。

【隨安裝包附帶】

4. Wine 引擎所需的函式庫 — runtime/wine/sk10/libs
   FreeType、MoltenVK、GStreamer、GLib、GnuTLS、SDL2 等，取自 WineHQ macOS 套件 11.21
   （https://github.com/Gcenx/macOS_Wine_builds），未修改；各自依其原專案授權
   （FTL/GPLv2、Apache 2.0、LGPL、zlib 等）。

5. innoextract 1.9 — runtime/tools/innoextract.exe
   授權：zlib；內含 Boost、liblzma、libstdc++ 執行期，授權全文見 licenses/innoextract/
   來源：https://github.com/dscharrer/innoextract/releases/tag/1.9 （官方 Windows 版，未修改）

【對遊戲檔案的改動】
   只改使用者自己電腦上的副本：WC3W.EXE 與 XANLIB.DLL 各 1 個位元組（補上 NX 相容旗標，修正卡頓）。
   原始遊戲資料夾不會被更動。
