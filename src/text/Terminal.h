#pragma once
#include <algorithm>
#include <array>
#include <cstdint>
#include <cstring>
#include <iterator>

namespace wc::ui {
struct UiPixel {
    std::uint16_t x, y;
    std::uint8_t ink, background;
};
struct UiLabel {
    int x, y, size;
    unsigned rgb;
    int width;
    const wchar_t* text;
};
struct UiStamp {
    const char* name;
    int w, h;
    const UiPixel* pixels;
    int count;
    // Inherited shadows are erased if present, never required for detection.
    int opaqueCount;
    const UiLabel* labels;
    int labelCount;
    std::uint8_t background[4];
    int colors;

    bool coversText(std::uint8_t c) const {
        return std::find(background, background + colors, c) == background + colors;
    }
};
struct UiAnchor {
    int index, x, y;
    std::uint64_t run;
};
#include "TerminalTable.h"

// The source is the 640x480, palette-indexed GUI, before scaling. Locate text
// independently of the monitor position, aspect ratio and window borders.
struct Match {
    int x = 0, y = 0;
    bool found = false;
};
using Matches = std::array<Match, std::size(stamps)>;

inline bool matches(const UiStamp& s, const std::uint8_t* origin, int pitch) {
    // A pointer may cover part of a word, but not an entire control. Probe
    // distributed ink before checking all pixels of the candidate.
    int misses = 0;
    for (int i = 0; i < 32; ++i) {
        const auto& p = s.pixels[i*s.opaqueCount/32];
        if (origin[p.y*pitch+p.x] != p.ink && ++misses > 10) return false;
    }
    // A short word can match part of a longer heading (notably Run).
    // Its empty button margins must also be clear apart from the cursor.
    if (s.colors == 1) {
        int first = s.w, last = 0;
        for (int i = 0; i < s.opaqueCount; ++i) {
            first = (std::min)(first, int(s.pixels[i].x));
            last = (std::max)(last, int(s.pixels[i].x));
        }
        int foreign = 0;
        for (int y = 4; y < s.h-4; ++y)
            for (int x = 4; x < s.w-4; ++x)
                if ((x < first-2 || x > last+2) && origin[y*pitch+x] != s.background[0]
                    && ++foreign > 192) return false;
    }
    misses = 0;
    const int allowance = (std::min)(192, s.opaqueCount / 3);
    int left = s.w, right = 0, top = s.h, bottom = 0;
    for (int i = 0; i < s.opaqueCount; ++i) {
        const auto& p = s.pixels[i];
        if (origin[p.y*pitch+p.x] == p.ink) continue;
        if (++misses > allowance) return false;
        left = (std::min)(left, int(p.x));
        right = (std::max)(right, int(p.x));
        top = (std::min)(top, int(p.y));
        bottom = (std::max)(bottom, int(p.y));
        if (right-left > 30 || bottom-top > 30) return false;
    }
    return true;
}

struct Finder {
    // Index by two adjacent palette entries. All anchors start on an edge.
    std::array<std::uint16_t, 65536> head{};
    std::array<std::uint16_t, std::size(anchors)> next{};
    Finder() {
        for (unsigned i = 0; i < std::size(anchors); ++i) {
            auto& bucket = head[anchors[i].run & 0xffff];
            next[i] = bucket;
            bucket = std::uint16_t(i + 1);
        }
    }

    Matches find(const std::uint8_t* image, int pitch) const {
        Matches result{};
        if (!image || pitch < 640) return result;
        for (int y = 0; y < 480; ++y) {
            const auto* row = image + y*pitch;
            for (int x = 0; x <= 640-8; ++x) {
                auto link = head[row[x] | (row[x+1] << 8)];
                if (!link) continue;
                std::uint64_t run;
                std::memcpy(&run, row+x, sizeof run);
                for (; link; link = next[link-1]) {
                    const auto& a = anchors[link-1];
                    if (a.run != run || result[a.index].found) continue;
                    const int left = x - a.x, top = y - a.y;
                    const auto& stamp = stamps[a.index];
                    if (left < 0 || top < 0 || left+stamp.w > 640 || top+stamp.h > 480) continue;
                    if (matches(stamp, image+top*pitch+left, pitch))
                        result[a.index] = {left, top, true};
                }
            }
        }
        return result;
    }
};

inline void erase(const UiStamp& s, std::uint8_t* origin, int pitch) {
    for (int i = 0; i < s.count; ++i) {
        const auto& p = s.pixels[i];
        auto& value = origin[p.y*pitch+p.x];
        if (value == p.ink) value = p.background;
    }
}
}
