"""Check translations and generate the P3 sources in build/ without editing upstream."""
import csv
import json
import shutil
import subprocess
from pathlib import Path

from fontTools.ttLib import TTFont
from callsigns import check_callsigns
from movie_choices import choice_header
from terminal_ui import build_ui
from controller_ui import localize
from loadout import loadout_header
from flight import flight_header
from briefing import briefing_header, jump_header
from instruments import instrument_header
from audit_ui import audit
from phase1 import verify
from stage_ship import ROOT, OUT, GAME, check_game, font_notices, font_path

SRC = OUT / "src"
REF = ROOT / "references"


def replace(path, old, new):
    source = path.read_text(encoding="utf8")
    if source.count(old) != 1:
        raise ValueError(f"Unexpected upstream source in {path}: {old}")
    path.write_text(source.replace(old, new), encoding="utf8")


def table():
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    font = Path(config["font"])
    verify(font, config["sha256"])
    menu = config["roles"]["menu"]
    colors = config["choiceColors"]
    with (ROOT / "translations/zh-TW/ship.tsv").open(encoding="utf-8-sig") as file:
        reader = csv.reader(file, delimiter="\t")
        next(reader)
        rows = list(reader)
    with (ROOT / "build/p1/candidates.jsonl").open(encoding="utf8") as file:
        original = [j["en"] for j in map(json.loads, file) if j["kind"] == "titl"]
    if len(rows) != len(set(original)) or set(dict(rows)) != set(original):
        raise ValueError("Ship titles missing, duplicated or unknown")
    with TTFont(font) as ttf:
        cmap = ttf.getBestCmap()
        for en, zh in rows:
            check_callsigns(en, zh)
            if not zh.strip() or any(ord(c) not in cmap for c in zh):
                raise ValueError(f"Missing text or glyph for {en}")
    print(f"{len(rows)} unique titles, {len(original)} source records, all glyphs present")
    quote = lambda s: json.dumps(s, ensure_ascii=False)
    entries = ",\n".join(f"    {{{quote(en)}, L{quote(zh)}}}" for en, zh in rows)
    return f"""#pragma once
constexpr wchar_t shipFont[] = L{quote(str(font_path(config)))};
constexpr wchar_t shipFamily[] = L{quote(config['family'])};
constexpr float referenceHeight = {float(config['reference_height'])}f;
constexpr float menuSize = {float(menu['size'])}f;
constexpr float menuOutline = {float(menu['outline'])}f;
constexpr unsigned menuColor = 0x{menu['color']};
constexpr unsigned choiceAvailable = 0x{colors['available']};
constexpr unsigned choiceSelected = 0x{colors['selected']};
constexpr unsigned choiceUnavailable = 0x{colors['unavailable']};
constexpr struct ShipRow {{ const char* en; const wchar_t* zh; }} shipTable[] = {{
{entries}
}};
"""


def stage_fonts():
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    for face in (config, config["loadoutSmall"]):
        source = Path(face["font"])
        verify(source, face["sha256"])
        for directory in (OUT, GAME):  # Test executables and WC3W.EXE
            target = directory / font_path(face)
            target.parent.mkdir(parents=True, exist_ok=True)
            if not target.exists():
                shutil.copyfile(source, target)
            verify(target, face["sha256"])
            for notice, relative in font_notices(face):
                shutil.copyfile(notice, directory / relative)


