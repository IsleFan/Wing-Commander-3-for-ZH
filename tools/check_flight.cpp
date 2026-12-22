// Offline Win32 test of the exact dictionary, layout, and DirectWrite renderer.
#include "text/FlightText.h"
#include "text/RadioClock.h"
#include "text/Instruments.h"
#include "input/GameIme.h"
#include <fstream>
#include <cstdio>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")
#pragma comment(lib, "user32")

using namespace wc::flight;
static void require(bool ok, const char* detail) {
    if (!ok) throw std::runtime_error(detail);
}

static void checkIme() {
    HWND game = CreateWindowW(L"STATIC", L"game", WS_POPUP, 0,0,1,1, nullptr,nullptr,nullptr,nullptr);
    HWND other = CreateWindowW(L"STATIC", L"other", WS_POPUP, 0,0,1,1, nullptr,nullptr,nullptr,nullptr);
    require(game && other, "IME test windows");
    HIMC shared = ImmCreateContext();
    if (shared) {
        HIMC first = ImmAssociateContext(game, shared);
        HIMC second = ImmAssociateContext(other, shared);
        wc::applyGameIme(game, false);
        require(ImmGetContext(game) == shared, "IME opt-out");
        ImmReleaseContext(game, shared);
        wc::applyGameIme(game, true);
        wc::applyGameIme(game, true);
        require(!ImmGetContext(game) && ImmGetContext(other) == shared, "IME window isolation");
        ImmReleaseContext(other, shared);
        ImmAssociateContext(game, first);
        ImmAssociateContext(other, second);
        ImmDestroyContext(shared);
        puts("OK: game IME opt-out, focus and window isolation");
    } else puts("SKIP: IME unavailable");
    DestroyWindow(other);
    DestroyWindow(game);
}

