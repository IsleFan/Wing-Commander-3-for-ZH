"""Check translations and generate the P3 sources in build/ without editing upstream."""
import csv
import hashlib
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
from stage_ship import ROOT, OUT, GAME, check_game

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
    if hashlib.sha256(font.read_bytes()).hexdigest() != config["sha256"]:
        raise ValueError("Unexpected font version")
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
constexpr wchar_t shipFont[] = L{quote(font.resolve().as_posix())};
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
    (SRC / "FlightTable.h").write_text(flight_header(), encoding="utf8")
    (SRC / "BriefingTable.h").write_text(briefing_header(), encoding="utf8")
    (SRC / "InstrumentTable.h").write_text(instrument_header(), encoding="utf8")
    (SRC / "JumpTable.h").write_text(jump_header(), encoding="utf8")
    vlc = SRC / "libvlc_Movies.cpp"
    replace(vlc, '#include "libvlc_Movies.h"', '#include "libvlc_Movies.h"\n#include "JumpTable.h"')
    replace(vlc, "mediaPlayer.setMarqueeString(libvlc_marquee_Text, text);",
            "mediaPlayer.setMarqueeString(libvlc_marquee_Text, wc::jumpCaption(text));")
    (SRC / "ShipTable.h").write_text(header, encoding="utf8")
    audit(SRC)
    (SRC / "LoadoutTable.h").write_text(loadout_header(), encoding="utf8")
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