def patch_movies(vlc, header):
    # A chain can contain many 1080p players in one 32-bit process. VLC 3
    # retains decoder resources at EndReached until the player is stopped.
    # Keep the surface for transitions and free the decoder on the game thread,
    # never from a VLC callback or while the tail of the clip is still playing.
    replace(header, '#include "libvlc_common.h"',
            '#include "libvlc_common.h"\n#include <atomic>\n#include "text/RadioClock.h"')
    replace(header, "    LONG list_num;\n    bool isPlaying;\n    bool hasPlayed;\n    bool isError;\n    bool paused;",
            """    LONG list_num;
    std::atomic<bool> isPlaying{false}, hasPlayed{false}, isError{false};
    std::atomic<bool> ended{false};
    mutable std::atomic<DWORD> lastFrame{0};
    bool paused;""")
    replace(header, "    bool initialised_for_play;\n    float position;\n    bool is_vlc_playing;",
            "    std::atomic<bool> initialised_for_play{false};\n    float position;\n"
            "    std::atomic<bool> is_vlc_playing{false};")
    poll = "bool IsPlaying(MOVIE_STATE* p_movie_state) {"
    replace(header, poll + "\n\n        if (hasPlayed && !isPlaying && next)",
            poll + """
        if (next && ended.load() && ended.exchange(false))
            mediaPlayer.stop();
        // Read in reverse publication order so that a handoff cannot look
        // like a stop between checking the successor and returning.
        const bool playing = isPlaying;
        const bool finished = hasPlayed;
        if (finished && next)""")
    replace(header, "p_movie_state->isPlaying = isPlaying;", "p_movie_state->isPlaying = playing;")
    replace(header, "p_movie_state->hasPlayed = hasPlayed;", "p_movie_state->hasPlayed = finished;")
    tail = "p_movie_state->isError = isError;\n        }\n\n        return "
    replace(header, tail + "isPlaying;", tail + "playing;")
    # Leave evidence in the standard log if audio reaches the end long
    # after the last video callback. Do not log frame-by-frame or store paths.
    replace(header, "        Display_Dx_Present(PRESENT_TYPE::movie);",
            "        Display_Dx_Present(PRESENT_TYPE::movie);\n        lastFrame = GetTickCount();")
    end_log = 'Debug_Info_Movie("LibVlc_Movie: end reached: %s", path.c_str());'
    replace(header, end_log, end_log + r"""
        const DWORD frame = lastFrame.load();
        const DWORD gap = GetTickCount() - frame;
        if (!frame || gap > 1500)
            Debug_Info_Error("Movie video gap: %.40s, last frame age: %lu ms (0 = no frame)",
                path.c_str() + (path.find_last_of("/\\") + 1), frame ? gap : 0UL);""")
    # The gapless handoff normally starts the successor before EndReached.
    # Only start it here if we missed that window (e.g. a very short clip).
    replace(header, """        if (next)
            next->Play();
        isPlaying = false;
        hasPlayed = true;""", """        if (next && !hasPlayed)
            next->Play();
        hasPlayed = true;
        isPlaying = false;
        ended = true;""")
    replace(vlc, "if (next && !next->IsPlaying() && !next->IsError())",
            "if (next && !hasPlayed && !next->IsPlaying() && !next->IsError())")
    replace(vlc, "            isPlaying = false;\n            hasPlayed = true;",
            "            hasPlayed = true;\n            isPlaying = false;")
    replace(vlc, "    mediaPlayer.setMedia(media);\n\n    initialised_for_play = false;",
            '    libvlc_media_add_option(media, ":avcodec-threads=2");\n'
            '    mediaPlayer.setMedia(media);\n\n    initialised_for_play = false;')
    # Keep the sample clock on the player so unload resets it automatically.
    replace(header, "    bool hasPlayed;\n    bool isError;\n    bool paused;\n    bool play_setup_start;",
            "    std::atomic<bool> hasPlayed{false};\n    bool isError;\n    bool paused;\n    bool play_setup_start;")
    replace(header, "    bool Check_Play_Time() {", """    wc::flight::RadioClock radioClock;
    const char* RadioPosition(long long& ms) {
        if (HasPlayed()) return nullptr;
        ms = radioClock.position(mediaPlayer.time(), GetTickCount64());
        return path.c_str();
    }
    bool Check_Play_Time() {""")
    anchor = "LibVlc_MovieInflight* pMovie_vlc_Inflight = nullptr;"
    replace(vlc, anchor, anchor + """
const char* CurrentRadioMovie(long long& ms) {
    return pMovie_vlc_Inflight ? pMovie_vlc_Inflight->RadioPosition(ms) : nullptr;
}
""")


