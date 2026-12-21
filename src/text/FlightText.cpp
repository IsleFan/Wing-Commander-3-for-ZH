// Flight uses a separate, freshly cleared 640x480 overlay on every space frame.
#include "pch.h"
#include "Display_DX11.h"
#include "wc3w.h"
#include "configTools.h"
#include "memwrite.h"
#include <wrl/client.h>
#undef NTDDI_VERSION
#define NTDDI_VERSION NTDDI_WIN10_RS2
#include "text/FlightText.h"
#include "text/Instruments.h"
#include <memory>
#include <tuple>

extern BYTE* pbuffer_space_2D;
extern LONG buffer_space_2D_pitch;
extern const char* CurrentRadioMovie(long long& ms);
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
    bool radio = false;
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
RadioUnderlay underlay;
RadioCaptions radioCaptions;
bool nativeRadioThisFrame = false;
float radioCenterY = 0;
const wchar_t* speedStatus = nullptr;
RECT speedBounds{};
unsigned radioOpacity = 55;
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
    auto pixels = style.render(*face, piece.text, piece.width, piece.height, piece.centered, radioOpacity);
    auto surface = std::make_unique<DrawSurface>(0.f,0.f,piece.width,piece.height,32,0);
    if (!surface->isTexture()) throw E_FAIL;
    GetD3dDeviceContext()->UpdateSubresource(surface->GetTexture(),0,nullptr,pixels.data(),
                                            piece.width*4,0);
    auto entry = cache.emplace(std::move(key),Cached{std::move(surface),generation});
    return entry.first->second.texture.get();
}

bool queueLine(Group group, const Line& line, DWORD x, float centerY, BYTE* palette,
               bool selected, bool speed);

bool queueText(Group group, DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
               char* text, BYTE* palette, bool selected) {
    if (!pbuffer_space_2D || !surface_space2D || !buffer || !buffer->db ||
        buffer->db->buff != pbuffer_space_2D || !font || !text ||
        x >= GUI_WIDTH || y >= GUI_HEIGHT || frame.size() >= 150) return false;
    // The game's font height is the third DWORD of the stock font descriptor.
    const float centerY = y + reinterpret_cast<const DWORD*>(font)[2]*.5f;
    Line line;
    if (group == Group::Radio) {
        radioCenterY = centerY;
        long long ms = -1;
        const char* path = CurrentRadioMovie(ms);
        auto caption = radioCaptions.resolve(text,path ? path : "",ms);
        // Handled without drawing: drawRadio also restores the HUD under
        // the native panel, so neither the text nor its background remains.
        if (caption.discard) return true;
        line = std::move(caption.line);
    }
    if (line.empty()) line = translate(group,text);
    return queueLine(group,line,x,centerY,palette,selected,
                     group == Group::Hud && _strnicmp(text,"KPS:",4)==0);
}

bool queueLine(Group group, const Line& line, DWORD x, float centerY, BYTE* palette,
               bool selected, bool speed) {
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
        group == Group::Radio ? radioColor :
        palette == p_wc3_pal_offsets_04 ? 0xFF8075 :
        palette == p_wc3_pal_offsets_06 ? 0xFFDC88 :
        palette == p_wc3_pal_offsets_02 ? 0x8BEFFF : 0xE0FAFF;
    const Style style{group,scale,color};
    const auto pieces = layout(style,line,x*sx,centerY*sy,GUI_WIDTH*sx,GUI_HEIGHT*sy);
    if (pieces.empty()) return false;
    for (const auto& part : pieces)
        frame.push_back({raster(style,part),std::round(gx+part.x),std::round(gy+part.y),
                         group==Group::Radio});
    if (speed && !line.digits.empty()) {
        const auto& first = pieces.front();
        const auto& last = pieces.back();
        speedBounds = {first.x,first.y,last.x+LONG(last.width),first.y+LONG(first.height)};
    }
    return true;
}

