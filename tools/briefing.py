"""P7: read the simulator, briefing and navigation records from the local game."""
import csv
import json
import re
import struct

from fontTools.ttLib import TTFont
from callsigns import callsigns, check_callsigns
from flight_extras import DISCS, read_blocks
from phase1 import load_modules
from stage_ship import ROOT, GAME, check_game

DIR = ROOT / "translations/zh-TW"
GAMEFLOW = "9545856e39e4ed2fcee54f003af97ce14473bb56d6345e534eac31cf927574cd"
MISSIONS = "75d7208173c1f655da7fff16943da6c3efcb88c92b2063fdccc6300be95384a5"


def read_table(name):
    rows = {}
    with (DIR / name).open(encoding="utf-8-sig") as file:
        reader = csv.reader(file, delimiter="\t")
        next(reader)
        for key, zh in reader:
            if not key or key in rows or not zh.strip() or re.findall("%.", key) != re.findall("%.", zh):
                raise ValueError(f"Check {name} row {key}")
            rows[key] = zh
    return rows


def chunks(block):
    import iffx, units
    return {n.tag: n.body for p, n in units.walk(iffx.parse(block))
            if len(p) == 2 and n.tag != b"FORM"}


def terminal_extras(exe):
    import iffx, units
    _, block = next(read_blocks("GAMEFLOW", GAMEFLOW, [17]))
    tree = iffx.parse(block)
    specs = {s.decode("ascii") for p, n in units.walk(tree)
             if n.tag == b"SUBS" and units.parent_chain(tree, p)[1] == "WING"
             for s in n.body.rstrip(b"\0").split(b"\0")}
    with (DIR / "terminal_extra.tsv").open(encoding="utf-8-sig") as file:
        reader = csv.reader(file, delimiter="\t")
        next(reader)
        seen = set()
        for role, key, zh in reader:
            if key in seen or key.count("%d") != zh.count("%d"):
                raise ValueError(f"Duplicate or incorrect template: {key}")
            seen.add(key)
            if role == "Spec":
                specs.remove(key)
            elif role not in ("Save", "Slot") or key.encode("ascii")+b"\0" not in exe:
                raise ValueError(f"Unknown save label: {key}")
            yield role, key, zh
    if specs:
        raise ValueError(f"Missing fighter specifications: {specs}")
    for key, zh in read_table("launch.tsv").items():
        if key.encode("ascii")+b"\0" not in exe:
            raise ValueError(f"Unknown launch label: {key}")
        yield "Launch", key, zh


def jump_header():
    """Translate the original null-terminated branch subtitle only at the VLC boundary."""
    load_modules()
    _, block = next(read_blocks("GAMEFLOW", GAMEFLOW, [7]))
    labels = chunks(block)
    rows = read_table("jump.tsv")
    if set(rows) != {tag.decode() for tag in labels}:
        raise ValueError("Check jump captions against GAMEFLOW/7")
    out = ["#pragma once", "#include <cstring>", "namespace wc {",
           "inline const char* jumpCaption(const char* text) {",
           "    static constexpr struct { const char *en, *zh; } captions[] = {"]
    for tag, value in labels.items():
        key = value.rstrip(b"\0").decode("ascii")
        zh = rows[tag.decode()]
        out.append(f'        {{{json.dumps(key)}, u8{json.dumps(zh,ensure_ascii=False)}}},')
    out += ["    };", "    for (const auto& row : captions)",
            "        if (std::strcmp(text,row.en)==0) return row.zh;",
            "    return text;", "}", "}"]
    print(f"Movie branch captions: {len(rows)} strings")
    return "\n".join(out)+"\n"


