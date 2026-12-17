// Flight uses a separate, freshly cleared 640x480 overlay on every space frame.
#include "pch.h"
#include "Display_DX11.h"
#include "wc3w.h"
#include "memwrite.h"
#include <wrl/client.h>
#undef NTDDI_VERSION
#define NTDDI_VERSION NTDDI_WIN10_RS2
#include "text/FlightText.h"
#include "text/Instruments.h"
#include <memory>
#include <tuple>

extern BYTE* pbuffer_space_2D;
extern void DrawLaunchText(DRAW_BUFFER_MAIN*,DWORD,DWORD,DWORD,char*,BYTE*);

namespace {
using namespace wc::flight;
struct Apartment {
    HRESULT result = CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    ~Apartment() { if (SUCCEEDED(result)) CoUninitialize(); }
};
struct Draw {
    DrawSurface* texture;
    float x,y;
};
struct Cached {
    std::unique_ptr<DrawSurface> texture;
    unsigned used;
};
using Key = std::tuple<std::wstring,UINT,UINT,unsigned,bool>;
std::map<Key,Cached> cache;
std::vector<Draw> frame;
unsigned generation = 0;
float lastScale = 0;
std::unique_ptr<wc::FontLayer> regular, pixelFace;

DrawSurface* raster(const Style& style, const Piece& piece) {
    Key key{piece.text,piece.width,piece.height,style.color,piece.centered};
    auto found = cache.find(key);
    if (found != cache.end()) {
        found->second.used = generation;
        return found->second.texture.get();
    }
    Apartment apartment;
    if (apartment.result != RPC_E_CHANGED_MODE) wc::checked(apartment.result);
    auto& face = style.tiny() ? pixelFace : regular;
    if (!face)
        face = std::make_unique<wc::FontLayer>(style.tiny() ? wc::loadout::smallFont : shipFont,
                                              style.tiny() ? wc::loadout::smallFamily : shipFamily);
    auto pixels = style.render(*face, piece.text, piece.width, piece.height, piece.centered);
    auto surface = std::make_unique<DrawSurface>(0.f,0.f,piece.width,piece.height,32,0);
    if (!surface->isTexture()) throw E_FAIL;
    GetD3dDeviceContext()->UpdateSubresource(surface->GetTexture(),0,nullptr,pixels.data(),
                                            piece.width*4,0);
    auto entry = cache.emplace(std::move(key),Cached{std::move(surface),generation});
    return entry.first->second.texture.get();
}

bool queueText(Group group, DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
               char* text, BYTE* palette, bool selected) {
    if (!pbuffer_space_2D || !surface_space2D || !buffer || !buffer->db ||
        buffer->db->buff != pbuffer_space_2D || !font || !text ||
        x >= GUI_WIDTH || y >= GUI_HEIGHT || frame.size() >= 150) return false;
    const auto line = translate(group,text);
    if (line.empty()) return false;
    float gx,gy,sx,sy;
    surface_space2D->GetPosition(&gx,&gy);
    surface_space2D->GetScaledPixelDimensions(&sx,&sy);
    const float scale = (std::min)(sx,sy);
    if (scale < 1.f) return false;
    if (scale != lastScale) {
        if (!frame.empty()) return false;
        cache.clear();
        lastScale = scale;
    }
    // Native repair and damage states use different palette remaps.
    const unsigned color = selected ? 0x80FF99 :
        group == Group::Radio ? 0xFFFFFF :
        palette == p_wc3_pal_offsets_04 ? 0xFF8075 :
        palette == p_wc3_pal_offsets_06 ? 0xFFDC88 :
        palette == p_wc3_pal_offsets_02 ? 0x8BEFFF : 0xE0FAFF;
    const Style style{group,scale,color};
    // The game's font height is the third DWORD of the stock font descriptor.
    const DWORD height = reinterpret_cast<const DWORD*>(font)[2];
    const auto pieces = layout(style,line,x*sx,(y+height*.5f)*sy,GUI_WIDTH*sx,GUI_HEIGHT*sy);
    if (pieces.empty()) return false;
    for (const auto& part : pieces)
        frame.push_back({raster(style,part),std::round(gx+part.x),std::round(gy+part.y)});
    return true;
}

void draw(Group group, DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
          char* text, BYTE* palette, bool selected = false) {
    const size_t start = frame.size();
    try {
        if (queueText(group,buffer,x,y,font,text,palette,selected)) return;
    } catch (...) {
        frame.resize(start);
        Debug_Info_Error("Flight label retained at %u,%u",x,y);
    }
    wc3_draw_text_to_buff(buffer,x,y,font,text,palette);
}

template<Group group>
void paint(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font, char* text, BYTE* palette) {
    draw(group,buffer,x,y,font,text,palette);
}

void launch(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font, char* text, BYTE* palette) {
    if (pbuffer_space_2D && buffer && buffer->db && buffer->db->buff == pbuffer_space_2D)
        draw(Group::Hud,buffer,x,y,font,text,palette);
    else DrawLaunchText(buffer,x,y,font,text,palette);
}
}

