#pragma once
#include "Terminal.h"
#include "TextBitmap.h"

namespace wc::ui {
inline std::vector<BYTE> render(const UiStamp& stamp, const FontLayer& font,
                                UINT width, UINT height, int held = -1) {
    const float sx = float(width) / stamp.w, sy = float(height) / stamp.h;
    return textBitmap(width, height, [&](ID2D1RenderTarget* target) {
        for (int i = 0; i < stamp.labelCount; ++i) {
            const auto& label = stamp.labels[i];
            const float size = label.size * (std::min)(sx, sy);
            const float x = label.x*sx, y = label.y*sy;
            const float right = label.width ? x + label.width*sx : float(width);
            const auto box = D2D1::RectF(x, y-size, right, y+size);
            font.draw(target, label.text, box, size, .035f*size, i == held ? 0xFFDF80 : label.rgb,
                label.width ? DWRITE_TEXT_ALIGNMENT_CENTER : DWRITE_TEXT_ALIGNMENT_LEADING);
        }
    });
}
}