static void examples() {
    checkIme();
    using G = Group;
    require(!speedHint(0,true,true,true,true,true), "no active movement mode");
    require(std::wstring(speedHint(0x10,true,false,false,false,false)) == L"持續後燃  [~] 解除",
            "latched burner");
    require(std::wstring(speedHint(0x40,true,true,false,false,false)) == L"自動側滑  [/] 解除",
            "slide takes precedence over stored burner toggle");
    require(std::wstring(speedHint(0x10,false,false,true,false,false)) == L"後燃中  放開 Tab",
            "held burner");
    require(std::wstring(speedHint(0x10,false,false,false,false,true)) == L"後燃中  放開右鍵",
            "mouse burner");
    require(std::wstring(speedHint(0x40,false,false,false,true,false)) == L"側滑中  放開 Caps Lock",
            "held slide");
    RadioClock clock;
    require(clock.position(2100,1000)==2100 && clock.position(2100,1170)==2270 &&
            clock.position(2260,1180)==2270 && clock.position(2260,4000)==2760 &&
            clock.position(0,4100)==0 && clock.position(-1,4200)==-1, "radio clock and seek");
    const char* first = "Victory: Rollins:-- It ain't there. Whaddya mean, it ain't there?";
    const char* movie = "inflight\\SC_79.mp4";
    RadioCaptions captions;
    auto timedRadio = [&](std::string_view text, std::string_view path, long long ms) {
        auto result = captions.resolve(text,path,ms);
        require(!result.discard, "active radio discarded");
        return result.line;
    };
    require(!captions.resolve(first,"",-1).discard, "without HD video use native timing");
    require(timedRadio(first,movie,2269).full() == L"羅林斯：不見了？什麼叫不見了？", "radio first");
    require(timedRadio(first,movie,2270).full().find(L"艾森：") == 0, "radio speaker change");
    require(timedRadio(first,movie,7900).full().find(L"羅林斯：") == 0, "radio interruption");
    require(timedRadio(first,movie,24000).full() == L"艾森：在那之前，替我們擋住敵人。", "radio end");
    const char* late = "Victory: Eisen: ...that nav's found us a door that isn't closed.";
    const char* last = "VICTORY: MEANWHILE, KEEP THE ENEMY OFF OUR BACK.";
    for (auto text : {late,late,last,last}) {
        auto tail = captions.resolve(text,"",-1);
        require(tail.discard && tail.line.empty(), "do not redraw delayed Eisen subtitles");
    }
    for (auto text : {"Exit to Windows? [Y/N]", "Cobra: Yes, Sir", "Victory: You're clear to land, sir."})
        require(!captions.resolve(text,"",-1).discard, "other HUD messages after movie");
    require(timedRadio(first,movie,0).full() == L"羅林斯：不見了？什麼叫不見了？", "replay same call");
    require(timedRadio(first,movie,-1).empty() && timedRadio(first,"sc_79c.mp4",5000).empty() &&
            timedRadio("Exit to Windows? [Y/N]",movie,12000).empty() &&
            timedRadio("Cobra: Yes, Sir",movie,10000).empty(), "unrelated radio fallback");
    require(timedRadio("Victory: That spook you like it does me, sir?", "sc_79c.mp4",12000).full()
            == L"勝利號：幹得好，長官。准許降落。", "landing clearance");
    require(captions.resolve("VICTORY: Nice job sir. You're clear to land.","",-1).discard,
            "landing clearance after film");
    require(!captions.resolve(last,"",-1).discard, "old call retired");
    const char* rescue = "inflight/SC_141.mp4";
    const char* early = "VICTORY: You'll here from me again.";
    require(captions.follow(rescue,17500).empty(), "movie alone cannot enable subtitles");
    for (int ms : {-1,0,5149,6580,9280,13480,17000,17469,20050,24950,26950,28400})
        require(captions.resolve(early,rescue,ms).discard, "rescue radio gap");
    require(timedRadio(early,rescue,5150).full()==L"羅林斯：長官，我們接到他了！",
            "early native text waits for Rollins");
    require(captions.follow(rescue,7000).full().find(L"禁閉室")!=std::wstring::npos &&
            captions.follow(rescue,14000).empty() &&
            captions.follow(rescue,17470).full()==L"泰格特：幹得好，小子！你讓我們都引以為傲。" &&
            captions.follow(rescue,25600).full()==L"泰格特：我會再聯絡你的。" &&
            captions.follow(rescue,26950).empty(), "Taggart after native queue ends");
    require(captions.follow("",-1).empty() && !captions.following() &&
            captions.resolve(early,"",-1).discard, "rescue ended");
    require(captions.resolve(early,rescue,0).discard &&
            captions.follow(movie,7000).empty() && !captions.following(), "changed radio movie");
    require(captions.resolve(early,rescue,0).discard &&
            timedRadio("Exit to Windows? [Y/N]",rescue,18000).empty() &&
            !captions.following(), "prompt interrupts rescue subtitles");
    require(translate(G::Radio,early).full()==L"泰格特：我會再聯絡你的。", "native radio speaker");
    for (const auto& cue : radioCues) {
        const auto path = std::string(cue.clip) + ".mp4";
        require(timedRadio(cue.en,path,cue.ms).full() == cue.zh, "radio cue boundary");
        require(captions.resolve(cue.en,"",-1).discard, "late native cue");
    }
    struct Example { G group; const char* text; const wchar_t* expected; };
    for (const auto& e : {
        Example{G::Radio,"Cobra: Yes, Sir",L"「眼鏡蛇」：是，長官。"},
        Example{G::Radio,"VICTORY: EXCELLENT WORK, COLONEL. I CAN SEE NOW THAT YOUR REPUTATION",
                L"勝利號：幹得漂亮，上校！現在我總算明白了，"},
        Example{G::Radio,"Victory: is well deserved. You're cleared for landing, Colonel",
                L"勝利號：你果然名不虛傳。上校，准許降落。"},
        Example{G::Radio,"Victory: Rollins:-- It ain't there. Whaddya mean, it ain't there?",
                L"羅林斯：不見了？什麼叫不見了？"},
        Example{G::Hud,"FREQUENCY:",L"頻道："},
        Example{G::Hud,"Internal Power Started",L"機內電源已啟動"},
        Example{G::Hud,"Downloading Navigation System Data",L"正在下載導航資料"},
        Example{G::Hud,"NEUTRON GUN",L"中子砲"},
        Example{G::Hud,"IMREC MISSILE 1",L"影像辨識飛彈 1"},
        Example{G::Hud,"IMREC MISSILE   12 ",L"影像辨識飛彈 12"},
        Example{G::Hud,"HS MISSILE 0",L"熱追蹤飛彈 0"},
        Example{G::Hud,"Transport 2",L"運輸艦 2"},
        Example{G::Hud,"Unknown weapon 3",L""},
        Example{G::Hud,"FLY TO WAY AREA",L"飛往指定區域"},
        Example{G::Nav,"FLY TO WAY AREA",L"飛往指定區域"},
        Example{G::Hud,"Nav:Fly to Way Area",L"航點 飛往指定區域"},
        Example{G::Hud,"228126",L""},
        Example{G::Hud,"E*",L"引*"},
        Example{G::Radio,"Ace7: Ejecting!",L"Ace7：彈射！"},
        Example{G::Radio,"Victory: You're clear to land, sir.",L"勝利號：長官，准許降落。"},
        Example{G::Radio,"Victory: Victory: Colonel you have 75 seconds!",L"勝利號：上校，你只剩七十五秒了！"},
        Example{G::Radio,"Landing Clearance Required",L"須先取得降落許可"},
        Example{G::Hud,"  3 Break and attack",L"3 散開攻擊"},
        Example{G::Hud,"1 Hobbes",L"1 「霍布斯」"},
        Example{G::Hud,"2 MITCHELL",L"2 「米契爾」"},
        Example{G::Hud,"Target:Mitchell",L"目標 「米契爾」"},
        Example{G::Radio,"Mitchell: Yes, Sir",L"「米契爾」：是，長官。"},
        Example{G::Hud," 3 Bacon Boy",L"3 「培根小子」"},
        Example{G::Hud,"2 Ace7",L""},
        Example{G::Hud,"2 Victory",L"2 勝利號"},
        Example{G::Hud,"   No Receivers",L"無通訊對象"},
        Example{G::Hud,"KPS:009",L"航速009"},
        Example{G::Hud,"SET:1200",L"設定1200"},
        Example{G::Hud,"Range:095",L"距離 095"},
        Example{G::Hud,"Target:Maniac",L"目標 「狂人」"},
        Example{G::Hud,"Target:Thrakath",L"目標 蘇拉凱"},
        Example{G::Hud,"Target:Thrakhath",L"目標 蘇拉凱"},
        Example{G::Hud,"Target:Deathstroke",L"目標 「絕殺」"},
        Example{G::Hud,"Target:Dralthi",L"目標 爪星式"},
        Example{G::Hud,"Target:Excalibur",L"目標 王者之劍式"},
        Example{G::Nav,"Objective : Protect the Behemoth",L"目標：保護貝希摩斯號"},
        Example{G::Weapon,"Torpedo",L"反物質魚雷"},
        Example{G::Hud,"Nav:Bravo",L"航點 Bravo"},
        Example{G::Hud,"D24",L"誘24"},
        Example{G::Nav,"Objective : Return to the Victory",L"目標：返回勝利號"},
        Example{G::Nav,"Range : 12004m",L"距離：12004 公尺"},
        Example{G::Nav,"Notes : ",L"備註："},
        Example{G::Nav,"Position 3.-2.0",L"座標 3.-2.0"},
        Example{G::Nav,"Mission : Orsini 1",L"任務：奧西尼 1"},
        Example{G::Nav,"Mission : Laconda",L"任務：洛坎達"},
        Example{G::Nav,"Mission : Mystery 3",L"任務：Mystery 3"},
        Example{G::Nav,"Nav Area:Patrol 2",L"導航區域：巡邏區 2"},
        Example{G::Nav,"Nav Area:EXTRACTION POINT",L"導航區域：撤離點"},
        Example{G::Nav,"Nav Area:Zone 0",L"導航區域：區域 0"},
        Example{G::Hud,"Nav:Jump Point 3",L"航點 跳躍點 3"},
        Example{G::Hud,"001",L""}, Example{G::Hud,"35%",L""}, Example{G::Hud,"D34X",L""},
        Example{G::Radio,"Victory: unknown message",L""}, Example{G::Hud,"2 ???",L""}})
        require(translate(e.group,e.text).full()==e.expected,e.text);
}

