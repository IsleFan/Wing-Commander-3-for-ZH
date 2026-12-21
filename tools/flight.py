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

# Start times (ms) from the English SOND tracks, grouped by disc.
# Some mission profiles use slightly different scripts for the same movie.
RADIO_TIMINGS = {
    "sc_74":  (2, [(7, 0)], (0, 4620)),
    "sc_74a": (2, [(7, 1), (8, 1)], (0, 4300)),
    "sc_78":  (2, [(8, 0)], (0, 6350, 8750, 14200, 17200)),
    "sc_79":  (2, [(9, 2)], (0, 2270, 5490, 7760, 10600, 14500, 17100, 21200)),
    "sc_79c": (2, [(9, 0)], (0, 3410, 6880, 8450, 11500)),
    "sc_79d": (2, [(9, 1)], (0, 2850, 4760)),
    "sc_86a": (2, [(10, 1), (11, 1)], (0, 4200)),
    # Rollins laughs before addressing Blair, then hands off to Taggart.
    "sc_141": (3, [(11, 0)], (5150, 6890, 9540, 17470, 20540, 22400, 25600)),
}

# Explicit end times allow silent gaps and playback beyond the native queue.
RADIO_ENDS = {
    "sc_141": (6580, 9280, 13480, 20050, 22400, 24950, 26950),
}


def radio_table(records, entries):
    table = ["struct RadioCue { const char* clip; int ms; const char* en; const wchar_t* zh; int until; bool first; };",
             "constexpr RadioCue radioCues[] = {"]
    for clip, (disc, profiles, times) in RADIO_TIMINGS.items():
        ends = RADIO_ENDS.get(clip, (0,) * len(times))
        if times[0] < 0 or sorted(set(times)) != list(times):
            raise ValueError(f"Invalid radio cue times for {clip}")
        if clip in RADIO_ENDS and (any(b <= a for a, b in zip(times, ends, strict=True))
                                  or any(b > a for b, a in zip(ends, times[1:]))):
            raise ValueError(f"Invalid radio cue ends for {clip}")
        for profile, index in profiles:
            kind, text = records[f"CD{disc}MISS/{profile}/0/1/5/{index}"]
            if kind != "prof":
                raise ValueError(f"Unexpected radio profile for {clip}")
            for ms, end, line in zip(times, ends, text.split("\n"), strict=True):
                key = " ".join(line.lower().split())
                caption = entries["Radio", key]
                table.append(f'    {{"{clip}", {ms}, {json.dumps(key)}, '
                             f'L{json.dumps(caption, ensure_ascii=False)}, {end}, {json.dumps(ms == times[0])}}},')
    return "\n".join(table) + "\n};\n"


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
    # Check the complete set of shared 'reds' pilot profiles. Mitchell is
    # also Vaquero's first name, so keep this mapping local to flight names.
    from flight_extras import read_blocks
    for i, block in read_blocks("MISSIONS", "75d7208173c1f655da7fff16943da6c3efcb88c92b2063fdccc6300be95384a5", range(67, 78)):
        radio = block.index(b"RADIINFO")
        name = block[radio+29:radio+44].split(b"\0")[0].decode("ascii")
        if block[radio+52:radio+57] != b"reds\0" or not re.fullmatch(
                r"「[^「」]+」", entries.get(("Name", name.lower()), "")):
            raise ValueError(f"Missing flight callsign in MISSIONS #{i}: {name}")
    for prompt in ("Exit to Windows? [Y/N]", "EXIT GAME [Y/N]?"):
        add("Radio", prompt, "離開遊戲？ [Y/N]")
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
    return "\n".join(table) + "\n};\n" + radio_table(records, entries)


if __name__ == "__main__":
    flight_header()
