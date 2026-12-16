// Compiled alongside the Win32 WC3 Enhancement Patch, v0.16.2.
#include "pch.h"
#include "Display_DX11.h"
#include "wc3w.h"
#include "memwrite.h"
#include <wrl/client.h>
// wc3enh targets Vista. This translation unit uses the Windows 10 font API.
#undef NTDDI_VERSION
#define NTDDI_VERSION NTDDI_WIN10_RS2
#include "text/FontLayer.h"
#include "text/ShipCursor.h"
#include "ShipTable.h"
#include <wincodec.h>
#include <memory>
#include <vector>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

namespace {
using wc::checked;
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

Label raster(const wchar_t* text, DWORD line) {
    Apartment apartment;
    if (apartment.hr != RPC_E_CHANGED_MODE) checked(apartment.hr);
    wc::FontLayer font(shipFont, shipFamily);
    float x, y, sx, sy;
    surface_gui->GetPosition(&x, &y);
    surface_gui->GetScaledPixelDimensions(&sx, &sy);
    const float scale = sy * GUI_HEIGHT / referenceHeight;
    const float size = (std::max)(18.f, menuSize * scale);
    const float stroke = (std::max)(1.f, menuOutline * scale);
    const UINT width = UINT(std::round(sx * GUI_WIDTH));
    const UINT height = UINT(std::ceil(size * 2));
    ComPtr<IWICImagingFactory> wic;
    checked(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER,
                             IID_PPV_ARGS(&wic)));
    ComPtr<IWICBitmap> bitmap;
    checked(wic->CreateBitmap(width, height, GUID_WICPixelFormat32bppPBGRA,
                              WICBitmapCacheOnLoad, &bitmap));
    ComPtr<ID2D1Factory> d2d;
    checked(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, d2d.GetAddressOf()));
    ComPtr<ID2D1RenderTarget> target;
    const auto props = D2D1::RenderTargetProperties(D2D1_RENDER_TARGET_TYPE_SOFTWARE,
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED), 96, 96);
    checked(d2d->CreateWicBitmapRenderTarget(bitmap.Get(), props, &target));
    target->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    target->BeginDraw();
    target->Clear(D2D1::ColorF(0, 0.f));
    font.draw(target.Get(), text, D2D1::RectF(0, 0, float(width), float(height)),
              size, stroke, menuColor);
    checked(target->EndDraw());
    target.Reset();

    // DrawSurface uses straight alpha. Convert once instead of scaling the GUI font.
    ComPtr<IWICFormatConverter> bgra;
    checked(wic->CreateFormatConverter(&bgra));
    checked(bgra->Initialize(bitmap.Get(), GUID_WICPixelFormat32bppBGRA,
                             WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom));
    const float top = std::clamp(y + (line + 13.f) * sy - height / 2.f, y,
                                 y + GUI_HEIGHT * sy - height);
    const float left = std::round(x), upper = std::round(top);
    Label label{text, clientWidth, clientHeight, line};
    label.pixels = std::make_unique<DrawSurface>(left, upper, width, height, 32, 0);
    if (!label.pixels->isTexture()) throw E_FAIL;
    auto& data = label.mask.bgra;
    data.resize(width * height * 4);
    checked(bgra->CopyPixels(nullptr, width * 4, UINT(data.size()), data.data()));
    label.mask.index(width, left - x, upper - y, sx, sy, GUI_WIDTH, line, rows);
    GetD3dDeviceContext()->UpdateSubresource(label.pixels->GetTexture(), 0, nullptr,
                                             data.data(), width * 4, 0);
    return label;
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
}

// Only remove ink on the upload copy when the original label is still visible.
// A mouse pointer can occlude a few pixels, so exact equality is too strict.
void UploadShipText(BYTE* pixels, LONG pitch) {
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
    if (gui && pending && cache.pixels) cache.pixels->Display();
    if (!gui) pending = false;
}

void ResetShipText() {
    pending = false;
    changes.clear();
    cache = {};
}
