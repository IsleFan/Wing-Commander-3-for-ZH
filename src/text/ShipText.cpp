// Compiled alongside the Win32 WC3 Enhancement Patch, v0.16.2.
#include "pch.h"
#include "Display_DX11.h"
#include "wc3w.h"
#include "memwrite.h"
#include <wrl/client.h>
// wc3enh targets Vista. This translation unit uses the Windows 10 font API.
#undef NTDDI_VERSION
#define NTDDI_VERSION NTDDI_WIN10_RS2
#include "text/TerminalRender.h"
#include "text/Loadout.h"
#include "text/MovieChoice.h"
#include "text/ShipCursor.h"
#include "ShipTable.h"
#include <memory>
#include <mutex>
#include <vector>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

namespace {
using wc::checked;
using wc::ChoiceStyle;
using wc::ComPtr;

// WIC is only needed on cache misses. The game can already own an STA or MTA.
struct Apartment {
    HRESULT hr = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    ~Apartment() { if (SUCCEEDED(hr)) CoUninitialize(); }
};

struct Label {
    const wchar_t* text = nullptr;
    UINT w = 0, h = 0;
    DWORD line = 0;
    std::unique_ptr<DrawSurface> pixels;
    wc::ShipCursorMask mask;
};
Label cache;
bool pending = false;
bool disabled = false;
struct Change { UINT x, y; BYTE before, after; };
std::vector<Change> changes;
constexpr UINT rows = 32;
BYTE background[rows][GUI_WIDTH];

Label raster(const wchar_t* text, DWORD line, int choice = -1, ChoiceStyle style = ChoiceStyle::Available,
             LONG movieHeight = 0) {
    Apartment apartment;
    if (apartment.hr != RPC_E_CHANGED_MODE) checked(apartment.hr);
    wc::FontLayer font(shipFont, shipFamily);
    float x, y, sx, sy;
    surface_gui->GetPosition(&x, &y);
    surface_gui->GetScaledPixelDimensions(&sx, &sy);
    const bool movie = choice >= 0;
    if (movie) {
        x = y = 0;
        sx = float(clientWidth) / GUI_WIDTH;
        sy = float(clientHeight) / GUI_HEIGHT;
    }
    const float scale = sy * GUI_HEIGHT / referenceHeight;
    const float size = (std::max)(18.f, menuSize * scale);
    const float stroke = (std::max)(1.f, menuOutline * scale);
    const UINT width = UINT(std::round(sx * GUI_WIDTH));
    const UINT height = UINT(std::ceil(size * 2));
    auto data = wc::textBitmap(width, height, [&](ID2D1RenderTarget* target) {
        const bool selected = style == ChoiceStyle::Selected;
        const unsigned color = selected ? choiceSelected :
            style == ChoiceStyle::Unavailable ? choiceUnavailable : choiceAvailable;
        const std::wstring display = selected ? std::wstring(L"【") + text + L"】" : text;
        font.draw(target, display, D2D1::RectF(0, 0, float(width), float(height)),
                  size, stroke, movie ? color : menuColor);
    });
    const float margin = (std::max)(height / 2.f, (float(clientHeight) - movieHeight) / 4.f);
    const float center = movie ? (choice == 0 ? margin : clientHeight - margin)
                               : y + (line + 13.f) * sy;
    const float top = std::clamp(center - height / 2.f, y, y + GUI_HEIGHT * sy - height);
    const float left = std::round(x), upper = std::round(top);
    Label label{text, clientWidth, clientHeight, line};
    label.pixels = std::make_unique<DrawSurface>(left, upper, width, height, 32, 0);
    if (!label.pixels->isTexture()) throw E_FAIL;
    GetD3dDeviceContext()->UpdateSubresource(label.pixels->GetTexture(), 0, nullptr,
                                             data.data(), width * 4, 0);
    if (!movie) {
        label.mask.bgra = std::move(data);
        label.mask.index(width, left - x, upper - y, sx, sy, GUI_WIDTH, line, rows);
    }
    return label;
}

// Terminal captions are baked into 8-bit artwork. Detect the original ink
// before changing anything, then remove it only from the GUI upload copy.
struct TerminalLayer {
    std::unique_ptr<DrawSurface> pixels;
    wc::ShipCursorMask mask;
    int left = 0, top = 0;
    UINT width = 0, height = 0;

