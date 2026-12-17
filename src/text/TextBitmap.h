#pragma once
#include "FontLayer.h"
#include <wincodec.h>
#include <vector>

namespace wc {
// DirectWrite draws into a transparent WIC bitmap at the final output size.
template<class Paint>
std::vector<BYTE> textBitmap(UINT width, UINT height, Paint paint) {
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
    paint(target.Get());
    checked(target->EndDraw());
    target.Reset();

    // DrawSurface uses straight alpha. Convert once instead of scaling the GUI font.
    ComPtr<IWICFormatConverter> bgra;
    checked(wic->CreateFormatConverter(&bgra));
    checked(bgra->Initialize(bitmap.Get(), GUID_WICPixelFormat32bppBGRA,
                             WICBitmapDitherTypeNone, nullptr, 0, WICBitmapPaletteTypeCustom));
    std::vector<BYTE> data(width * height * 4);
    checked(bgra->CopyPixels(nullptr, width * 4, UINT(data.size()), data.data()));
    return data;
}
}