def patch_mouse():
    shutil.copyfile(ROOT / "src/input/RelativeMouse.cpp", SRC / "RelativeMouse.cpp")
    mouse = SRC / "Mod_Mouse.cpp"
    display = SRC / "Mod_Display.cpp"
    rotation = SRC / "Mod_ObjectRotation.cpp"
    for path in (mouse, display, rotation):
        replace(path, '#include "pch.h"', '#include "pch.h"\n#include "input/RelativeMouse.h"')
    signature = "static LONG Fix_Space_Mouse_Movement(LONG* p_x, LONG* p_y) {"
    replace(mouse, signature, signature + "\n    if (wc::mouse::steer(p_x, p_y)) return 0;")
    replace(display, "if (last_profile_type != current_pro_type) {",
            "if (last_profile_type != current_pro_type) {\n        wc::mouse::reset();")
    replace(display, "case WM_ACTIVATEAPP:",
            "case WM_ACTIVATEAPP:\n        wc::mouse::reset();")
    # Keep tiny rotations between frames without changing the player's INI
    # or applying the enhanced matrix to other ships.
    replace(rotation, "if (player_matrix_enabled && (void*)(obj_struct[2]) == *pp_wc3_player_obj_struct)",
            "if ((void*)(obj_struct[2]) == *pp_wc3_player_obj_struct &&\n"
            "        (player_matrix_enabled || (*p_wc3_controller_mouse && wc::mouse::relative())))")