// Keep wc3enh's existing keyboard/controller selection and its native fallback.
void DrawFlightMenu(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
                    char* text, BYTE* palette, bool selected) {
    draw(Group::Hud,buffer,x,y,font,text,palette,selected);
}

void InstallFlightText() {
    for (DWORD call : {0x41FCAAu,0x41FD1Au,0x41FDB5u,0x41FE2Cu,0x41FEDDu,0x41FF4Du,
                       0x41FFD9u,0x420049u,0x420106u,0x4201A4u,0x420271u,0x420338u,
                       0x4203BFu,0x420442u,0x4204CEu,0x4205B3u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&launch);
    // The checked WC3W build draws cockpit labels, damage and comms separately.
    for (DWORD call : {0x410FFAu,0x4110FAu,0x4111A5u,0x411205u,0x411240u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&paint<Group::Hud>);
    for (DWORD call : {0x44540Du,0x445452u,0x4454A9u,0x4454F0u,0x445544u,0x4455A0u,0x4455E9u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&paint<Group::Nav>);
    FuncReplace32(0x45976F,0x4753E1-0x45976F-4,(DWORD)&paint<Group::Radio>);
}

void BeginFlightText() {
    frame.clear();
    ++generation;
    // Only retire textures when the previous frame holds no references.
    for (auto it = cache.begin(); it != cache.end();) {
        if (generation-it->second.used > 300 || (cache.size()>128 && generation-it->second.used>1))
            it = cache.erase(it);
        else ++it;
    }
}

// The native instrument sprites are complete only at the end of the 2D pass.
// Render before erasing so an unavailable font or surface leaves the original.
void DrawInstruments(BYTE* pixels, LONG pitch) {
    if (!surface_space2D || !pixels || pitch < GUI_WIDTH) return;
    float gx,gy,sx,sy;
    surface_space2D->GetPosition(&gx,&gy);
    surface_space2D->GetScaledPixelDimensions(&sx,&sy);
    const float scale = (std::min)(sx,sy);
    if (scale < 1.f) return;
    for (const auto& item : wc::instruments::patterns) {
        if (!item.matches(pixels,pitch)) continue;
        const auto start = frame.size();
        try {
            const Style style{Group::Hud,scale,item.color};
            for (const auto& part : item.layout(style,sx,sy))
                frame.push_back({raster(style,part),std::round(gx+part.x),std::round(gy+part.y)});
            item.erase(pixels,pitch);
        } catch (...) {
            frame.resize(start);
            Debug_Info_Error("Original instrument retained at %d,%d",item.x,item.y);
        }
    }
}

void PresentFlightText() {
    for (auto& part : frame) {
        part.texture->SetPosition(part.x,part.y);
        part.texture->Display();
    }
}

void ResetFlightText() {
    frame.clear();
    cache.clear();
    regular.reset();
    pixelFace.reset();
}