    void update(const wc::ui::UiStamp& stamp, wc::ui::Match pos, BYTE* image, int pitch) {
        float x, y, sx, sy;
        surface_gui->GetPosition(&x, &y);
        surface_gui->GetScaledPixelDimensions(&sx, &sy);
        if (sx <= 0 || sy <= 0) throw E_FAIL;
        const int l = int(std::round(x + pos.x*sx)), t = int(std::round(y + pos.y*sy));
        const UINT w = UINT(std::round(stamp.w*sx)), h = UINT(std::round(stamp.h*sy));
        const bool fresh = !pixels || left != l || top != t || width != w || height != h;
        if (fresh) {
            Apartment apartment;
            if (apartment.hr != RPC_E_CHANGED_MODE) checked(apartment.hr);
            wc::FontLayer font(shipFont, shipFamily);
            mask.bgra = wc::ui::render(stamp, font, w, h);
            mask.index(w, l-x, t-y, sx, sy, GUI_WIDTH, 0, GUI_HEIGHT);
            pixels = std::make_unique<DrawSurface>(float(l), float(t), w, h, 32, 0);
            if (!pixels->isTexture()) throw E_FAIL;
            left = l; top = t; width = w; height = h;
            Debug_Info("Terminal UI: %s at %d,%d", stamp.name, pos.x, pos.y);
        }
        wc::ui::erase(stamp, image + pos.y*pitch + pos.x, pitch);
        const bool moved = mask.update(*p_wc3_mouse_x, *p_wc3_mouse_y, [&](int i, int j) {
            return stamp.coversText(image[j*pitch+i]);
        });
        if (fresh || moved)
            GetD3dDeviceContext()->UpdateSubresource(pixels->GetTexture(), 0, nullptr,
                                                     mask.bgra.data(), w * 4, 0);
    }
};
TerminalLayer terminal[std::size(wc::ui::stamps)];
wc::ui::Matches lastUi{};

void clearTerminal() {
    for (auto& layer : terminal) if (layer.pixels) layer = {};
    lastUi = {};
}

void uploadTerminal(BYTE* image, LONG pitch, int first, int count) {
    if (!surface_gui || !image || pitch < GUI_WIDTH || !clientWidth || !clientHeight) {
        clearTerminal();
        return;
    }
    // Partial blits retain cleaned scanlines in the D3D staging texture.
    // Recover only the untouched rows of the previous upload for matching.
    if (count < GUI_HEIGHT) {
        for (size_t i = 0; i < lastUi.size(); ++i) {
            if (!lastUi[i].found) continue;
            const auto& stamp = wc::ui::stamps[i];
            for (int j = 0; j < stamp.opaqueCount; ++j) {
                const auto& p = stamp.pixels[j];
                int y = lastUi[i].y + p.y;
                if (y >= first && y < first + count) continue;
                auto& c = image[y*pitch + lastUi[i].x + p.x];
                if (c == p.background) c = p.ink;
            }
        }
    }
    static const wc::ui::Finder finder;
    lastUi = finder.find(image, pitch);
    for (size_t i = 0; i < lastUi.size(); ++i) {
        auto& layer = terminal[i];
        if (!lastUi[i].found) {
            if (layer.pixels) layer = {};
            continue;
        }
        try {
            layer.update(wc::ui::stamps[i], lastUi[i], image, pitch);
        } catch (...) {
            layer = {};
            lastUi[i] = {};
            Debug_Info_Error("Original terminal text retained: %s", wc::ui::stamps[i].name);
        }
    }
}

using wc::loadout::Field;
struct LoadoutLayer {
    wc::loadout::Ink ink;
    wc::loadout::Text text;
    int x = 0;
    bool active = false, visible = false;
    Label label;
    int left = 0, top = 0;