def nav_names():
    load_modules()
    words = {k.lower(): v for k, v in read_table("navigation.tsv").items()}
    records = {}
    used = set()
    def add(name):
        if name in ("", ".", "1."):
            return
        key = name.lower().lstrip(".").replace("_", " ")
        base, _, digits = key.rpartition(" ")
        if not digits.isdecimal() or not base:
            base, digits = key, ""
        used.add(base)
        zh = words[base] + (" " + digits if digits else "")
        records[name.lower()] = records[key] = zh

    # AREA includes a one-byte region type, a 32-byte label and type-specific coordinates.
    sizes = {b"S": 49, b"C": 53, b"B": 65}
    for pack, digest, indices in [
            ("MISSIONS", MISSIONS, [138, *range(140, 196), *range(197, 207)]),
            ("CD4MISS", DISCS["CD4MISS"][1], range(28, 46))]:
        for i, block in read_blocks(pack, digest, indices):
            data = chunks(block)
            add(data[b"NAME"].split(b"\0")[0].decode("ascii"))
            area = data[b"AREA"]
            while area:
                size = sizes[area[:1]]
                if len(area) < size:
                    raise ValueError(f"Truncated AREA in {pack}/{i}")
                add(area[1:33].split(b"\0")[0].decode("ascii"))
                area = area[size:]
    if words.keys() - used:
        raise ValueError(f"Unused navigation terms: {words.keys() - used}")
    print(f"Navigation: {len(records)} names including aliases")
    return records


def briefing_header():
    check_game(GAME)
    exe = (GAME / "WC3W.EXE").read_bytes()
    load_modules()
    source = {i: chunks(block) for i, block in read_blocks("GAMEFLOW", GAMEFLOW, [11, 14])}
    rows = read_table("briefing.tsv")
    entries = {}
    def add(group, en, zh):
        key = (group, en)
        if not zh.strip() or entries.setdefault(key, zh) != zh:
            raise ValueError(f"Conflicting briefing text: {key}")
        check_callsigns(en, zh)

    briefings = source[11]
    for tag, body in briefings.items():
        count, = struct.unpack_from("<I", body)
        lines = body[4:].split(b"\0")
        if len(lines) != count+1 or lines.pop():
            raise ValueError(f"Invalid briefing {tag}")
        for en, zh in zip(lines, rows.pop(tag.decode()).split("\\n"), strict=True):
            add("Body", en.decode("ascii"), zh)

    for tag, size, template in [(b"DEF_", 10, "Training Mission %s"), (b"BLK_", 54, "Mission %s")]:
        fmt = rows.pop(template)
        # BLK_ declares capacity (100), not the number of populated 25-byte records.
        body = source[14][tag]
        if len(body) != 4 + 25*size:
            raise ValueError(f"Unexpected simulator list {tag}")
        for label, index in struct.iter_unpack("<21sI", body[4:]):
            name = label.split(b"\0")[0].decode("ascii")
            code = name.removeprefix(template[:-2])
            if not re.fullmatch(r"[A-Z]?\d+\*?", code):
                raise ValueError(name)
            if tag == b"DEF_" and f"{index:04}".encode() not in briefings:
                raise ValueError(f"Missing briefing for {name}")
            add("Title", name, fmt % code)

    for key, text in rows.items():
        group = "Notice" if key.startswith("Loudspeaker:") else "Board"
        if "\\n" in key:
            group = "EmptyList" if key.startswith("NO MISSIONS") else "EmptyBrief"
        for en, zh in zip(key.split("\\n"), text.split("\\n"), strict=True):
            if en.encode("ascii")+b"\0" not in exe:
                raise ValueError(f"Unknown WC3W label: {en}")
            add(group, en, zh)
    suffix = entries.pop(("Board", "(DECEASED)"))
    for role, key, zh in terminal_extras(exe):
        add(role, key, zh)
    for en, zh in callsigns().items():
        if en.encode()+b"\0" in exe:
            add("Pilot", en, zh)
            add("Pilot", en+" (DECEASED)", zh+suffix)
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    for face in (config, config["loadoutSmall"]):
        with TTFont(face["font"]) as font:
            cmap = font.getBestCmap()
            missing = {c for zh in entries.values() for c in zh if ord(c) not in cmap}
            if missing:
                raise ValueError(f"Missing briefing glyphs: {missing}")
    print(f"Briefing: {len(briefings)} lessons, {len(entries)} display keys")
    lines = ["constexpr Entry entries[] = {"]
    for (group, en), zh in entries.items():
        lines.append(f'    {{Role::{group}, {json.dumps(en)}, L{json.dumps(zh, ensure_ascii=False)}}},')
    return "\n".join(lines) + "\n};\n"


if __name__ == "__main__":
    briefing_header()
    nav_names()
