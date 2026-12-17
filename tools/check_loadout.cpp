#include "text/Loadout.h"
#include "text/ShipCursor.h"
#include <cstdio>
#include <fstream>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

using namespace wc::loadout;
static void require(bool ok, const char* why) {
    if (!ok) throw std::runtime_error(why);
}

static void checkInk() {
    constexpr int pitch = 704, x = 66, y = 105;
    std::vector<BYTE> game(640*480), copy(pitch*480);
    Ink line;
    for (int pass = 0; pass < 2; ++pass) {
        line.begin(game.data(), y);
        for (int i = 0; i < 50; ++i) game[y*640+x+i] = 240;
        line.finish(game.data());
        require(line.pixels.size() == 50, "repeated paint");
    }
    std::memcpy(&copy[y*pitch], &game[y*640], 640);
    copy[y*pitch+x] = 55;
    require(line.matches(copy.data(), pitch, 0, 480, false), "cursor");
    line.erase(copy.data(), pitch);
    require(copy[y*pitch+x] == 55 && copy[y*pitch+x+1] == 0 && game[y*640+x+1] == 240,
            "restore background");
    require(line.matches(copy.data(), pitch, 0, 50, true), "partial redraw");
    require(!line.matches(copy.data(), pitch, 0, 480, true), "stale text");
    wc::ShipCursorMask mask;
    mask.bgra.assign(50*4, 255);
    mask.index(50, x, y, 1, 1, 640, line.first, line.rows);
    auto changed = [&](int i, int j) {
        return copy[j*pitch+i] != line.background[(j-line.first)*640+i];
    };
    require(mask.update(x, y, changed) && !mask.bgra[3] && mask.bgra[7], "cursor mask");
    require(mask.update(0, 0, changed) && mask.bgra[3], "cursor moved");
}

int main() {
    try {
        wc::checked(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED));
        checkInk();
        require(translate("LOADED: 0/3").zh == L"已掛載 0/3" &&
                translate("LOADED: 3/3").zh == L"已掛載 3/3" &&
                translate("DECOYS: 24").zh == L"誘餌 24" &&
                translate("HARDPOINT: 1").zh == L"掛載點 1", "dynamic values");
        for (auto bad : {"", "DECOYS: ", "LOADED: 7", "LOADED: 1/2/3", "HELLCAT", "NONE?"})
            require(translate(bad).field == Field::Count, "unknown input");
        wc::FontLayer regular(shipFont, shipFamily), pixel(smallFont, smallFamily);
        for (int h : {480, 600, 640, 758, 1007, 1080, 1596, 2160}) {
            float scale = h / 480.f;
            for (auto row : table) {
                std::string input = row.en;
                if (row.field == Field::Loaded) input += " 12/12";
                if (row.field == Field::Point || row.field == Field::Decoys) input += " 123";
                const auto text = translate(input);
                require(text.field == row.field && !text.zh.empty(), row.en);
                if (row.field == Field::Ship)
                    require(text.en == std::wstring(input.begin(), input.end()), row.en);
                Layout layout(text.field, scale);
                auto pixels = layout.render(text, layout.tiny ? pixel : regular);
                int count = 0, right = 0;
                for (UINT i = 3; i < pixels.size(); i += 4) {
                    if (pixels[i] < 128) continue;
                    ++count;
                    if (i/4 % layout.width > text.zh.size()*20*scale) ++right;
                    require(i/4 % layout.width < layout.width-1, row.en);
                }
                require(count && (row.field != Field::Ship || right), row.en);
            }
        }
        // Compact type specimen using the same renderer and native row spacing.
        for (int s : {1, 3}) {
            const int w = 240*s, h = 112*s;
            std::vector<BYTE> preview(w*h*4);
            auto place = [&](int x, int y, const char* value) {
                auto text = translate(value);
                Layout box(text.field, float(s));
                auto data = box.render(text, box.tiny ? pixel : regular);
                for (UINT i = 0; i < box.height; ++i)
                    for (UINT j = 0; j < box.width; ++j) {
                        auto src = &data[4*(i*box.width+j)];
                        if (!src[3]) continue;
                        auto dst = &preview[4*((y*s+i-box.height/2)*w+x*s+j)];
                        for (int c = 0; c < 3; ++c) dst[c] = BYTE(src[c]*src[3]/255);
                        dst[3] = 255;
                    }
            };
            place(8, 18, "HELLCAT V");
            place(8, 48, "THUNDERBOLT VII");
            place(8, 75, "HARDPOINT: 1");
            place(8, 86, "LOADED: 3/3");
            place(8, 97, "DECOYS: 24");
            place(120, 75, "IMAGE REC");
            place(120, 86, "TYPE: Missile");
            place(120, 97, "TACVAL: Medium");
            std::ofstream out("build/p3/ui-tests/loadout-" + std::to_string(s) + ".bgra",
                              std::ios::binary);
            out.write(reinterpret_cast<const char*>(preview.data()), preview.size());
            require(bool(out), "type specimen");
        }
        std::puts("Loadout: 30 entries x 8 heights, dynamic values, cursor, repeated/partial redraw OK");
        return 0;
    } catch (const std::exception& e) {
        std::fprintf(stderr, "Loadout: %s\n", e.what());
    } catch (HRESULT hr) {
        std::fprintf(stderr, "Loadout: %08lx\n", hr);
    }
    return 1;
}