    void update(BYTE* image, int pitch, int first, int count) {
        const bool matched = active && ink.matches(image, pitch, first, count, visible);
        visible = false;
        if (!matched) return;
        float gx, gy, sx, sy;
        surface_gui->GetPosition(&gx, &gy);
        surface_gui->GetScaledPixelDimensions(&sx, &sy);
        const float scale = (std::min)(sx, sy);
        if (scale < 1.f) return;
        const wc::loadout::Layout layout(text.field, scale);
        const int l = int(std::round(gx + x*sx));
        const int t = int(std::round(gy + ink.center*sy - layout.height*.5f));
        const bool fresh = !label.pixels || left != l || top != t ||
            label.w != clientWidth || label.h != clientHeight;
        if (fresh) {
            Apartment apartment;
            if (apartment.hr != RPC_E_CHANGED_MODE) checked(apartment.hr);
            wc::FontLayer face(layout.tiny ? wc::loadout::smallFont : shipFont,
                               layout.tiny ? wc::loadout::smallFamily : shipFamily);
            Label next;
            next.w = clientWidth;
            next.h = clientHeight;
            next.mask.bgra = layout.render(text, face);
            next.mask.index(layout.width, l-gx, t-gy, sx, sy, GUI_WIDTH, ink.first, ink.rows);
            next.pixels = std::make_unique<DrawSurface>(float(l), float(t), layout.width,
                                                        layout.height, 32, 0);
            if (!next.pixels->isTexture()) throw E_FAIL;
            label = std::move(next);
            left = l;
            top = t;
            Debug_Info("Loadout field %d at %d,%d", int(text.field), l, t);
        }
        ink.erase(image, pitch);
        const bool moved = label.mask.update(*p_wc3_mouse_x, *p_wc3_mouse_y, [&](int i, int j) {
            return image[j*pitch+i] != ink.background[(j-ink.first)*GUI_WIDTH+i];
        });
        if (fresh || moved)
            GetD3dDeviceContext()->UpdateSubresource(label.pixels->GetTexture(), 0, nullptr,
                                                     label.mask.bgra.data(), layout.width*4, 0);
        visible = true;
    }
};
LoadoutLayer loadout[int(Field::Count)];

void drawLoadout(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
                 char* text, BYTE* palette) {
    LoadoutLayer* line = nullptr;
    if (text && x < GUI_WIDTH && y < GUI_HEIGHT && buffer && buffer->db && buffer->db->buff &&
        buffer->db->rc_inv.left == GUI_WIDTH-1 && buffer->db->rc_inv.top == GUI_HEIGHT-1) {
        try {
            auto result = wc::loadout::translate(text);
            // Point starts a new left panel. Empty slots omit the item details.
            if (result.field == Field::Point) {
                for (int i = int(Field::Loaded); i < int(Field::Count); ++i)
                    loadout[i].active = false;
            }
            if (result.field != Field::Count) {
                line = &loadout[int(result.field)];
                line->active = false;
                if (line->text.zh != result.zh || line->text.en != result.en)
                    line->label = {};
                line->text = std::move(result);
                line->x = int(x);
                line->ink.begin(buffer->db->buff, int(y));
            }
        } catch (...) {
            line = nullptr;
        }
    }
    wc3_draw_text_to_buff(buffer, x, y, font, text, palette);
    if (line) {
        try {
            line->ink.finish(buffer->db->buff);
            line->active = true;
        } catch (...) {
            line->active = false;
        }
    }
}

void uploadLoadout(BYTE* image, int pitch, int first, int count) {
    bool onPage = false;
    for (size_t i = 0; i < lastUi.size(); ++i)
        if (lastUi[i].found && !std::strcmp(wc::ui::stamps[i].name, "154_0")) onPage = true;
    for (auto& line : loadout) {
        if (!onPage) {
            line.visible = false;
            continue;
        }
        try {
            line.update(image, pitch, first, count);
        } catch (...) {
            line.visible = false;
            Debug_Info_Error("Original loadout text retained for field %d", int(line.text.field));
        }
    }
}

void drawTitle(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
               char* text, BYTE* palette) {
    auto original = [&] { wc3_draw_text_to_buff(buffer, x, y, font, text, palette); };
    if (!disabled && text && surface_gui && y <= GUI_HEIGHT - rows &&
        buffer && buffer->db && buffer->db->buff &&
        buffer->db->rc_inv.left == GUI_WIDTH - 1 && buffer->db->rc_inv.top == GUI_HEIGHT - 1) {
        for (const auto& row : shipTable) {
            if (std::strcmp(text, row.en) != 0) continue;
            try {
                if (cache.text != row.zh || cache.w != clientWidth ||
                    cache.h != clientHeight || cache.line != y) {
                    cache = raster(row.zh, y);
                    Debug_Info("Ship label: %s (%u x %u)", row.en, clientWidth, clientHeight);
                }
                if (changes.capacity() < rows * GUI_WIDTH) changes.reserve(rows * GUI_WIDTH);
            } catch (...) {
                disabled = true;
                Debug_Info_Error("Ship label unavailable. Using original text.");
                break;
            }
            // Retain the game's own label in its backing store. Static rooms can
            // reuse it for many frames while animated rooms redraw it each time.
            BYTE* start = buffer->db->buff + y * GUI_WIDTH;
            std::memcpy(background, start, sizeof(background));
            original();
            changes.clear();
            for (UINT j = 0; j < rows; ++j) {
                for (UINT i = 0; i < GUI_WIDTH; ++i) {
                    BYTE before = background[j][i], after = start[j * GUI_WIDTH + i];
                    if (before != after) changes.push_back({i, y + j, before, after});
                }
            }
            return;
        }
    }
    changes.clear();
    pending = false;
    original();
}
}

