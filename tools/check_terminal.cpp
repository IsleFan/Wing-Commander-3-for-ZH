// Offline checks against the actual decoded panels, with a padded row pitch.
#include "text/TerminalRender.h"
#include "ShipTable.h"
#include <fstream>
#include <cstdio>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

using namespace wc::ui;
constexpr int pitch = 704;
static const Finder finder;
static const std::string folder = "build/p3/ui-tests/";

static void require(bool ok, const char* detail) {
    if (!ok) throw std::runtime_error(detail);
}
// Composite the controls page at the 640x480 coordinates of the test scene.
// Check that the background, controls and pressed buttons remain independent.
static void controls() {
    std::vector<BYTE> frame(pitch*480);
    auto blit = [&](const std::string& name, int x, int y) {
        const auto* s = std::find_if(std::begin(stamps), std::end(stamps),
            [&](const auto& stamp){ return stamp.name == name; });
        require(s != std::end(stamps), "missing controls fixture");
        std::ifstream input(folder+name+".raw", std::ios::binary);
        for (int row = 0; row < s->h; ++row)
            require(bool(input.read((char*)&frame[(row+y)*pitch+x], s->w)), "short controls fixture");
    };
    for (std::string state : {"0", "1"}) {
        blit("126_0",20,26);
        blit("130_"+state,147,406);
        blit("131_"+state,433,406);
        // Simulate the dynamic Music checkbox and volume value.
        for (int y = 113; y < 125; ++y) {
            std::fill_n(&frame[y*pitch+91],14,16);
            std::fill_n(&frame[y*pitch+407],17,255);
        }
        const auto found = finder.find(frame.data(),pitch);
        int count = 0;
        for (size_t i=0; i<found.size(); ++i) {
            if (!found[i].found) continue;
            const std::string name = stamps[i].name;
            require(name=="126_0" || name=="130_"+state || name=="131_"+state, "unexpected control");
            erase(stamps[i], &frame[found[i].y*pitch+found[i].x], pitch);
            ++count;
        }
        require(count==3, "controls page incomplete");
        require(frame[114*pitch+93]==16 && frame[114*pitch+410]==255, "control overwritten");
    }
}
static void flightButtons(const wc::FontLayer& font) {
    auto read = [](std::string name) {
        std::ifstream input(folder+name+".raw",std::ios::binary);
        std::vector<BYTE> frame(pitch*480);
        for (int y=0;y<480;++y)
            require(bool(input.read((char*)&frame[y*pitch],640)), "Alt+O fixture");
        return frame;
    };
    const auto normal = read("flight_0");
    const auto released = finder.find(normal.data(),pitch);
    const auto* stamp = std::find_if(std::begin(stamps),std::end(stamps),
        [](const auto& s) { return std::strcmp(s.name,"flight_0")==0; });
    require(stamp!=std::end(stamps) && stamp->labelCount==44,"Alt+O screen");
    const auto index = stamp-stamps;
    require(released[index].found && released[index].held==-1,"Alt+O released");
    auto clean = normal;
    erase(*stamp,clean.data(),pitch);
    const auto regular = render(*stamp,font,640,480);
    for (int n=0;n<4;++n) {
        const auto pressed = read("flight-held-"+std::to_string(n));
        auto frame = pressed;
        auto matches = finder.find(frame.data(),pitch);
        const int held = stamp->labelCount-4+n;
        require(matches[index].found && matches[index].held==held,"Alt+O press");
        const auto& label = stamp->labels[held];
        const auto highlighted = render(*stamp,font,640,480,held);
        require(highlighted!=regular,"missing button feedback");
        for (size_t p=0;p<regular.size();++p) if (regular[p]!=highlighted[p]) {
            int x = int(p/4%640), y = int(p/4/640);
            require(x>=label.x && x<label.x+label.width && std::abs(y-label.y)<12,"wrong highlight");
        }
        erase(*stamp,frame.data(),pitch);
        require(frame==clean,"pressed English visible or rim changed");
        restoreRows(matches,frame.data(),pitch,0,10);
        require(frame==pressed,"partial upload lost pressed ink");
        int pointer = label.y*pitch + label.x + label.width/2;
        for (int y=-4;y<=4;++y) std::fill_n(&frame[pointer+y*pitch-4],9,254);
        matches = finder.find(frame.data(),pitch);
        require(matches[index].found && matches[index].held==held,"Alt+O held with cursor");
        erase(*stamp,frame.data(),pitch);
        require(frame[pointer]==254,"Alt+O cursor erased");
        std::copy_n(&normal[358*pitch],17*pitch,&frame[358*pitch]);
        restoreRows(matches,frame.data(),pitch,358,17);
        require(frame==normal,"Alt+O release");
    }
    std::puts("Alt+O: all 4 buttons, highlight, cursor, partial upload and release OK");
}
static void check(const UiStamp& stamp, const wc::FontLayer& font) {
    const std::string path = folder + stamp.name;
    std::vector<BYTE> source(stamp.w*stamp.h), frame(pitch*480, 0);
    std::ifstream file(path+".raw", std::ios::binary);
    require(bool(file.read((char*)source.data(), source.size())), "fixture");
    const int x = (640-stamp.w)/2, y = (480-stamp.h)/2;
    auto* origin = frame.data()+y*pitch+x;
    for (int j = 0; j < stamp.h; ++j)
        std::memcpy(origin+j*pitch, source.data()+j*stamp.w, stamp.w);
    auto verify = [&] {
        const auto found = finder.find(frame.data(), pitch);
        for (size_t i = 0; i < found.size(); ++i) {
            if (&stamps[i] == &stamp)
                require(found[i].found && found[i].x == x && found[i].y == y, "missed shape");
            else if (found[i].found)
                throw std::runtime_error(std::string("false match: ")+stamps[i].name);
        }
    };
    verify();
    const auto clean = frame;
    for (const auto& a : anchors) {
        if (&stamps[a.index] != &stamp) continue;
        for (int dy = -5; dy <= 5; ++dy)
            for (int dx = -5; dx <= 5; ++dx)
                if (dx*dx + dy*dy <= 25)
                    frame[(y+a.y+dy)*pitch+x+a.x+dx] = 254;
        verify();
        erase(stamp, origin, pitch);
        require(origin[a.y*pitch+a.x] == 254, "cursor erased");
        std::copy(clean.begin(), clean.end(), frame.begin());
    }
    erase(stamp, origin, pitch);
    for (int i = 0; i < stamp.count; ++i) {
        const auto p = stamp.pixels[i];
        require(origin[p.y*pitch+p.x] == p.background, "ink not removed");
    }
    // Check the entire face, including the gaps that previously exposed
    // the released button's English shadow. Keep the original outer rim.
    if (stamp.colors == 1 && path.back() == '1') {
        require(stamp.count > stamp.opaqueCount, "missing pressed-button underlay");
        for (int j = 2; j < stamp.h-2; ++j)
            for (int i = 2; i < stamp.w-2; ++i)
                require(origin[j*pitch+i] == stamp.background[0], "English shadow remains");
        if (std::strcmp(stamp.name, "125_1") == 0) {
            require(stamp.count-stamp.opaqueCount == 362, "duty log Return shadow");
            for (int j = 0; j < stamp.h; ++j)
                for (int i = 0; i < stamp.w; ++i)
                    if (j < 2 || j >= stamp.h-2 || i < 2 || i >= stamp.w-2)
                        require(origin[j*pitch+i] == source[j*stamp.w+i], "Return border changed");
        }
        auto p = stamp.pixels[stamp.opaqueCount];
        std::copy(clean.begin(), clean.end(), frame.begin());
        origin[p.y*pitch+p.x] = 254;
        verify();
        erase(stamp, origin, pitch);
        require(origin[p.y*pitch+p.x] == 254, "cursor over shadow erased");
        origin[p.y*pitch+p.x] = p.background;
    }
    std::ofstream bg(path+".clean", std::ios::binary);
    for (int j = 0; j < stamp.h; ++j)
        bg.write((const char*)origin+j*pitch,stamp.w);
    for (int height : {480, 1007, 1080, 1694, 2160}) {
        const UINT w = UINT(std::round(stamp.w*height/480.0));
        const UINT h = UINT(std::round(stamp.h*height/480.0));
        auto pixels = render(stamp, font, w, h);
        bool visible = false;
        for (size_t i = 3; i < pixels.size(); i+=4) if (pixels[i]) {
            visible = true;
            const auto xx = (i/4)%w, yy = (i/4)/w;
            require(xx && yy && xx+1<w && yy+1<h, "clipped text");
        }
        require(visible, "empty layer");
        if (height == 1007)
            std::ofstream(path+".bgra", std::ios::binary).write((const char*)pixels.data(),pixels.size());
    }
}

int main() {
    wc::checked(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED));
    try {
        wc::FontLayer font(shipFont, shipFamily);
        for (const auto& stamp : stamps) {
            try { check(stamp, font); }
            catch (...) { std::fprintf(stderr, "UI %s: ", stamp.name); throw; }
        }
        controls();
        flightButtons(font);
        std::vector<BYTE> blank(pitch*480, 0);
        for (int color : {0, 5, 32, 60, 255}) {
            std::fill(blank.begin(), blank.end(), BYTE(color));
            for (const auto& match : finder.find(blank.data(), pitch))
                require(!match.found, "matched a blank frame");
        }
        std::printf("Terminal UI: %zu shapes, 5 resolutions, cursor and blank frames OK\n", std::size(stamps));
    } catch (const std::exception& e) {
        std::fprintf(stderr, "%s\n", e.what());
        return 1;
    } catch (HRESULT hr) {
        std::fprintf(stderr, "Draw error %08X\n", unsigned(hr));
        return 1;
    }
    CoUninitialize();
}
