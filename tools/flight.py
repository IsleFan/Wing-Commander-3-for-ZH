"""Bind local English flight resources to the translated records by P1 identifier."""
import csv
import json
import re
from pathlib import Path

from fontTools.ttLib import TTFont
from callsigns import callsigns, check_callsigns
from flight_extras import extra_sources
from briefing import nav_names, read_table
from phase1 import load_modules, verify
from stage_ship import ROOT, GAME

DIR = ROOT / "translations/zh-TW"
KINDS = {"prof", "asks", "misn", "obj32", "text40", "cock34", "dmg16", "plaque"}


def sources():
    path = ROOT / "build/p1/candidates.jsonl"
    verify(path, "2050bb711c8f9ac952e833da55e42752736164e476d7429f9683aa72227d5734")
    with path.open(encoding="utf8") as stream:
        for row in map(json.loads, stream):
            if row["kind"] in KINDS and not re.fullmatch(r"(misn|sc_)\w+", row["en"]):
                yield row["id"], (row["kind"], row["en"])
    # PLAQ in MISSIONS.TRE uses a separate fixed 51-byte record format.
    load_modules()
    import iffx, lzwx, tre, units
    data, records, *_ = tre.read_tre(GAME / "MISSIONS.TRE")
    start, flags = records[1]
    end = min(pos for pos, _ in records if pos > start)
    if flags >> 30 != 2:
        raise ValueError("Expected LZW plaque resource")
    tree = iffx.parse(lzwx.lzw(data[start:end]))
    body, = (n.body for p, n in units.walk(tree) if n.tag == b"TEXT"
             and units.parent_chain(tree, p)[0] == "PLAQ")
    if len(body) != 29*51:
        raise ValueError("Unexpected plaque table")
    for i in range(29):
        yield f"PLAQ/{i}", ("plaque", body[51*i+1:51*i+51].split(b"\0")[0].decode("ascii"))


def flight_header():
    records = dict(sources())
    records.update(extra_sources())
    missing = set(records.values())
    entries = {}
    def add(group, en, zh):
        key = (group, " ".join(en.lower().split()))
        if not key[1] or not zh.strip() or entries.setdefault(key, zh) != zh:
            raise ValueError(f"Conflicting or empty translation: {key}")
    def codes(s):
        return re.findall(r"%[-0-9]*l?[ds]", s)

    with (DIR / "flight.tsv").open(encoding="utf-8-sig") as f:
        reader = csv.reader(f, delimiter="\t")
        next(reader)
        for kind, source, zh in reader:
            original, en = records[source]
            if kind != original or (kind, en) not in missing or codes(en) != codes(zh):
                raise ValueError(f"Check flight record {source}")
            missing.remove((kind, en))
            check_callsigns(en, zh)
            # The game sends one segment at a time, optionally with a speaker.
            for line, caption in zip(en.split("\n"), zh.split("\\n"), strict=True):
                if kind in ("prof", "plaque"):
                    add("Radio", line, caption)
                elif kind in ("obj32", "text40", "misn"):
                    add("Nav", line, caption)
                    if kind != "text40":
                        add("Hud", line, caption)
                elif kind == "weapon":
                    add("Weapon", line, caption)
                else:
                    add("Hud", line, caption)
                    if kind == "asks":
                        add("Radio", line, caption)
    if missing:
        raise ValueError(f"Missing flight records: {missing}")
    for en, zh in callsigns().items():
        add("Name", en, zh)
    with (DIR / "flight_names.tsv").open(encoding="utf-8-sig") as f:
        reader = csv.reader(f, delimiter="\t")
        next(reader)
        for en, zh in reader:
            add("Name", en, zh)
    add("Radio", "Exit to Windows? [Y/N]", "離開遊戲？ [Y/N]")
    add("Nav", "Nav Area:%s", "導航區域：%s")
    for en, zh in nav_names().items():
        add("Nav", en, zh)
    for en, zh in read_table("launch.tsv").items():
        add("Hud", en, zh)
    add("Hud", "Frequency:", "頻道：")
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    for face in (config, config["loadoutSmall"]):
        with TTFont(face["font"]) as font:
            cmap = font.getBestCmap()
            missing = {c for (group, _), text in entries.items()
                       if group != "Radio" or face is config for c in text if ord(c) not in cmap}
            if missing:
                raise ValueError(f"Missing flight glyphs in {face['family']}: {missing}")
    table = ["constexpr Entry entries[] = {"]
    for (group, en), zh in sorted(entries.items()):
        table.append(f'    {{Group::{group}, {json.dumps(en)}, L{json.dumps(zh, ensure_ascii=False)}}},')
    print(f"Flight: {len(set(records.values()))} translations, {len(entries)} display keys")
    return "\n".join(table) + "\n};\n"


if __name__ == "__main__":
    flight_header()
