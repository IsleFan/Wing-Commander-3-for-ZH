#pragma once
#include "FlightText.h"

namespace wc::briefing {
enum class Role { Title, Body, EmptyBrief, EmptyList, Board, Pilot, Notice, Player,
                  Slot, Save, Spec, Launch, Exit };
struct Entry { Role role; const char* en; const wchar_t* zh; };
#include "BriefingTable.h"

inline std::wstring translate(Role role, std::string_view raw) {
    if (role == Role::Exit)
        return flight::translate(flight::Group::Radio, raw).label;
    if (role == Role::Player) {
        // Do not reinterpret a custom callsign as a wingman or a heading.
        if (raw != "NOT LOGGED IN") return {};
        role = Role::Board;
    }
    for (const auto& row : entries) {
        if (row.role != role) continue;
        std::string_view key(row.en);
        auto token = key.find("%d");
        if (token == key.npos) {
            if (key == raw) return row.zh;
        } else if (raw.substr(0, token) == key.substr(0, token)) {
            auto tail = key.substr(token+2);
            if (raw.size() <= token+tail.size() || raw.substr(raw.size()-tail.size()) != tail)
                continue;
            auto digits = raw.substr(token,raw.size()-token-tail.size());
            if (digits.empty() || digits.find_first_not_of("0123456789") != digits.npos) continue;
            std::wstring result(row.zh);
            result.replace(result.find(L"%d"), 2, std::wstring(digits.begin(), digits.end()));
            return result;
        }
    }
    return {};
}

struct Text {
    Role field;
    std::wstring zh;
    bool dim;
};

struct Layout {
    UINT width, height;
    float scale;
    bool tiny;
    static bool centered(Role role) { return role == Role::Notice || role == Role::Exit; }
    Layout(Role role, float s) : scale(s), tiny(s <= 1.25f && !centered(role)) {
        width = UINT(std::ceil((centered(role) ? 640.f : role == Role::Slot ? 70.f :
                               role == Role::Save ? 360.f : 256.f)*s));
        height = UINT(std::ceil((centered(role) ? 32.f : 22.f)*s));
    }
    std::vector<BYTE> render(const Text& text, const FontLayer& font) const {
        if (text.field == Role::Exit) {
            const flight::Style radio{flight::Group::Radio, scale, flight::radioColor};
            return radio.render(font, text.zh, width, height, true);
        }
        const bool center = text.field == Role::Notice;
        const float size = center ? 14.f*scale : tiny ? 10.f : 10.f*scale;
        const float stroke = tiny ? 0.f : .5f*scale;
        const unsigned color = text.dim ? 0x91A8B9 : text.field == Role::Title ? 0xFFFFFF : menuColor;
        return textBitmap(width, height, [&](ID2D1RenderTarget* target) {
            font.draw(target, text.zh, D2D1::RectF(std::ceil(stroke),0,float(width),float(height)),
                      size, stroke, color, center ? DWRITE_TEXT_ALIGNMENT_CENTER :
                      DWRITE_TEXT_ALIGNMENT_LEADING);
        });
    }
};
}
