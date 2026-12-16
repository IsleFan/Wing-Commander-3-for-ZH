// Standalone test for the cursor/label overlap, without launching WC3.
#include "../src/text/ShipCursor.h"
#include <cassert>
#include <cstdio>

static void check(int w, int h) {
    const float scale = h / 480.f;
    const float guiLeft = (w - 640 * scale) / 2;
    const int left = int(std::round(guiLeft));
    const int top = int(std::round(443 * scale));
    const int width = int(std::round(640 * scale));
    const int height = int(std::ceil(32 * scale));
    wc::ShipCursorMask layer;
    layer.bgra.resize(width * height * 4);
    for (unsigned i = 3; i < layer.bgra.size(); i += 4)
        layer.bgra[i] = std::uint8_t((i / 4) % 256);
    const auto original = layer.bgra;
    layer.index(width, left - guiLeft, float(top), scale, scale, 640, 443, 32);
    // A cross near the last character of the flight control label. A second
    // changed region far from the cursor simulates unrelated room animation.
    auto cross = [](int x, int y) {
        return (std::abs(x - 363) <= 1 && std::abs(y - 456) <= 11) ||
               (std::abs(x - 363) <= 11 && std::abs(y - 456) <= 1);
    };
    auto changed = [&](int x, int y) {
        assert(x >= 0 && x < 640 && y >= 443 && y < 475);
        return cross(x, y) || x < 100;
    };
    assert(layer.update(363, 456, changed));
    assert(!layer.update(363, 456, changed));
    for (int j = 0; j < height; ++j) {
        for (int i = 0; i < width; ++i) {
            const auto a = 4 * (j * width + i) + 3;
            const int x = int(std::floor((left + i + .5f - guiLeft) / scale));
            const int y = int(std::floor((top + j + .5f) / scale));
            assert(layer.bgra[a] == (cross(x, y) ? 0 : original[a]));
        }
    }
    assert(layer.update(320, 300, changed));
    assert(layer.bgra == original);
    std::printf("%dx%d: OK\n", w, h);
}

int main() {
    check(640, 480);
    check(1018, 758);
    check(1920, 1080);
    check(2880, 1694);
    check(3840, 2160);
}
