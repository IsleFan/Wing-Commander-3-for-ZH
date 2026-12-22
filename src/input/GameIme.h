#pragma once
#include <windows.h>
#include <imm.h>
#pragma comment(lib, "Imm32.lib")

namespace wc {
// Detach only WC3's main window, leaving the shared IME context, controller
// dialogs and the user's keyboard layout untouched. Settings apply on launch.
inline void applyGameIme(HWND hwnd, bool disable) {
    if (hwnd && disable) ImmAssociateContext(hwnd, nullptr);
}
}
