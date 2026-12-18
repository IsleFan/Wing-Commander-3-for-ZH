#pragma once
#include <d2d1.h>
#include <dwrite_3.h>
#include <wrl/client.h>
#include <cmath>
#include <filesystem>
#include <string>
#include <stdexcept>

namespace wc {
using Microsoft::WRL::ComPtr;

inline void checked(HRESULT hr) {
    if (FAILED(hr)) throw hr;
}

// Per-process font collection. Use pixel units at 96 DPI on the final output surface.
class FontLayer {
    ComPtr<IDWriteFactory5> factory;
    ComPtr<IDWriteFontCollection1> collection;
    std::wstring family;
public:
    FontLayer(const wchar_t* file, const wchar_t* name) : family(name) {
        checked(DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory5),
                                    reinterpret_cast<IUnknown**>(factory.GetAddressOf())));
        ComPtr<IDWriteFontFile> font;
        ComPtr<IDWriteFontSetBuilder1> builder;
        ComPtr<IDWriteFontSet> fonts;
        // Launchers can set a different working directory. Resolve private fonts
        // beside the executable, while still accepting absolute paths for font_probe.
        std::filesystem::path path(file);
        if (path.is_relative()) {
            std::wstring exe(32768, L'\0');
            DWORD length = GetModuleFileNameW(nullptr, exe.data(), static_cast<DWORD>(exe.size()));
            if (!length || length >= exe.size()) throw std::runtime_error("Cannot locate executable");
            exe.resize(length);
            path = std::filesystem::path(exe).parent_path() / path;
        }
        checked(factory->CreateFontFileReference(path.c_str(), nullptr, &font));
        checked(factory->CreateFontSetBuilder(&builder));
        checked(builder->AddFontFile(font.Get()));
        checked(builder->CreateFontSet(&fonts));
        checked(factory->CreateFontCollectionFromFontSet(fonts.Get(), &collection));
        UINT32 index;
        BOOL found;
        checked(collection->FindFamilyName(name, &index, &found));
        if (!found) throw std::runtime_error("Family not found in private font collection");
    }

    // Draw a centered single line or an explicitly broken subtitle. No auto-shrinking.
    void draw(ID2D1RenderTarget* target, const std::wstring& text, D2D1_RECT_F box,
              float size, float stroke, UINT32 rgb,
              DWRITE_TEXT_ALIGNMENT align = DWRITE_TEXT_ALIGNMENT_CENTER) const {
        ComPtr<IDWriteTextFormat> format;
        checked(factory->CreateTextFormat(family.c_str(), collection.Get(), DWRITE_FONT_WEIGHT_NORMAL,
                DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, size, L"zh-TW", &format));
        checked(format->SetTextAlignment(align));
        checked(format->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT_CENTER));
        checked(format->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP));
        ComPtr<IDWriteTextLayout> layout;
        const float w = box.right - box.left, h = box.bottom - box.top;
        checked(factory->CreateTextLayout(text.c_str(), static_cast<UINT32>(text.size()),
                                         format.Get(), w, h, &layout));
        DWRITE_TEXT_METRICS m;
        checked(layout->GetMetrics(&m));
        if (m.width + 2*stroke > w || m.height + 2*stroke > h)
            throw std::runtime_error("Text exceeds layout box");
        ComPtr<ID2D1SolidColorBrush> brush;
        checked(target->CreateSolidColorBrush(D2D1::ColorF(0x000000, 0.90f), &brush));
        auto paint = [&](float dx, float dy) {
            target->DrawTextLayout(D2D1::Point2F(box.left+dx, box.top+dy), layout.Get(),
                                   brush.Get(), D2D1_DRAW_TEXT_OPTIONS_NO_SNAP);
        };
        if (stroke > 0) {
            for (int i = 0; i < 16; ++i) {
                const float angle = i * 0.3926990817f;
                paint(stroke * std::cos(angle), stroke * std::sin(angle));
            }
        }
        brush->SetColor(D2D1::ColorF(rgb));
        paint(0, 0);
    }
};
}
