#pragma once
#include "TextBitmap.h"
#include "ShipTable.h"
#include <algorithm>
#include <cstring>
#include <string_view>

namespace wc::loadout {
enum class Field { Ship, Decoys, Point, Loaded, Empty, Locked, Item, Type, Value, Count };
struct Translation { Field field; const char* en; const wchar_t* zh; };
#include "LoadoutTable.h"

struct Text {
    Field field = Field::Count;
    std::wstring zh, en;
};

inline Text translate(std::string_view input) {
    for (const auto& row : table) {
        const std::string_view key(row.en);
        if (input.substr(0, key.size()) != key) continue;
        if (row.field == Field::Ship && input == key)
            return {row.field, row.zh, std::wstring(key.begin(), key.end())};
        if (row.field != Field::Point && row.field != Field::Loaded && row.field != Field::Decoys) {
            if (input == key) return {row.field, row.zh};
            continue;
        }
        auto value = input.substr(key.size());
        while (!value.empty() && value.front() == ' ') value.remove_prefix(1);
        auto number = [](std::string_view s) {
            return !s.empty() && s.find_first_not_of("0123456789") == s.npos;
        };
        if (row.field == Field::Loaded) {
            auto split = value.find('/');
            if (split == value.npos || !number(value.substr(0, split)) ||
                !number(value.substr(split+1))) return {};
        } else if (!number(value)) return {};
        return {row.field, std::wstring(row.zh) + L" " + std::wstring(value.begin(), value.end())};
    }
    return {};
}

inline bool pixelFont(Field field, float scale) {
    return field != Field::Ship && scale <= 1.25f;
}

struct Layout {
    UINT width, height;
    float scale;
    bool tiny;
    Layout(Field field, float s) : scale(s), tiny(pixelFont(field, s)) {
        float span = field == Field::Ship ? 224.f : field == Field::Decoys ? 65.f :
            field == Field::Empty || field == Field::Locked ? 48.f : 94.f;
        width = UINT(std::ceil(span * s));
        height = UINT(std::ceil((field == Field::Ship ? 36.f : 18.f) * s));
    }

    std::vector<BYTE> render(const Text& text, const FontLayer& font) const {
        const bool ship = text.field == Field::Ship;
        const float size = ship ? 20.f*scale : tiny ? 10.f : 9.3f*scale;
        const float stroke = tiny ? 0.f : (ship ? .65f : .38f)*scale;
        return textBitmap(width, height, [&](ID2D1RenderTarget* target) {
            auto draw = [&](const std::wstring& line, float offset, float points, UINT32 color) {
                font.draw(target, line, D2D1::RectF(offset + std::ceil(stroke), 0,
                          float(width), float(height)), points, stroke, color,
                          DWRITE_TEXT_ALIGNMENT_LEADING);
            };
            draw(text.zh, 0, size, menuColor);
            if (ship) draw(text.en, text.zh.size()*size + 8.f*scale, 11.f*scale, 0xB7D5E6);
        });
    }
};

// Observe a single call to the native 640x480 text painter. Keep the original
// backing store intact, including for partial redraws and repeated calls.
struct Ink {
    static constexpr int width = 640, height = 480, rows = 36;
    struct Pixel { int x, y; BYTE before, after; };
    std::vector<Pixel> pixels;
    std::vector<BYTE> background;
    int first = 0;
    float center = 0;

    void begin(const BYTE* frame, int y) {
        first = std::clamp(y-4, 0, height-rows);
        background.assign(frame+first*width, frame+(first+rows)*width);
        // Repainting in place can leave the common part of two strings unchanged.
        for (auto p : pixels) {
            if (p.y < first || p.y >= first+rows) continue;
            auto& c = background[(p.y-first)*width+p.x];
            if (c == p.after) c = p.before;
        }
        pixels.clear();
    }

    void finish(const BYTE* frame) {
        int low = height, high = 0;
        for (int i = 0; i < rows*width; ++i) {
            const BYTE after = frame[first*width+i];
            if (background[i] == after) continue;
            int y = first+i/width;
            pixels.push_back({i%width, y, background[i], after});
            low = (std::min)(low, y);
            high = (std::max)(high, y);
        }
        center = (low+high+1)*.5f;
    }

    bool matches(const BYTE* frame, int pitch, int start, int count, bool visible) const {
        if (pixels.empty()) return false;
        size_t found = 0;
        for (auto p : pixels) {
            BYTE c = frame[p.y*pitch+p.x];
            found += c == p.after || (visible && (p.y < start || p.y >= start+count)
                                      && c == p.before);
        }
        return found*4 >= pixels.size()*3;
    }

    void erase(BYTE* frame, int pitch) const {
        for (auto p : pixels) {
            auto& c = frame[p.y*pitch+p.x];
            if (c == p.after) c = p.before;
        }
    }
};
}
