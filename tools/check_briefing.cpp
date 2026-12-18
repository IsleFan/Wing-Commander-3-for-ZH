// Exercise the simulator and board without starting a campaign or touching saves.
#include "text/Briefing.h"
#include "JumpTable.h"
#include <cstdio>
#include <fstream>
#pragma comment(lib, "windowscodecs")
#pragma comment(lib, "ole32")
#pragma comment(lib, "dwrite")
#pragma comment(lib, "d2d1")

using namespace wc::briefing;
static void require(bool ok, const char* why) {
    if (!ok) throw std::runtime_error(why);
}

int main() {
    try {
        wc::checked(CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED));
        require(!std::strcmp(wc::jumpCaption("Jumping to..."),u8"正在跳躍至……") &&
                !std::strcmp(wc::jumpCaption("The Orsini System"),u8"奧西尼星系") &&
                !std::strcmp(wc::jumpCaption("The Sol System - Earth Orbit"),u8"太陽系（地球軌道）") &&
                !std::strcmp(wc::jumpCaption("Other"),"Other"),"movie captions");
        require(translate(Role::Title,"Training Mission 10")==L"訓練任務 10", "training");
        require(translate(Role::Title,"Mission B2*")==L"任務 B2*", "alternate");
        require(translate(Role::Title,"Mission B3*").empty(), "unknown mission");
        require(translate(Role::Board,"TOTAL KILLS: 003")==L"總擊墜數：003", "score");
        require(translate(Role::Board,"TOTAL KILLS: 12%").empty(), "invalid score");
        require(translate(Role::Slot,"EMPTY.")==L"空白欄位" &&
                translate(Role::Slot,"0001").empty() && translate(Role::Slot,"GAME SAVED.").empty(),
                "save titles");
        require(translate(Role::Save,"GAME LOADED.")==L"已讀取遊戲" &&
                translate(Role::Save,"GAME SAVED.")==L"已儲存遊戲", "save status");
        require(translate(Role::Save,"5000 bytes minimum required.")==L"至少需要 5000 位元組。" &&
                translate(Role::Save,"game file. 3000 bytes minimum required.")==L"至少需要 3000 位元組。" &&
                translate(Role::Save,"3000 bytes").empty(), "space required");
        require(translate(Role::Spec,"ARMOR LEFT/RIGHT: 150mm")==L"左右裝甲：150 毫米", "spec");
        require(translate(Role::Launch,"Landing Gear Retracted")==L"起落架已收起", "launch");
        const Text exitPrompt{Role::Exit, translate(Role::Exit," EXIT GAME [Y/N]? "),false};
        require(exitPrompt.zh == L"離開遊戲？ [Y/N]" &&
                exitPrompt.zh == wc::flight::translate(wc::flight::Group::Radio,
                                                       "Exit to Windows? [Y/N]").label,
                "ship and flight exit prompts");
        require(translate(Role::Exit,"    Sortir [O/N]?    ").empty() &&
                translate(Role::Exit,"    Zur\x81" "ck [J/N]?   ").empty(),
                "preserve other languages' exit keys");
        require(translate(Role::Pilot,"Cobra (DECEASED)")==L"「眼鏡蛇」（陣亡）", "pilot");
        require(translate(Role::Player,"Cobra").empty(), "custom callsign");
        require(translate(Role::Player,"NOT LOGGED IN")==L"尚未登入", "logged out");
        require(translate(Role::EmptyList,"AVAILABLE")==L"可選任務" &&
                translate(Role::EmptyBrief,"AVAILABLE")==L"任務簡報", "context");
        wc::FontLayer regular(shipFont,shipFamily), pixel(wc::loadout::smallFont,wc::loadout::smallFamily);
        for (int h : {480,600,758,1007,1440,1694,2160}) {
            const Layout prompt(Role::Exit,h/480.f);
            const wc::flight::Style radio{wc::flight::Group::Radio,h/480.f,wc::flight::radioColor};
            require(!prompt.tiny && Layout::centered(Role::Exit) &&
                    prompt.render(exitPrompt,regular) ==
                    radio.render(regular,exitPrompt.zh,prompt.width,prompt.height,true),
                    "centered flight style for ship exit");
            unsigned titles = 0, body = 0;
            for (const auto& row : entries) {
                std::string en(row.en);
                auto token = en.find("%d");
                if (token != en.npos) en.replace(token,2,"12345");
                Text line{row.role, translate(row.role,en), false};
                require(!line.zh.empty(), row.en);
                titles += row.role == Role::Title;
                body += row.role == Role::Body;
                Layout layout(row.role,h/480.f);
                const auto& font = layout.tiny ? pixel : regular;
                auto data = layout.render(line,font);
                unsigned count = 0;
                for (unsigned i=3; i<data.size(); i+=4) {
                    if (data[i]<128) continue;
                    ++count;
                    auto x = i/4%layout.width;
                    require(x+1 < layout.width, row.en);
                    if (row.role == Role::Body) require(x < 200*h/480, row.en);
                    if (row.role == Role::Pilot) require(x < 120*h/480, row.en);
                }
                require(count != 0,row.en);
                if (row.role == Role::Title || row.role == Role::Slot) {
                    line.dim = true;
                    require(data != layout.render(line,font), "selection contrast");
                }
            }
            require(titles==64 && body==25,"simulator coverage");
        }
        std::printf("Briefing: %zu keys, 7 heights, selection, pilots and scores OK\n",std::size(entries));
        return 0;
    } catch (const std::exception& e) {
        std::fprintf(stderr,"Briefing: %s\n",e.what());
    } catch (HRESULT hr) {
        std::fprintf(stderr,"Briefing: %08lx\n",hr);
    }
    return 1;
}