static void testRadio(wc::FontLayer& font) {
    constexpr int pitch = 672;
    std::vector<BYTE> frame(pitch * 480);
    for (size_t i = 0; i < frame.size(); ++i) frame[i] = BYTE(i * 47);
    auto original = frame;
    RadioUnderlay panel;
    panel.capture(frame.data(),pitch,{115,75,525,103});
    require(panel.matches(frame.data(),pitch,86) && !panel.matches(frame.data(),640,86)
            && !panel.matches(frame.data(),pitch,104), "panel binding");
    for (int y=75; y<=103; ++y) std::fill_n(&frame[y*pitch+115],411,0);
    panel.restore();
    require(original == frame && !panel.source, "underlying HUD restored");
    panel.capture(frame.data(),pitch,{0,445,639,490});
    require(!panel.source, "invalid coverage");
    for (float scale : {1.f, 1007/480.f, 1694/480.f}) {
        Style style{Group::Radio,scale,radioColor};
        auto part = layout(style,translate(Group::Radio,"Cobra: Yes, Sir"),0,90*scale,
                           640*scale,480*scale).at(0);
        for (unsigned opacity : {0u,55u,100u}) {
            auto data = style.render(font,part.text,part.width,part.height,true,opacity);
            int bg = data[4*(part.width*(part.height/2)+1)+3];
            require(std::abs(bg-int(std::round(255*opacity/100.f)))<=1, "radio opacity");
            unsigned white = 0;
            for (size_t i=0;i<data.size();i+=4)
                if (data[i+3]==255 && data[i]>235 && data[i+1]>235 && data[i+2]>235) ++white;
            require(white>0, "opaque lettering");
        }
    }
    std::puts("Radio: 0/55/100% opacity, white text, padded HUD restore OK");
}