// Observe WC3W's player update after it has handled all devices and fuel.
// Keep no pointers to the flight object beyond this call.
void __fastcall updateSpeedStatus(BYTE* player) {
    reinterpret_cast<void(__thiscall*)(BYTE*)>(0x429470)(player);
    const auto movement = *reinterpret_cast<BYTE**>(player+0x650);
    speedStatus = speedHint(movement[5],player[0x660]!=0,player[0x661]!=0,
        p_wc3_keyboard_state_main[0x0F]!=0,p_wc3_keyboard_state_main[0x3A]!=0,
        *p_wc3_controller_mouse && player[0x655]!=0);
}

void drawSpeedStatus(float gx, float gy, float sx, float sy) {
    if (!speedStatus || speedBounds.right==0) return;
    const Style style{Group::Hud,(std::min)(sx,sy),speedHintColor};
    Piece hint{speedStatus};
    auto occupied = [&](RECT box) {
        OffsetRect(&box,LONG(std::round(gx)),LONG(std::round(gy)));
        for (const auto& part : frame) {
            if (part.x < box.right && part.x+part.texture->GetWidth() > box.left &&
                part.y < box.bottom && part.y+part.texture->GetHeight() > box.top) return true;
        }
        return false;
    };
    if (placeSpeedHint(style,hint,speedBounds,int(GUI_WIDTH*sx),int(GUI_HEIGHT*sy),occupied))
        frame.push_back({raster(style,hint),std::round(gx+hint.x),std::round(gy+hint.y)});
}

bool draw(Group group, DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font,
          char* text, BYTE* palette, bool selected = false) {
    const size_t start = frame.size();
    try {
        if (queueText(group,buffer,x,y,font,text,palette,selected)) return true;
    } catch (...) {
        frame.resize(start);
        Debug_Info_Error("Flight label retained at %u,%u",x,y);
    }
    wc3_draw_text_to_buff(buffer,x,y,font,text,palette);
    return false;
}

void copyRadioArea(DRAW_BUFFER_MAIN* from, LONG x, LONG y, DRAW_BUFFER_MAIN* to,
                   LONG tx, LONG ty, DWORD mask) {
    underlay.source = nullptr;
    if (from && from->db && from->db->buff == pbuffer_space_2D)
        underlay.capture(pbuffer_space_2D, buffer_space_2D_pitch, from->rc);
    wc3_copy_rect(from,x,y,to,tx,ty,mask);
}

void drawRadio(DRAW_BUFFER_MAIN* buffer, DWORD x, DWORD y, DWORD font, char* text, BYTE* palette) {
    nativeRadioThisFrame = true;
    // Failed/unknown translations keep both native text and native background.
    if (draw(Group::Radio,buffer,x,y,font,text,palette) &&
        underlay.matches(pbuffer_space_2D,buffer_space_2D_pitch,LONG(y)))
        underlay.restore();
    underlay.source = nullptr;
}

// The HD comms clips are usually silent. WC3 plays the speech separately
// and can leave it running after the cockpit stops polling the radio.
void endLandingRadio() {
    radioCaptions = {};
    auto& pending = *reinterpret_cast<void**>(0x4A334C);
    auto& voice = *p_wc3_inflight_audio_ref;
    auto& movie = *pp_movie_class_inflight_01;
    if (!voice && !pending && !movie) return;

    // Mirror the radio cancellation at 0x433340. Never pass a zero sound
    // ID to the mixer: it means stop ALL sounds, including cockpit effects.
    pending = nullptr;
    if (voice) {
        auto stop = reinterpret_cast<void(__thiscall*)(void*,DWORD,int)>(0x4390C0);
        stop(p_wc3_audio_class,voice,-1);
        voice = 0;
        *reinterpret_cast<DWORD*>(0x4A3A84) = 7; // same reset as natural completion at 0x433713
        wc3_set_music_volume(p_wc3_audio_class,*p_wc3_ambient_music_volume);
    }
    *pp_wc3_inflight_audio_ship_ptr_for_rect_colour = nullptr;
    *reinterpret_cast<void**>(0x4A3360) = nullptr; // current radio caption
    *reinterpret_cast<DWORD*>(0x4A3364) = 0;      // remaining caption lines
    if (movie) {
        movie = nullptr;
        // Use WC3's normal movie teardown, including wc3enh's VLC cleanup.
        reinterpret_cast<void(__cdecl*)()>(0x423050)();
    }
}

