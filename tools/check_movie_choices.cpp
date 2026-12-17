// Simulate WC3W's two base draws followed by the optional highlight.
#include "../src/text/MovieChoice.h"
#include <cassert>
#include <cstdio>
#include <initializer_list>

int main() {
    using wc::ChoiceStyle;
    using wc::movieChoiceStyle;
    unsigned char dialog[0x270]{};
    // WC3W draws the lower line first (y = 471 - font height), then
    // the upper line (y = 10), then highlights the chosen line.
    constexpr int topY = 10, bottomY = 471 - 18;
    ChoiceStyle lines[2]{};
    auto draw = [&](int y, bool highlight) {
        const int side = y < 240 ? 0 : 1;
        lines[side] = movieChoiceStyle(side, highlight, dialog + (highlight ? 0x70 : 0x170));
    };
    for (int locked : {0, 1}) {
        std::memcpy(dialog + 0x60, &locked, sizeof locked);
        for (int selection : {-1, 0, 1}) {
            std::memcpy(dialog + 0x64, &selection, sizeof selection);
            draw(bottomY, false);
            draw(topY, false);
            if (selection == -1 || !locked) {
                assert(lines[0] == ChoiceStyle::Available && lines[1] == ChoiceStyle::Available);
            }
            if (selection == -1) continue;
            const auto topBefore = lines[0], bottomBefore = lines[1];
            draw(selection == 1 ? topY : bottomY, true);
            assert((lines[0] == ChoiceStyle::Selected) != (lines[1] == ChoiceStyle::Selected));
            const auto other = locked ? ChoiceStyle::Unavailable : ChoiceStyle::Available;
            assert(lines[0] == (selection == 1 ? ChoiceStyle::Selected : other));
            assert(lines[1] == (selection == 0 ? ChoiceStyle::Selected : other));
            if (locked) assert(lines[0] == topBefore && lines[1] == bottomBefore);
        }
    }
    std::puts("Movie choices: first visit and replay, both positions OK");
}