static void test(wc::FontLayer& normal, wc::FontLayer& pixel, int height, bool all) {
    const float scale = height/480.f;
    auto render = [&](const Style& style, const Piece& part) {
        return style.render(style.tiny()?pixel:normal,part.text,part.width,part.height,part.centered);
    };
    const Style speedStyle{Group::Hud,scale,speedHintColor};
    for (const auto& pos : {POINT{220,115}, POINT{120,280}, POINT{205,290}}) {
        auto speed = layout(speedStyle,translate(Group::Hud,"KPS:1397"),pos.x*scale,pos.y*scale,
                            640*scale,480*scale);
        RECT bounds{speed.front().x,speed.front().y,speed.back().x+LONG(speed.back().width),
                    speed.back().y+LONG(speed.back().height)};
        RECT set = bounds;
        if (pos.x==120) OffsetRect(&set,0,LONG(-10*scale));
        else OffsetRect(&set,LONG(150*scale),0);
        auto occupied = [&](RECT box) {
            RECT overlap;
            return IntersectRect(&overlap,&box,&set) || IntersectRect(&overlap,&box,&bounds);
        };
        for (auto text : {speedHint(16,true,false,false,false,false),speedHint(64,false,true,false,false,false),
                          speedHint(64,false,false,false,true,false),speedHint(16,false,false,false,false,true)}) {
            Piece hint{text};
            require(placeSpeedHint(speedStyle,hint,bounds,int(640*scale),height,occupied),"speed hint placement");
            auto pixels = render(speedStyle,hint);
            require(std::any_of(pixels.begin(),pixels.end(),[](BYTE p){return p!=0;}),"speed hint render");
        }
    }
    if (all) for (const auto& e : entries) {
        if (std::strchr(e.en,'%')) continue;
        auto group = e.group==Group::Name || e.group==Group::Weapon ? Group::Hud : e.group;
        std::string input = e.en;
        if (group == Group::Radio) input = "Vagabond: " + input;
        if (e.group == Group::Weapon) input += " 12";
        auto line = translate(group,input);
        require(!line.empty(),e.en);
        Style style{group,scale,0xffffff};
        auto parts = layout(style,line,0,40*scale,640*scale,480*scale);
        require(parts.size()==(e.group==Group::Weapon ? 3u : 1u),e.en);
        if (e.group == Group::Weapon)
            require(parts.back().x + style.advance() < 92*scale,"weapon panel overflow");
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
    place(Group::Hud,"FREQUENCY:",150,99);
    place(Group::Hud,"FLY TO WAY AREA",272,99);
    if (height==480 || height==1440) {
        std::ofstream out("build/p3/ui-tests/flight-"+std::to_string(height)+".bgra",std::ios::binary);
        out.write(reinterpret_cast<const char*>(image.data()),image.size());
        require(bool(out),"preview output");
    }
    std::fill(image.begin(),image.end(),0);
    place(Group::Radio,"VICTORY: EXCELLENT WORK, COLONEL. I CAN SEE NOW THAT YOUR REPUTATION",0,18,0xffffff);
    place(Group::Radio,"Victory: is well deserved. You're cleared for landing, Colonel",0,40,0xffffff);
    place(Group::Hud,"NEUTRON GUN",26,75);
    place(Group::Hud,"IMREC MISSILE 1",26,85);
    place(Group::Hud,"FREQUENCY:",155,75);
    place(Group::Hud,"1 Victory",155,85,0x80ff99);
    place(Group::Hud,"2 Hobbes",155,95);
    place(Group::Hud,"FLY TO WAY AREA",278,75);
    if (height == 1440) {
        std::ofstream out("build/p3/ui-tests/flight-return.bgra",std::ios::binary);
        out.write(reinterpret_cast<const char*>(image.data()),image.size());
        require(bool(out),"return preview output");
    }
}

static void testInstruments(wc::FontLayer& regular, wc::FontLayer& pixel) {
    using namespace wc::instruments;
    constexpr int pitch = 704;
    std::vector<BYTE> frame(pitch*480,255);
    for (const auto& p : patterns) {
        std::fill(frame.begin(),frame.end(),255);
        require(!p.matches(frame.data(),pitch),"blank HUD");
        BYTE* start = frame.data()+p.y*pitch+p.x;
        for (int j=0;j<p.h;++j) std::memcpy(start+j*pitch,p.sample+j*p.w,p.w);
        require(p.matches(frame.data(),pitch) && !p.matches(frame.data(),639),"signature");
        start[p.h/2*pitch+p.w/2]^=1;
        require(!p.matches(frame.data(),pitch),"occluded indicator");
        start[p.h/2*pitch+p.w/2]^=1;
        for (int h : {480,758,1007,1694,2160}) {
            float scale = h/480.f;
            Style style{Group::Hud,scale,p.color};
            auto parts = p.layout(style,scale,scale);
            require(parts.size()==(p.w<p.h?2u:1u),"orientation");
            if (p.x==300 && p.y==81) {
                const Style radio{Group::Radio,scale,radioColor};
                const auto prompt = layout(radio,translate(Group::Radio,"EXIT GAME [Y/N]?"),
                                           0,90*scale,640*scale,float(h)).at(0);
                const auto place = [&](int x, int y) {
                    return p.radioTop(x,y,int(prompt.width),int(prompt.height),scale,scale);
                };
                const int top = place(prompt.x,prompt.y);
                require(top>=0 && top+int(prompt.height)<=parts.front().y,"exit overlaps AUTO");
                require(place(prompt.x,top)==top && place(0,prompt.y)==prompt.y &&
                        place(prompt.x,0)==0,"unnecessary radio motion");
            }
            if (p.x==298 && p.y==18) {
                int height = int(std::ceil(28*scale));
                int top = p.radioTop(0,0,int(640*scale),height,scale,scale);
                require(top>=(p.y+p.h)*scale && top+height<=h,"radio at top edge");
            }
            for (const auto& part : parts) {
                auto data = style.render(style.tiny()?pixel:regular,part.text,
                                         part.width,part.height,part.centered);
                unsigned ink = 0;
                for (unsigned i=3;i<data.size();i+=4) {
                    if (data[i]<128) continue;
                    ++ink;
                    float x = (part.x+int(i/4%part.width)+.5f)/scale-p.x;
                    float y = (part.y+int(i/4/part.width)+.5f)/scale-p.y;
                    require(x >= (p.w>p.h?p.skip:0)-1 && x<p.w+1 &&
                            y >= (p.w<p.h?p.skip:0)-1 && y<p.h+1, "instrument bounds");
                }
                require(ink>0,"instrument glyphs");
            }
        }
        p.erase(frame.data(),pitch);
        for (int j=0;j<p.h;++j) {
            for (int i=0;i<p.w;++i) {
                if ((p.w>p.h?i:j)<p.skip)
                    require(start[j*pitch+i]==p.sample[j*p.w+i],"lamp changed");
            }
            require(start[j*pitch+p.w]==255 && start[j*pitch-1]==255,"overrun");
        }
        require(!p.matches(frame.data(),pitch),"duplicate overlay");
    }
    std::printf("Instruments: %zu signatures, 5 heights, lamp and occlusion OK\n",std::size(patterns));
}

#include "text/Transit.h"
#include "input/RelativeMouse.h"
static void testRelativeMouse() {
    wc::mouse::RelativeMouse m;
    auto sample = [&](int x,int y,unsigned time,unsigned ticks=4,int gain=100,bool invert=false) {
        return m.sample(1440+x,847+y,1440,847,time,ticks,gain,invert);
    };
    auto idle = [](wc::mouse::Turn v) {return v.x == 0 && v.y == 0;};
    require(idle(sample(500,300,0)), "discard initial position");
    auto one = sample(1,-1,16);
    require(one.x == 12 && one.y == -12, "one pixel yaw and pitch");
    require(idle(sample(0,0,32)), "stop immediately");
    auto back = sample(-1,1,48,4,100,true);
    require(back.x == -12 && back.y == -12, "reverse and invert");
    auto fast = sample(1200,-500,64);
    require(fast.x == 256 && fast.y == -256 && idle(sample(0,0,80)), "cap and no drift");
    require(sample(5,0,96,10).x * 10 == sample(5,0,112,4).x * 4, "frame time scaling");
    require(sample(1,0,128,4,25).x == 3 && sample(1,0,144,4,200).x == 24, "gain");
    require(idle(sample(5,5,160,0)) && idle(sample(100,100,400)), "zero step and stall");
    m.reset();
    require(idle(sample(100,100,416)), "menu, focus or throttle return");
    require(idle(m.sample(12,12,800,600,432,4,100,false)), "client centre changed");
    std::puts("Relative mouse: 1 px, stop, reversal, gain, frame time and reset OK");
}
int main() {
    try {
        testRelativeMouse();
        for (auto name : {"lift","sc_204","sc_205"}) {
            wc::Transit t(name,1);
            require(!t.press(true,true) && !t.press(true,false) && !t.press(false,true) &&
                    !t.press(true,true) && !t.press(true,false) && t.press(true,true),
                    "room transition requires a fresh click");
            require(wc::Transit(name,2).skip() && !wc::Transit(name,0).interactive(), "transit modes");
        }
        for (auto name : {"jump","sc_203","sc_205a","opening","sc_79","sc_141","sc_206",""})
            require(!wc::Transit(name,2).skip() && !wc::Transit(name,1).interactive(), "preserve story");
        wc::checked(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED));
        examples();
        wc::FontLayer normal(shipFont,shipFamily), pixel(wc::loadout::smallFont,wc::loadout::smallFamily);
        testRadio(normal);
        testInstruments(normal,pixel);
        for (int h : {480,600,640,758,1007,1080,1440,1694,2160})
            test(normal,pixel,h,h==480 || h==1007 || h==2160);
        std::printf("Flight: %zu display keys, 9 heights, radio, comms, weapons and navigation OK\n",
                    std::size(entries));
        return 0;
    } catch (const std::exception& e) {
        std::fprintf(stderr,"Flight: %s\n",e.what());
    } catch (HRESULT hr) {
        std::fprintf(stderr,"Flight: %08lx\n",hr);
    }
    return 1;
}
