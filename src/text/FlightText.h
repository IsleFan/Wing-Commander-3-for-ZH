#pragma once
#include "Loadout.h"
#include <map>

namespace wc::flight {
enum class Group { Hud, Nav, Radio, Name, Weapon };
struct Entry { Group group; const char* en; const wchar_t* zh; };
#include "FlightTable.h"

inline std::string normalize(std::string_view raw) {
    std::string key;
    bool gap = false;
    for (unsigned char c : raw) {
        if (c == ' ' || c == '\r' || c == '\n' || c == '\t') {
            gap = !key.empty();
            continue;
        }
        if (gap) key.push_back(' ');
        gap = false;
        key.push_back(char(c >= 'A' && c <= 'Z' ? c+32 : c));
    }
    return key;
}

inline const wchar_t* find(Group group, const std::string& key) {
    using Key = std::pair<Group, std::string>;
    static const auto index = [] {
        std::map<Key, const wchar_t*> m;
        for (auto& row : entries) m.emplace(Key(row.group, normalize(row.en)), row.zh);
        return m;
    }();
    auto it = index.find({group, key});
    return it == index.end() ? nullptr : it->second;
}

inline std::wstring name(std::string_view raw) {
    if (auto value = find(Group::Name, normalize(raw))) return value;
    return std::wstring(raw.begin(), raw.end());
}

inline bool number(std::string_view raw) {
    if (!raw.empty() && raw.front() == '-') raw.remove_prefix(1);
    return !raw.empty() && raw.find_first_not_of("0123456789") == raw.npos;
}

// Values that change every frame are drawn from individually cached digits.
struct Line {
    std::wstring label, digits, suffix;
    bool empty() const { return label.empty(); }
    std::wstring full() const { return label+digits+suffix; }
};

inline Line translate(Group group, std::string_view raw) {
    const size_t start = raw.find_first_not_of(" \r\n\t");
    if (start == raw.npos || raw.find_first_of("%") != raw.npos) return {};
    raw = raw.substr(start, raw.find_last_not_of(" \r\n\t")-start+1);
    for (unsigned char c : raw) if (c > 126 || c < 32) return {};
    const auto key = normalize(raw);
    if (auto exact = find(group, key)) return {exact};
    const size_t colon = raw.find(':');
    if (group == Group::Radio) {
        if (colon == raw.npos || colon == 0) return {};
        auto body = raw.substr(colon+1);
        auto bodyKey = normalize(body);
        if (auto message = find(group, bodyKey)) {
            // A scripted exchange may already identify the actual speaker.
            if (bodyKey.find("victory: ") == 0 || bodyKey.find("thrakath: ") == 0 ||
                bodyKey.find("rollins:") == 0 || bodyKey.find("eisen: ") == 0 ||
                bodyKey.find("thrakath - ") == 0) return {message};
            return {name(raw.substr(0,colon)) + L"：" + message};
        }
        return {};
    }
    if (group == Group::Hud) {
        if (auto known = find(Group::Name, key)) return {known};
        if (auto weapon = find(Group::Weapon, key)) return {weapon};
        // The native weapon formatter adds the remaining count after the name.
        // Restrict this to weapon records so a ship name ending in a digit and
        // a comm menu number at the start of a line keep their original meaning.
        const auto last = key.rfind(' ');
        if (last != key.npos && number(std::string_view(key).substr(last+1))) {
            if (auto weapon = find(Group::Weapon, key.substr(0,last)))
                return {std::wstring(weapon) + L" ", std::wstring(key.begin()+last+1,key.end())};
        }
        if (key.back() == '*') {
            if (auto item = find(group, key.substr(0,key.size()-1)))
                return {std::wstring(item) + L"*"};
        }
        const auto space = raw.find(' ');
        if (space != raw.npos && number(raw.substr(0,space))) {
            auto item = normalize(raw.substr(space+1));
            auto value = find(Group::Hud, item);
            if (!value) value = find(Group::Name, item);
            if (value) return {std::wstring(raw.begin(),raw.begin()+space) + L" " + value};
        }
    }

    // Match the native printf templates, keeping live numbers and names.
    static const auto formats = [] {
        std::vector<const Entry*> out;
        for (auto& row : entries)
            if (std::strchr(row.en,'%') && row.en[0]!='%') out.push_back(&row);
        return out;
    }();
    for (auto ptr : formats) {
        const auto& row = *ptr;
        if (row.group != group) continue;
        std::string_view format(row.en);
        const auto token = format.find('%');
        if (!token || token == format.npos) continue;
        const std::wstring_view translated(row.zh);
        if (format.substr(token) == "%s") {
            if (colon == raw.npos || normalize(raw.substr(0,colon)) !=
                normalize(format.substr(0,format.find(':')))) continue;
            std::wstring label(translated.substr(0,translated.find(L'%')));
            auto arg = raw.substr(colon+1);
            while (!arg.empty() && arg.front() == ' ') arg.remove_prefix(1);
            auto value = normalize(arg);
            if (auto text = find(Group::Nav, value)) return {label + text};
            // Some mission titles append a sortie number to the system name.
            const auto split = value.rfind(' ');
            if (group == Group::Nav && format == "mission : %s" && split != value.npos &&
                number(std::string_view(value).substr(split+1))) {
                if (auto system = find(Group::Nav, value.substr(0,split)))
                    return {label + system + std::wstring(value.begin()+split,value.end())};
            }
            return {label + name(arg)};
        }
        if (key.compare(0,token,format.substr(0,token))) continue;
        std::wstring label(translated.substr(0,translated.find(L'%')));
        auto tail = std::string_view(key).substr(token);
        if (format.substr(token) == "%d.%d.%d") {
            auto a = tail.find('.'), b = tail.rfind('.');
            if (a == b || !number(tail.substr(0,a)) || !number(tail.substr(a+1,b-a-1)) ||
                !number(tail.substr(b+1))) continue;
        } else {
            if (format.substr(token) == "%dm") {
                if (tail.empty() || tail.back() != 'm') continue;
                tail.remove_suffix(1);
                if (number(tail)) return {label, std::wstring(tail.begin(),tail.end()),
                                          std::wstring(translated.substr(translated.find(L'%')+2))};
                continue;
            }
            if (!number(tail)) continue;
        }
        return {label,std::wstring(tail.begin(),tail.end())};
    }
    return {};
}

struct Style {
    Group group;
    float scale;
    unsigned color;
    bool tiny() const { return group != Group::Radio && scale <= 1.25f; }
    float size() const {
        if (group == Group::Radio) return 14.f*scale;
        return tiny() ? 10.f : 9.25f*scale;
    }
    float advance() const { return std::ceil(size()*.66f); }
    float stroke() const { return tiny() ? 0.f : (group==Group::Radio ? .85f : .4f)*scale; }
    float span(const std::wstring& text) const {
        float units = 0;
        for (wchar_t c : text) units += c >= 128 ? 1.f : c == ' ' ? .36f : .75f;
        return std::ceil(size()*units);
    }
    std::vector<BYTE> render(FontLayer& font, const std::wstring& text, UINT width,
                             UINT height, bool centered) const {
        return textBitmap(width, height, [&](ID2D1RenderTarget* target) {
            const auto align = centered ? DWRITE_TEXT_ALIGNMENT_CENTER : DWRITE_TEXT_ALIGNMENT_LEADING;
            font.draw(target, text, D2D1::RectF(centered ? 0.f : std::ceil(stroke()),0,
                      float(width),float(height)), size(),stroke(),color,align);
        });
    }
};

struct Piece {
    std::wstring text;
    int x, y;
    UINT width, height;
    bool centered;
};

// Work in output pixels. Keep menu indices in the same row as their command
// and leave the original percentage column (90 native pixels to the right) free.
inline std::vector<Piece> layout(const Style& style, const Line& line, float x, float centerY,
                                 float screenWidth, float screenHeight) {
    const float size = style.size(), pad = std::ceil(style.stroke())+1;
    const UINT h = UINT(std::ceil(size*2));
    const int top = int(std::round(centerY-h*.5f));
    std::vector<Piece> out;
    if (line.empty() || centerY < 0 || centerY >= screenHeight) return out;
    if (style.group == Group::Radio) {
        const UINT width = UINT((std::min)(screenWidth,style.span(line.label)+2*pad+size));
        out.push_back({line.label, int(std::round((screenWidth-width)*.5f)),top,width,h,true});
        return out;
    }
    const float step = style.advance();
    const float prefix = style.span(line.label);
    if (x + prefix + step*line.digits.size() + style.span(line.suffix) > screenWidth+1) return {};
    auto place = [&](const std::wstring& text, float extent, bool digit) {
        out.push_back({text, int(std::round(x-pad)), top,
            UINT(std::ceil(extent + 2*pad + (digit ? size*.28f : size))), h, digit});
        x += extent;
    };
    place(line.label,prefix,false);
    for (auto c : line.digits) place(std::wstring(1,c),step,true);
    if (!line.suffix.empty()) place(line.suffix,style.span(line.suffix),false);
    return out;
}
}
