"""Validate the native loadout rows and build the high-resolution label table."""
import csv
import json
from pathlib import Path

from fontTools.ttLib import TTFont
from phase1 import load_modules, verify
from stage_ship import ROOT, GAME, font_path


def source():
    load_modules()
    import tre, rp, iffx, units
    data, records, *_ = tre.read_tre(GAME / "GAMEFLOW.TRE")
    start, flags = records[17]
    end = min(off for off, _ in records if off > start)
    if flags >> 30 != 3:
        raise ValueError("Unexpected loadout encoding")
    tree = iffx.parse(rp.refpack(data[start:end]))
    keys = {("Point", "HARDPOINT:"), ("Loaded", "LOADED:"), ("Decoys", "DECOYS:"),
            ("Empty", "NONE"), ("Locked", "LOCKED")}
    for path, node in units.walk(tree):
        if node.tag not in (b"MAIN", b"SUBS"):
            continue
        group = units.parent_chain(tree, path)[1]
        values = node.body.rstrip(b"\0").decode("ascii").split("\0")
        if node.tag == b"MAIN":
            keys.add(("Ship" if group == "WING" else "Item", values[0]))
        elif group == "ARMY":
            keys.update(zip(("Type", "Value"), values, strict=True))
    return keys


def loadout_header():
    directory = ROOT / "translations/zh-TW"
    with (directory / "loadout.tsv").open(encoding="utf-8-sig") as f:
        rows = list(csv.reader(f, delimiter="\t"))[1:]
    expected = source()
    if len(rows) != len(expected) or {(field, en) for field, en, zh in rows} != expected:
        raise ValueError("Check missing or duplicate loadout labels")
    with (directory / "glossary.tsv").open(encoding="utf-8-sig") as f:
        glossary = {en.upper(): zh for en, zh, _ in csv.reader(f, delimiter="\t")}
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    small = config["loadoutSmall"]
    verify(Path(small["font"]), small["sha256"])
    for face in (config, small):
        with TTFont(face["font"]) as font:
            cmap = font.getBestCmap()
            text = "0123456789/ " + "".join(zh for field, en, zh in rows)
            if face is config:
                text += "".join(en for field, en, _ in rows if field == "Ship")
            if missing := {c for c in text if ord(c) not in cmap}:
                raise ValueError(f"Missing loadout glyphs in {face['family']}: {missing}")
    entries = []
    for field, en, zh in rows:
        if not zh.strip() or (field == "Ship" and glossary.get(en) != zh):
            raise ValueError(f"Check translation for {en}")
        entries.append(f'    {{Field::{field}, {json.dumps(en)}, L{json.dumps(zh, ensure_ascii=False)}}},')
    print(f"Loadout: {len(rows)} localized entries, both fonts checked")
    return (f'constexpr wchar_t smallFont[] = L{json.dumps(str(font_path(small)))};\n'
            f'constexpr wchar_t smallFamily[] = L{json.dumps(small["family"])};\n'
            'constexpr Translation table[] = {\n' + '\n'.join(entries) + '\n};\n')
