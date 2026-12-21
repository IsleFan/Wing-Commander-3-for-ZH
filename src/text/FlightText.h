#pragma once
#include "Loadout.h"
#include <cstring>
#include <map>

namespace wc::flight {
enum class Group { Hud, Nav, Radio, Name, Weapon };
constexpr unsigned radioColor = 0xFFFFFF;
constexpr unsigned speedHintColor = 0xFFDC88;

// Use the final movement flags, not the ship's speed. A ship can still be
// coasting at afterburn speed with the burner already off.
inline const wchar_t* speedHint(BYTE flags, bool burnerToggle, bool slideToggle,
                                bool tab, bool caps, bool mouse) {
    if (flags & 0x40) {
        if (slideToggle) return L"自動側滑  [/] 解除";
        if (caps) return L"側滑中  放開 Caps Lock";
        return L"側滑中  放開側滑鍵";
    }
    if (flags & 0x10) {
        if (burnerToggle) return L"持續後燃  [~] 解除";
        if (tab) return L"後燃中  放開 Tab";
        if (mouse) return L"後燃中  放開右鍵";
        return L"後燃中  放開後燃鍵";
    }
    return nullptr;
}

// WC3 first copies the HUD under the caption, then draws a paletted panel
// over it. Save only those scanlines until the matching text call succeeds.
struct RadioUnderlay {
    BYTE* source = nullptr;
    LONG pitch = 0, first = 0, last = 0;
    BYTE rows[48][640];

    void capture(BYTE* image, LONG stride, RECT clip) {
        source = nullptr;
        if (!image || stride < 640 || clip.top < 0 || clip.bottom >= 480 ||
            clip.top > clip.bottom || clip.bottom - clip.top >= 48) return;
        first = clip.top;
        last = clip.bottom;
        pitch = stride;
        for (LONG y = first; y <= last; ++y)
            std::memcpy(rows[y-first], image+y*pitch, 640);
        source = image;
    }
    bool matches(BYTE* image, LONG stride, LONG y) const {
        return source && source == image && pitch == stride && y >= first && y <= last;
    }
    void restore() {
        if (!source) return;
        for (LONG y = first; y <= last; ++y)
            std::memcpy(source+y*pitch, rows[y-first], 640);
        source = nullptr;
    }
};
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

// WC3 can keep advancing its own subtitle queue after the video has gone
// away. Remember only a clip that actually supplied a timed caption. An
// empty line normally requests fallback; a discarded tail must not do so.
struct RadioResult {
    Line line;
    bool discard = false;
};

inline bool hasRadioSpeaker(std::wstring_view text) {
    return text.find(L"：") != text.npos;
}

class RadioCaptions {
    std::string lastClip;
    const RadioCue* continuation = nullptr;

    static std::string clipName(std::string_view path) {
        path.remove_prefix(path.find_last_of("/\\") + 1);
        return normalize(path.substr(0,path.find_last_of('.')));
    }
public:
    // The native queue can finish before the second speaker starts. Only
    // continue a bounded track identified by both the movie and native text.
    bool following() const { return continuation != nullptr; }
    Line follow(std::string_view path, long long ms) {
        if (!continuation) return {};
        if (path.empty() || clipName(path) != lastClip) {
            continuation = nullptr;
            return {};
        }
        return resolve(continuation->en,path,ms).line;
    }

    RadioResult resolve(std::string_view raw, std::string_view path, long long ms) {
        continuation = nullptr;
        const bool playing = !path.empty();
        if (!playing && lastClip.empty()) return {};
        const auto clip = playing ? clipName(path) : lastClip;
        if (playing && clip != lastClip) lastClip.clear();
        auto key = normalize(raw);
        const bool victory = key.compare(0,8,"victory:") == 0;
        if (victory) key = normalize(std::string_view(key).substr(8));
        const RadioCue* current = nullptr;
        const RadioCue* matched = nullptr;
        for (const auto& cue : radioCues) {
            if (clip != cue.clip) continue;
            if (cue.first) {
                if (matched) break;
                current = nullptr;
            }
            if (key == cue.en) matched = &cue;
            if (cue.ms <= ms) current = &cue;
        }
        if (!matched) return {};
        if (!playing) return {{},true};
        if (matched->until) {
            lastClip = clip;
            continuation = matched;
            // Include VLC startup (-1), the lead-in, handoff and trailing silence.
            if (!current || ms >= current->until) return {{},true};
        }
        if (!current) return {};
        lastClip = clip;
        if (victory && !hasRadioSpeaker(current->zh)) return {{name("Victory") + L"：" + current->zh}};
        return {{current->zh}};
    }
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
            if (hasRadioSpeaker(message)) return {message};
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
    std::vector<BYTE> render(const FontLayer& font, const std::wstring& text, UINT width,
                             UINT height, bool centered, unsigned opacity = 0) const {
        return textBitmap(width, height, [&](ID2D1RenderTarget* target) {
            if (group == Group::Radio && opacity > 0) {
                ComPtr<ID2D1SolidColorBrush> panel;
                checked(target->CreateSolidColorBrush(
                    D2D1::ColorF(0x071321, (std::min)(100u, opacity) / 100.f), &panel));
                const float inset = 2.f * scale;
                target->FillRectangle(D2D1::RectF(0, inset, float(width), height-inset), panel.Get());
            }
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

// Prefer the same row. Some cockpits put SET next to KPS, others stack
// them. Test the completed HUD before using space around the speed readout.
template<class Occupied>
inline bool placeSpeedHint(const Style& style, Piece& hint, RECT speed,
                           int width, int height, Occupied occupied) {
    const int gap = int(std::ceil(style.size()*.5f));
    const int w = int(std::ceil(style.span(hint.text) + style.size()));
    const int h = int(std::ceil(style.size()*2));
    const int step = h+1;
    for (POINT p : {POINT{speed.right+gap,speed.top}, POINT{speed.left-gap-w,speed.top},
                    POINT{speed.left,speed.top+step}, POINT{speed.left,speed.top-step}}) {
        if (p.x<0 || p.y<0 || p.x+w>width || p.y+h>height) continue;
        if (occupied(RECT{p.x,p.y,p.x+w,p.y+h})) continue;
        hint.x=p.x; hint.y=p.y; hint.width=w; hint.height=h; hint.centered=false;
        return true;
    }
    return false;
}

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
