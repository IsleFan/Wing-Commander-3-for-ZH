"""Check translations and generate the P3 sources in build/ without editing upstream."""
import csv
import hashlib
import json
import shutil
import subprocess
from pathlib import Path

from fontTools.ttLib import TTFont
from callsigns import check_callsigns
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
    header = table()
    upstream = REF / "wc3enh/wc3w_en"
    shutil.copytree(upstream, SRC, dirs_exist_ok=True)
    for pattern in ("*.cpp", "*.h"):
        for f in upstream.glob(pattern):
            (SRC / f.name).write_text(f.read_bytes().decode("cp1252"), encoding="utf8", newline="")
    shutil.copyfile(REF / "wc3enh/LICENSE", GAME / "License_Files/wc3enh-MIT.txt")
    shutil.copyfile(ROOT / "src/text/ShipText.cpp", SRC / "ShipText.cpp")
    (SRC / "ShipTable.h").write_text(header, encoding="utf8")
    replace(SRC / "exports.def", "LIBRARY ddraw.dll", "LIBRARY wc3en.dll")
    # The upstream constructor tests this pointer before its first assignment.
    dx = SRC / "Display_DX11.h"
    replace(dx, "UINT numConstantBuffers;", "UINT numConstantBuffers = 0;")
    replace(dx, "ID3D11Buffer** lpd3dConstantBuffers;", "ID3D11Buffer** lpd3dConstantBuffers = nullptr;")
    replace(SRC / "Mod_Display.cpp", "//Joysticks.Update();",
            "extern void InstallShipText();\n    InstallShipText();")
    mod = SRC / "Mod_Display.cpp"
    replace(mod, "static BYTE* LockSurface() {", """extern void UploadShipText(BYTE*, LONG);
static BYTE* shipUpload = nullptr;
static BYTE* LockSurface() {""")
    replace(mod, "return (BYTE*)pSurface;", "shipUpload = (BYTE*)pSurface;\n    return shipUpload;")
    replace(mod, "    fBuff += subY * fWidth;", "    shipUpload = pSurface;\n    fBuff += subY * fWidth;")
    code = mod.read_text(encoding="utf8")
    if code.count("surface_gui->Unlock();") != 2:
        raise ValueError("Unexpected GUI upload count")
    mod.write_text(code.replace("surface_gui->Unlock();",
        "UploadShipText(shipUpload, *p_wc3_main_surface_pitch);\n"
        "    shipUpload = nullptr;\n    surface_gui->Unlock();"), encoding="utf8")
    # GUI staging textures are created with both CPU access flags.
    replace(dx, "pD3DDevContext->Map(pTex_Staging, 0, D3D11_MAP_WRITE, 0, &mappedResource);",
            "pD3DDevContext->Map(pTex_Staging, 0, shipReadback ? D3D11_MAP_READ_WRITE : D3D11_MAP_WRITE, 0, &mappedResource);")
    replace(dx, "class DrawSurface : public BASE_DISPLAY_SURFACE {\npublic:",
            "class DrawSurface : public BASE_DISPLAY_SURFACE {\npublic:\n    bool shipReadback = false;")
    replace(dx, "return staging->Lock(lpSurface, p_lPitch);",
            "extern DrawSurface8_RT* surface_gui;\n        staging->shipReadback = (this == surface_gui);\n"
            "        return staging->Lock(lpSurface, p_lPitch);")
    display = SRC / "Display_DX11_Functions.cpp"
    present = "HRESULT hr = g_d3dSwapChain->Present(1, 0);"
    replace(display, present, "extern void PresentShipText(bool);\n"
            "    PresentShipText(present_type == PRESENT_TYPE::gui);\n    " + present)
    replace(display, "void Display_Dx_Destroy() {", "void Display_Dx_Destroy() {\n"
            "    extern void ResetShipText();\n    ResetShipText();")


if __name__ == "__main__":
    prepare()
