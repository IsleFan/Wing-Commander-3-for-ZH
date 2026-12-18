#pragma once
#include "FlightText.h"

namespace wc::instruments {
struct Indicator {
    int x, y, w, h, skip;
    unsigned color;
    const wchar_t* zh;
    const BYTE* sample;

    // Output pixels relative to the viewport. Reserve the whole sprite,
    // including its lamp. Prefer the space above it, away from the reticle.
    int radioTop(int left, int top, int width, int height, float sx, float sy) const {
        if (left+width <= x*sx || left >= (x+w)*sx) return top;
        const int above = int(std::floor((y-6)*sy)) - height;
        const int below = int(std::ceil((y+h+6)*sy));
        if (top <= above || top >= below) return top;
        if (above >= 0) return above;
        return below+height <= 480*sy ? below : top;
    }

    bool matches(const BYTE* image, int pitch) const {
        if (!image || pitch<640) return false;
        const auto* start = image + y*pitch + x;
        if (start[0]!=sample[0] || start[w/2]!=sample[w/2]) return false;
        for (int j=0;j<h;++j)
            if (std::memcmp(start+j*pitch,sample+j*w,w)) return false;
        return true;
    }

    // Leave the lamp and the other instruments untouched. Palette index 255
    // is transparent on the 2D flight surface, so use an opaque dark backing.
    void erase(BYTE* image, int pitch) const {
        const int left = w>h ? skip : 0;
        const int top = h>w ? skip : 0;
        for (int j=top;j<h;++j)
            std::memset(image+(y+j)*pitch+x+left,skip ? 193 : 161,w-left);
    }

    std::vector<flight::Piece> layout(const flight::Style& style, float sx, float sy) const {
        const bool vertical = h>w;
        const float cx = (x+(w+(vertical ? 0 : skip))*.5f)*sx;
        const float cy = (y+(h+(vertical ? skip : 0))*.5f)*sy;
        const UINT height = UINT(std::ceil(style.size()*2));
        const UINT width = UINT(std::ceil(style.size()*(vertical ? 1.6f : 2.6f)));
        std::vector<flight::Piece> out;
        for (int i=0;i<(vertical ? 2 : 1);++i) {
            float dy = vertical ? (i-.5f)*(h-skip)*sy*.5f : 0.f;
            out.push_back({vertical ? std::wstring(1,zh[i]) : std::wstring(zh),
                int(std::round(cx-width*.5f)),int(std::round(cy+dy-height*.5f)),
                width,height,true});
        }
        return out;
    }
};

#include "InstrumentTable.h"
}
