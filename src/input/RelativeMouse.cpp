#include "pch.h"
#include "Display_DX11.h"
#include "input.h"
#include "input_config.h"
#include "wc3w.h"
#include "configTools.h"
#include "input/RelativeMouse.h"

namespace wc::mouse {
static RelativeMouse motion;

bool relative() {
    static const bool enabled = ConfigReadInt_InGame(L"WC3_ZH", L"RELATIVE_MOUSE", 0) == 1;
    return enabled;
}

void reset() { motion.reset(); }

bool steer(long* x, long* y) {
    if (!relative()) return false;
    *x = *y = 0;
    HWND window = *p_wc3_hWinMain;
    if (!window || current_pro_type != PROFILE_TYPE::Space || hWin_Config_Control ||
        *p_wc3_space_pause_game_option_flag || *p_wc3_space_exit_game_option_flag ||
        GetForegroundWindow() != window || IsIconic(window) || !clientWidth || !clientHeight) {
        reset();
        return true;
    }

    // The second flight button diverts the original axes to throttle and
    // roll. Retain that path and discard its offset when steering resumes.
    if (*p_wc3_mouse_button_space & 2) {
        reset();
        return false;
    }

    // Read desktop pixels directly. WM_MOUSEMOVE can still contain a
    // previous warp, or a position scaled to the original 640x480 GUI.
    POINT pos{}, centre{LONG(clientWidth/2), LONG(clientHeight/2)};
    if (!ClientToScreen(window, &centre) || !GetCursorPos(&pos) ||
        ((pos.x != centre.x || pos.y != centre.y) && !SetCursorPos(centre.x, centre.y))) {
        reset();
        return true;
    }

    static const int configured = ConfigReadInt_InGame(L"WC3_ZH", L"MOUSE_SENSITIVITY", 100);
    const int gain = configured >= 25 && configured <= 200 ? configured : 100;
    const auto turn = motion.sample(pos.x, pos.y, centre.x, centre.y, GetTickCount(),
                                    *p_wc3_space_frame_time_ms_x4, gain, Mouse.Is_Y_Axis_Inverted());
    *x = turn.x;
    *y = turn.y;
    *p_wc3_mouse_x_space = WORD(*p_wc3_mouse_centre_x);
    *p_wc3_mouse_y_space = WORD(*p_wc3_mouse_centre_y);
    return true;
}
}