def prepare():
    check_game(GAME)
    for name, revision in [("wc3enh", "7be6298a0c1a4a13fc3be51feeafc8961333b85f"),
                           ("libvlcpp", "3f9e8d1546771984be7393f660abe4e96e9a93d4")]:
        result = subprocess.check_output(["git", "-C", REF / name, "rev-parse", "HEAD"], text=True)
        if result.strip() != revision:
            raise ValueError(f"Use {name} at {revision}")
    header = table() + choice_header()
    upstream = REF / "wc3enh/wc3w_en"
    shutil.copytree(upstream, SRC, dirs_exist_ok=True)
    for pattern in ("*.cpp", "*.h"):
        for f in upstream.glob(pattern):
            (SRC / f.name).write_text(f.read_bytes().decode("cp1252"), encoding="utf8", newline="")
    shutil.copyfile(REF / "wc3enh/LICENSE", GAME / "License_Files/wc3enh-MIT.txt")
    shutil.copyfile(ROOT / "src/text/ShipText.cpp", SRC / "ShipText.cpp")
    shutil.copyfile(ROOT / "src/text/FlightText.cpp", SRC / "FlightText.cpp")
    patch_mouse()
    (SRC / "FlightTable.h").write_text(flight_header(), encoding="utf8")
    (SRC / "BriefingTable.h").write_text(briefing_header(), encoding="utf8")
    (SRC / "InstrumentTable.h").write_text(instrument_header(), encoding="utf8")
    (SRC / "JumpTable.h").write_text(jump_header(), encoding="utf8")
    vlc = SRC / "libvlc_Movies.cpp"
    patch_movies(vlc, SRC / "libvlc_Movies.h")
    replace(vlc, '#include "libvlc_Movies.h"', '#include "libvlc_Movies.h"\n#include "JumpTable.h"')
    replace(vlc, "mediaPlayer.setMarqueeString(libvlc_marquee_Text, text);",
            "mediaPlayer.setMarqueeString(libvlc_marquee_Text, wc::jumpCaption(text));")
    (SRC / "ShipTable.h").write_text(header, encoding="utf8")
    audit(SRC)
    (SRC / "LoadoutTable.h").write_text(loadout_header(), encoding="utf8")
    stage_fonts()
    build_ui(SRC)
    localize(SRC)
    replace(SRC / "exports.def", "LIBRARY ddraw.dll", "LIBRARY wc3en.dll")
    # The upstream constructor tests this pointer before its first assignment.
    dx = SRC / "Display_DX11.h"
    replace(dx, "UINT numConstantBuffers;", "UINT numConstantBuffers = 0;")
    replace(dx, "ID3D11Buffer** lpd3dConstantBuffers;", "ID3D11Buffer** lpd3dConstantBuffers = nullptr;")
    replace(SRC / "Mod_Display.cpp", "//Joysticks.Update();",
            "extern void InstallShipText();\n    InstallShipText();\n"
            "    extern void InstallFlightText();\n    InstallFlightText();")
    mod = SRC / "Mod_Display.cpp"
    replace(mod, "static BOOL Window_Setup(HWND hwnd) {", """#include "input/GameIme.h"
static bool disableGameIme = false;
static BOOL Window_Setup(HWND hwnd) {
    disableGameIme = ConfigReadInt_InGame(L"WC3_ZH", L"DISABLE_IME", 1) == 1;
    wc::applyGameIme(hwnd, disableGameIme);""")
    replace(mod, "case WM_SETFOCUS:", """case WM_INPUTLANGCHANGE:
        wc::applyGameIme(hwnd, disableGameIme);
        break;
    case WM_SETFOCUS:
        wc::applyGameIme(hwnd, disableGameIme);""")
    replace(mod, "static void Lock_Space_Surfaces() {", "static void Lock_Space_Surfaces() {\n"
            "    extern void BeginFlightText();\n    BeginFlightText();")
    replace(mod, "        surface_space2D->Unlock();",
            "    {\n        extern void DrawInstruments(BYTE*, LONG);\n"
            "        DrawInstruments(pbuffer_space_2D, buffer_space_2D_pitch);\n"
            "        surface_space2D->Unlock();\n    }")
    replace(SRC / "Mod_Keyboard.cpp",
            "wc3_draw_text_to_buff(p_toBuff, x, y, unk1, text_buff, p_pal_offsets);",
            "extern void DrawFlightMenu(DRAW_BUFFER_MAIN*,DWORD,DWORD,DWORD,char*,BYTE*,bool);\n"
            "    DrawFlightMenu(p_toBuff,x,y,unk1,text_buff,p_pal_offsets,"
            "line_num - 1 == vdu_comms_selected_line);")
    replace(mod, "static BYTE* LockSurface() {", """extern void UploadShipText(BYTE*, LONG, int, int);
static BYTE* shipUpload = nullptr;
static BYTE* LockSurface() {""")
    replace(mod, "return (BYTE*)pSurface;", "shipUpload = (BYTE*)pSurface;\n    return shipUpload;")
    replace(mod, "    fBuff += subY * fWidth;", "    shipUpload = pSurface;\n    fBuff += subY * fWidth;")
    code = mod.read_text(encoding="utf8")
    if code.count("surface_gui->Unlock();") != 2:
        raise ValueError("Unexpected GUI upload count")
    full, partial, tail = code.split("surface_gui->Unlock();")
    def upload(rows):
        return (f"UploadShipText(shipUpload, *p_wc3_main_surface_pitch, {rows});\n"
                "    shipUpload = nullptr;\n    surface_gui->Unlock();")
    mod.write_text(full + upload("0, GUI_HEIGHT") + partial + upload("subY, subHeight") + tail,
                   encoding="utf8")
    # GUI and flight staging textures are created with both CPU access flags.
    replace(dx, "pD3DDevContext->Map(pTex_Staging, 0, D3D11_MAP_WRITE, 0, &mappedResource);",
            "pD3DDevContext->Map(pTex_Staging, 0, shipReadback ? D3D11_MAP_READ_WRITE : D3D11_MAP_WRITE, 0, &mappedResource);")
    replace(dx, "class DrawSurface : public BASE_DISPLAY_SURFACE {\npublic:",
            "class DrawSurface : public BASE_DISPLAY_SURFACE {\npublic:\n    bool shipReadback = false;")
    replace(dx, "return staging->Lock(lpSurface, p_lPitch);",
            "extern DrawSurface8_RT *surface_gui, *surface_space2D;\n"
            "        staging->shipReadback = (this == surface_gui || this == surface_space2D);\n"
            "        return staging->Lock(lpSurface, p_lPitch);")
    display = SRC / "Display_DX11_Functions.cpp"
    movies = SRC / "Mod_Movies.cpp"
    replace(movies, '#include "configTools.h"', '#include "configTools.h"\n#include "text/Transit.h"')
    signature = "static BOOL Play_HD_Movie(char* mve_path, BYTE fade_out) {"
    replace(movies, signature, signature + """
    std::string scene;
    Get_Movie_Name_From_Path(mve_path, &scene);
    wc::Transit transit(scene, ConfigReadInt_InGame(L"WC3_ZH", L"TRANSIT", 0));
    if (transit.skip()) return TRUE;
""")
    replace(movies, "static BOOL Play_HD_Movie_Sequence(char* mve_path) {",
            "static BOOL Play_HD_Movie_Sequence(char* mve_path, wc::Transit& transit) {")
    replace(movies, "if (Play_HD_Movie_Sequence(mve_path)) {",
            "if (Play_HD_Movie_Sequence(mve_path, transit)) {\n"
            "            if (transit.clicked) exit_flag = TRUE;")
    poll = "            if (!pMovie_vlc->IsPlaying(&movie_state)) {"
    code = movies.read_text(encoding="utf8")
    start = code.index("static BOOL Play_HD_Movie_Sequence(")
    if code[start:].count(poll) != 1:
        raise ValueError("Unexpected HD player loop")
    movies.write_text(code[:start] + code[start:].replace(poll, """            if (transit.interactive() &&
                transit.press(GetForegroundWindow() == GetActiveWindow() && GetActiveWindow(),
                              (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0))
                exit_flag = TRUE;
""" + poll), encoding="utf8")
    replace(movies, "LibVlc_Movie* pMovie_vlc = nullptr;", """extern bool DrawMovieOption(char*, int, bool, const BYTE*, LONG);
extern void ClearMovieOptions();
LibVlc_Movie* pMovie_vlc = nullptr;""")
    # The two base draws and the highlight draw use different embedded palettes.
    signature = "DWORD unk1, char* text_buff, BYTE* p_pal_offsets)"
    common = "static void Movie_Draw_Choice_Text(DRAW_BUFFER_MAIN* p_toBuff, LONG x, LONG y, " + signature
    replace(movies, common, common[:-1] + ", bool highlight = false)")
    highlight = ("static void Movie_Draw_Choice_Text_Highlight(DRAW_BUFFER_MAIN* p_toBuff, DWORD x, DWORD y, "
                 + signature + " {\n\n    Movie_Draw_Choice_Text(p_toBuff, x, y, unk1, text_buff, p_pal_offsets)")
    replace(movies, highlight, highlight[:-1] + ", true)")
    replace(movies, "    LONG text_height = 18;", """    if (pMovie_vlc && DrawMovieOption(text_buff, is_top ? 0 : 1, highlight, p_pal_offsets, movie_height))
        return;
    LONG text_height = 18;""")
    # Clear our overlay whenever the engine erases the native options.
    code = movies.read_text(encoding="utf8")
    if code.count("surface_gui->Clear_Texture(") != 5:
        raise ValueError("Unexpected movie clear paths")
    movies.write_text(code.replace("surface_gui->Clear_Texture(",
        "ClearMovieOptions(), surface_gui->Clear_Texture("), encoding="utf8")
    present = "HRESULT hr = g_d3dSwapChain->Present(1, 0);"
    replace(display, present, "extern void PresentShipText(bool);\n"
            "    extern void PresentMovieOptions();\n"
            "    PresentShipText(present_type == PRESENT_TYPE::gui);\n"
            "    extern void PresentFlightText();\n"
            "    if (present_type == PRESENT_TYPE::space) PresentFlightText();\n"
            "    if (present_type == PRESENT_TYPE::movie) PresentMovieOptions();\n    " + present)
    replace(display, "void Display_Dx_Destroy() {", "void Display_Dx_Destroy() {\n"
            "    extern void ResetShipText();\n    ResetShipText();\n"
            "    extern void ResetFlightText();\n    ResetFlightText();")


if __name__ == "__main__":
    prepare()
