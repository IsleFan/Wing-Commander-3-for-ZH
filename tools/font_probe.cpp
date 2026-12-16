// Offline Win32 rendering test. Only writes the requested PNG text layer.
#include "../src/text/FontLayer.h"
#include <wincodec.h>
#include <cstdio>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

using namespace wc;

static void render(wchar_t** args) {
    FontLayer font(args[1], args[2]);
    const UINT w = std::stoul(args[4]), h = std::stoul(args[5]);
    ComPtr<IWICImagingFactory> wic;
    checked(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER,
                             IID_PPV_ARGS(&wic)));
    ComPtr<IWICBitmap> bitmap;
    checked(wic->CreateBitmap(w, h, GUID_WICPixelFormat32bppPBGRA, WICBitmapCacheOnLoad, &bitmap));
    ComPtr<ID2D1Factory> d2d;
    checked(D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, d2d.GetAddressOf()));
    ComPtr<ID2D1RenderTarget> target;
    const auto props = D2D1::RenderTargetProperties(D2D1_RENDER_TARGET_TYPE_SOFTWARE,
        D2D1::PixelFormat(DXGI_FORMAT_B8G8R8A8_UNORM, D2D1_ALPHA_MODE_PREMULTIPLIED), 96, 96);
    checked(d2d->CreateWicBitmapRenderTarget(bitmap.Get(), props, &target));
    target->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
    target->BeginDraw();
    target->Clear(D2D1::ColorF(0, 0.0f));
    font.draw(target.Get(), args[9], D2D1::RectF(0, 0, float(w), float(h)),
              std::stof(args[6]), std::stof(args[7]), std::stoul(args[8], nullptr, 16));
    checked(target->EndDraw());
    target.Reset();
    ComPtr<IWICStream> output;
    ComPtr<IWICBitmapEncoder> encoder;
    ComPtr<IWICBitmapFrameEncode> frame;
    checked(wic->CreateStream(&output));
    checked(output->InitializeFromFilename(args[3], GENERIC_WRITE));
    checked(wic->CreateEncoder(GUID_ContainerFormatPng, nullptr, &encoder));
    checked(encoder->Initialize(output.Get(), WICBitmapEncoderNoCache));
    checked(encoder->CreateNewFrame(&frame, nullptr));
    checked(frame->Initialize(nullptr));
    checked(frame->SetSize(w, h));
    WICPixelFormatGUID format = GUID_WICPixelFormat32bppBGRA;
    checked(frame->SetPixelFormat(&format));
    checked(frame->WriteSource(bitmap.Get(), nullptr));
    checked(frame->Commit());
    checked(encoder->Commit());
}

int wmain(int argc, wchar_t** argv) {
    if (argc != 10) return 2;
    if (FAILED(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED))) return 3;
    int result = 1;
    try {
        render(argv);
        result = 0;
    } catch (HRESULT hr) {
        std::fprintf(stderr, "Rendering failed: 0x%08lX\n", hr);
    } catch (const std::exception& error) {
        std::fprintf(stderr, "%s\n", error.what());
    }
    CoUninitialize();
    return result;
}
