# 《銀河飛將 III》正體中文版 macOS 安裝包

把 GOG／Steam 的 Windows 版 30 週年紀念版裝到 Apple 晶片的 Mac，並套用 [pmanyeh 的正體中文化](https://github.com/pmanyeh/Wing-Commander-3-for-ZH)。
原理、手動步驟與測試範圍都在 `package/安裝與使用說明.html`。

| 路徑 | 說明 |
| --- | --- |
| `build_package.sh` | 打包腳本，輸出 `build/macos-package/WC3-ZH-<版本>-macOS.zip` 與 `.sha256` |
| `package/1_安裝.command` | 安裝程式 |
| `package/2_啟動 中文版.command`、`3_啟動 英文版.command` | 啟動檔 |
| `package/runtime/tools/env.sh` | 共用環境變數與啟動函式 |
| `package/runtime/licenses/README.txt` | 第三方元件與授權 |

中文化出新版時：`macos/build_package.sh <版本> <Mac zip 的 SHA-256>`，重算說明第六節步驟 6 的 `wc3en.dll` 位置與檢查碼，並重新完整測試一次。

遊戲、中文化、Wine 引擎與 DXMT 都不打包，由安裝程式在使用者電腦上下載並核對 SHA-256。
中文化由原作者 pmanyeh 製作，安裝包不夾帶譯文。安裝程式會在使用者的副本修補 `wc3en.dll`（Wine 相容性，見說明第六節步驟 6），找不到要修補的位置時會停止安裝。
