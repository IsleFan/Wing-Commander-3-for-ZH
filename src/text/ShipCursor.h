#pragma once
#include <cmath>
#include <cstdint>
#include <vector>

namespace wc {
// Map only nontransparent output pixels to the original 640x480 game image.
// The layer is rasterized once. Moving the pointer never re-runs DirectWrite.
class ShipCursorMask {
    struct Ink {
        unsigned offset;
        int x, y;
        std::uint8_t alpha;
    };
    std::vector<Ink> ink;
public:
    std::vector<std::uint8_t> bgra;

    void index(unsigned width, float left, float top, float sx, float sy,
               int guiWidth, int line, int rows) {
        ink.clear();
        for (unsigned i = 3; i < bgra.size(); i += 4) {
            if (!bgra[i]) continue;
            // Sample at output pixel centers, accounting for letterboxing
            // and the text surface's integer position on the swap chain.
            const int x = int(std::floor((left + (i / 4) % width + .5f) / sx));
            const int y = int(std::floor((top + (i / 4) / width + .5f) / sy));
            if (x >= 0 && x < guiWidth && y >= line && y < line + rows)
                ink.push_back({i, x, y, bgra[i]});
        }
    }

    template<class Changed>
    bool update(int mouseX, int mouseY, Changed changed) {
        bool dirty = false;
        for (const auto& p : ink) {
            // Limit the comparison to the cursor sprite's neighborhood so
            // unrelated room animation cannot punch holes in the label.
            const bool covered = std::abs(p.x - mouseX) <= 24 &&
                                 std::abs(p.y - mouseY) <= 24 && changed(p.x, p.y);
            const auto alpha = covered ? 0 : p.alpha;
            if (bgra[p.offset] != alpha) {
                bgra[p.offset] = static_cast<std::uint8_t>(alpha);
                dirty = true;
            }
        }
        return dirty;
    }
};
}