void InstallShipText() {
    // Only the centered Gameflow title call in the checked WC3W build.
    FuncReplace32(0x41574B, 0x4753E1 - 0x41574B - 4, (DWORD)&drawTitle);
    // Native model, counts, slot states, item name and the two detail lines.
    for (DWORD call : {0x4619E0u, 0x461B4Du, 0x461F41u, 0x461FBDu, 0x462008u,
                       0x462109u, 0x46221Au, 0x462264u, 0x4622BBu})
        FuncReplace32(call+1, 0x4753E1 - call - 5, (DWORD)&drawLoadout);
}

// Only remove ink on the upload copy when the original label is still visible.
// A mouse pointer can occlude a few pixels, so exact equality is too strict.
void UploadShipText(BYTE* pixels, LONG pitch, int first, int count) {
    uploadTerminal(pixels, pitch, first, count);
    uploadLoadout(pixels, pitch, first, count);
    pending = false;
    if (!pixels || pitch < GUI_WIDTH || changes.empty()) return;
    size_t matched = 0;
    for (auto& p : changes) matched += pixels[p.y * pitch + p.x] == p.after;
    if (matched * 5 < changes.size() * 4) return;
    for (auto& p : changes) {
        auto& value = pixels[p.y * pitch + p.x];
        if (value == p.after) value = p.before;
    }
    // WC3 has already painted the cursor into this frame. Let those exact
    // pixels show through the overlay, including its black outline.
    if (cache.mask.update(*p_wc3_mouse_x, *p_wc3_mouse_y, [&](int x, int y) {
            return pixels[y * pitch + x] != background[y - cache.line][x];
        })) {
        GetD3dDeviceContext()->UpdateSubresource(cache.pixels->GetTexture(), 0, nullptr,
            cache.mask.bgra.data(), cache.pixels->GetWidth() * 4, 0);
    }
    pending = true;
}

void PresentShipText(bool gui) {
    if (gui) {
        for (auto& layer : terminal) if (layer.pixels) layer.pixels->Display();
        for (auto& line : loadout)
            if (line.visible && line.label.pixels) line.label.pixels->Display();
    } else {
        clearTerminal();
        for (auto& line : loadout) line.visible = false;
    }
    if (gui && pending && cache.pixels) cache.pixels->Display();
    if (!gui) pending = false;
}

// Movie callbacks and the game input loop can both present a frame.
namespace {
std::mutex choiceMutex;
struct Choice {
    Label label;
    ChoiceStyle style = ChoiceStyle::Available;
    bool visible = false;
    LONG movieHeight = 0;
};
Choice options[2];
}

void ClearMovieOptions() {
    std::lock_guard<std::mutex> lock(choiceMutex);
    for (auto& option : options) option.visible = false;
}

bool DrawMovieOption(char* text, int side, bool highlight, const BYTE* palette, LONG movieHeight) {
    std::lock_guard<std::mutex> lock(choiceMutex);
    auto& option = options[side];
    option.visible = false;
    if (!text || !palette || !clientWidth || !clientHeight) return false;
    for (const auto& row : movieChoices) {
        if (std::strcmp(text, row.en)) continue;
        const auto style = wc::movieChoiceStyle(side, highlight, palette);
        if (option.label.text != row.zh || option.style != style ||
            option.label.w != clientWidth || option.label.h != clientHeight ||
            option.movieHeight != movieHeight) {
            try {
                option.label = raster(row.zh, 0, side, style, movieHeight);
                option.style = style;
                option.movieHeight = movieHeight;
                Debug_Info_Movie("Choice side=%d selected=%d unavailable=%d: %s", side,
                    int(style == ChoiceStyle::Selected), int(style == ChoiceStyle::Unavailable), text);
            } catch (...) {
                Debug_Info_Error("Could not draw movie option. Using original.");
                return false;
            }
        }
        option.visible = true;
        return true;
    }
    return false;
}

void PresentMovieOptions() {
    std::lock_guard<std::mutex> lock(choiceMutex);
    for (auto& option : options)
        if (option.visible) option.label.pixels->Display();
}

void ResetShipText() {
    clearTerminal();
    for (auto& line : loadout) line = {};
    std::lock_guard<std::mutex> lock(choiceMutex);
    for (auto& option : options) option = {};
    pending = false;
    changes.clear();
    cache = {};
}