void* __fastcall beginLanding(void* sequences, void*, const char* name) {
    endLandingRadio();
    auto find = reinterpret_cast<void*(__thiscall*)(void*,const char*)>(0x48CC10);
    return find(sequences,name);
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
    FuncReplace32(0x42A41A,0x429470u-0x42A41Eu,(DWORD)&updateSpeedStatus);
    // Only the LANDING lookup, after both landing checks have succeeded.
    // An A keypress alone can be denied or start ordinary navigation.
    FuncReplace32(0x4344B7,0x48CC10-0x4344BB,(DWORD)&beginLanding);
    for (DWORD call : {0x41FCAAu,0x41FD1Au,0x41FDB5u,0x41FE2Cu,0x41FEDDu,0x41FF4Du,
                       0x41FFD9u,0x420049u,0x420106u,0x4201A4u,0x420271u,0x420338u,
                       0x4203BFu,0x420442u,0x4204CEu,0x4205B3u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&launch);
    // The checked WC3W build draws cockpit labels, damage and comms separately.
    for (DWORD call : {0x410FFAu,0x4110FAu,0x4111A5u,0x411205u,0x411240u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&paint<Group::Hud>);
    for (DWORD call : {0x44540Du,0x445452u,0x4454A9u,0x4454F0u,0x445544u,0x4455A0u,0x4455E9u})
        FuncReplace32(call+1,0x4753E1-call-5,(DWORD)&paint<Group::Nav>);
    radioOpacity = ConfigReadInt_InGame(L"WC3_ZH", L"RADIO_OPACITY", 55);
    if (radioOpacity > 100) radioOpacity = 55;
    FuncReplace32(0x4596D9,0x473687-0x4596D9-4,(DWORD)&copyRadioArea);
    FuncReplace32(0x45976F,0x4753E1-0x45976F-4,(DWORD)&drawRadio);
}

void BeginFlightText() {
    nativeRadioThisFrame = false;
    speedBounds = {};
    underlay.source = nullptr;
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
    if (!nativeRadioThisFrame && radioCaptions.following()) {
        try {
            long long ms = -1;
            const char* path = CurrentRadioMovie(ms);
            auto line = radioCaptions.follow(path ? path : "",ms);
            const auto view = p_wc3_camera_01->view_type;
            if (!line.empty() && *p_wc3_subtitles_enabled && frame.size() < 150 &&
                (view == SPACE_VIEW_TYPE::Cockpit || view == SPACE_VIEW_TYPE::CockHud))
                queueLine(Group::Radio,line,0,radioCenterY,nullptr,false,false);
        } catch (...) {
            Debug_Info_Error("Radio continuation unavailable");
        }
    }
    for (const auto& item : wc::instruments::patterns) {
        if (!item.matches(pixels,pitch)) continue;
        // Only the current cockpit's visible indicators affect the caption.
        for (auto& part : frame) {
            if (!part.radio) continue;
            part.y = std::round(gy) + item.radioTop(int(part.x-std::round(gx)),int(part.y-std::round(gy)),
                int(part.texture->GetWidth()),int(part.texture->GetHeight()),sx,sy);
        }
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
    try {
        drawSpeedStatus(gx,gy,sx,sy);
    } catch (...) {
        Debug_Info_Error("Speed hint unavailable");
    }
}

void PresentFlightText() {
    for (auto& part : frame) {
        part.texture->SetPosition(part.x,part.y);
        part.texture->Display();
    }
}

void ResetFlightText() {
    speedStatus = nullptr;
    speedBounds = {};
    radioCaptions = {};
    underlay.source = nullptr;
    frame.clear();
    cache.clear();
    regular.reset();
    pixelFace.reset();
}
