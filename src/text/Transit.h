#pragma once
#include <string>

namespace wc {
// Only the lift and the room entry/exit reels. Never consume a decision
// click, a jump sequence, or the click that started the transition.
class Transit {
    const int mode;
    bool released = false;
public:
    bool clicked = false;
    Transit(const std::string& scene, int preference)
        : mode(scene=="lift" || scene=="sc_204" || scene=="sc_205" ? preference : 0) {}
    bool skip() const { return mode == 2; }
    bool interactive() const { return mode == 1; }
    bool press(bool focused, bool down) {
        if (!focused || !down) released = focused;
        else if (interactive() && released) clicked = true;
        return clicked;
    }
};
}
