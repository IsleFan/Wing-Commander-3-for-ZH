// Offline Win32 test of the exact dictionary, layout, and DirectWrite renderer.
#include "text/FlightText.h"
#include <fstream>
#include <cstdio>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

using namespace wc::flight;
static void require(bool ok, const char* detail) {
    if (!ok) throw std::runtime_error(detail);
}

static void examples() {
    using G = Group;
    struct Example { G group; const char* text; const wchar_t* expected; };
    for (const auto& e : {
        Example{G::Radio,"Cobra: Yes, Sir",L"「眼鏡蛇」：是，長官。"},
        Example{G::Radio,"Ace7: Ejecting!",L"Ace7：彈射！"},
        Example{G::Radio,"Victory: You're clear to land, sir.",L"勝利號：長官，准許降落。"},
        Example{G::Radio,"Victory: Victory: Colonel you have 75 seconds!",L"勝利號：上校，你只剩七十五秒了！"},
        Example{G::Radio,"Landing Clearance Required",L"須先取得降落許可"},
        Example{G::Hud,"  3 Break and attack",L"3 散開攻擊"},
        Example{G::Hud,"1 Hobbes",L"1 「霍布斯」"},
        Example{G::Hud,"2 Victory",L"2 勝利號"},
        Example{G::Hud,"   No Receivers",L"無通訊對象"},
        Example{G::Hud,"KPS:009",L"航速009"},
        Example{G::Hud,"SET:1200",L"設定1200"},
        Example{G::Hud,"Range:095",L"距離 095"},
        Example{G::Hud,"Target:Maniac",L"目標 「瘋子」"},
        Example{G::Hud,"Nav:Bravo",L"航點 Bravo"},
        Example{G::Hud,"D24",L"誘24"},
        Example{G::Nav,"Objective : Return to the Victory",L"目標：返回勝利號"},
        Example{G::Nav,"Range : 12004m",L"距離：12004 公尺"},
        Example{G::Nav,"Notes : ",L"備註："},
        Example{G::Nav,"Position 3.-2.0",L"座標 3.-2.0"},
        Example{G::Nav,"Mission : Orsini 1",L"任務：Orsini 1"},
        Example{G::Hud,"001",L""}, Example{G::Hud,"35%",L""}, Example{G::Hud,"D34X",L""},
        Example{G::Radio,"Victory: unknown message",L""}, Example{G::Hud,"2 ???",L""}})
        require(translate(e.group,e.text).full()==e.expected,e.text);
}

static void test(wc::FontLayer& normal, wc::FontLayer& pixel, int height, bool all) {
    const float scale = height/480.f;
    auto render = [&](const Style& style, const Piece& part) {
        return style.render(style.tiny()?pixel:normal,part.text,part.width,part.height,part.centered);
    };
    if (all) for (const auto& e : entries) {
        if (std::strchr(e.en,'%')) continue;
        auto group = e.group==Group::Name ? Group::Hud : e.group;
        std::string input = e.en;
        if (group == Group::Radio) input = "Vagabond: " + input;
        auto line = translate(group,input);
        require(!line.empty(),e.en);
        Style style{group,scale,0xffffff};
        auto parts = layout(style,line,0,40*scale,640*scale,480*scale);
        require(parts.size()==1,e.en);
        auto& part = parts.front();
        auto pixels = render(style,part);
        unsigned count = 0;
        for (unsigned i=3; i<pixels.size(); i+=4) {
            if (pixels[i]<128) continue;
            ++count;
            require(i/4%part.width < part.width-1,e.en);
        }
        require(count>0,e.en);
    }

    // A compact text-only preview with the game's 10-pixel row pitch.
    const int w = int(std::round(400*scale)), h = int(std::round(120*scale));
    std::vector<BYTE> image(w*h*4);
    auto place = [&](Group group, const char* input, int x, int y, unsigned color=0xe0faff) {
        Style style{group,scale,color};
        auto parts = layout(style,translate(group,input),x*scale,y*scale,float(w),float(h));
        require(!parts.empty(),input);
        for (auto& part : parts) {
            auto pixels = render(style,part);
            for (int j=0; j<int(part.height); ++j) for (int i=0; i<int(part.width); ++i) {
                auto src = &pixels[(j*part.width+i)*4];
                if (!src[3]) continue;
                int x0=part.x+i,y0=part.y+j;
                require(x0>=0 && x0<w && y0>=0 && y0<h,input);
                if (x==150) require(x0<(x+90)*scale,"damage percentage overlap");
                auto dst = &image[(y0*w+x0)*4];
                for (int k=0; k<3; ++k) dst[k] = BYTE((src[k]*src[3]+dst[k]*(255-src[3]))/255);
                dst[3]=255;
            }
        }
    };
    place(Group::Radio,"Cobra: Enemy spotted, Colonel.",0,14,0xffffff);
    place(Group::Hud,"COMMUNICATION",12,38);
    place(Group::Hud,"1 What's your status",12,53);
    place(Group::Hud,"2 Form on my wing",12,63,0x80ff99);
    place(Group::Hud,"3 Keep radio silence",12,73);
    place(Group::Hud,"DAMAGE REPORT",150,38);
    place(Group::Hud,"Communication",150,53,0xff8075);
    place(Group::Hud,"Damage Repair",150,63,0xffdc88);
    place(Group::Hud,"Power Plant",150,73,0x8befff);
    place(Group::Hud,"KPS:009",272,38);
    place(Group::Hud,"SET:350",332,38);
    place(Group::Nav,"Range : 12004m",272,53);
    place(Group::Nav,"Position -3.210.79",272,63);
    place(Group::Hud,"Target:Maniac",272,73);
    place(Group::Nav,"Objective : Return to the Victory",12,99);
    if (height==480 || height==1440) {
        std::ofstream out("build/p3/ui-tests/flight-"+std::to_string(height)+".bgra",std::ios::binary);
        out.write(reinterpret_cast<const char*>(image.data()),image.size());
        require(bool(out),"preview output");
    }
}

int main() {
    try {
        wc::checked(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED));
        examples();
        wc::FontLayer normal(shipFont,shipFamily), pixel(wc::loadout::smallFont,wc::loadout::smallFamily);
        for (int h : {480,600,640,758,1007,1080,1440,2160})
            test(normal,pixel,h,h==480 || h==1007 || h==2160);
        std::printf("Flight: %zu display keys, 8 heights, radio, comms, damage and navigation OK\n",
                    std::size(entries));
        return 0;
    } catch (const std::exception& e) {
        std::fprintf(stderr,"Flight: %s\n",e.what());
    } catch (HRESULT hr) {
        std::fprintf(stderr,"Flight: %08lx\n",hr);
    }
    return 1;
}
