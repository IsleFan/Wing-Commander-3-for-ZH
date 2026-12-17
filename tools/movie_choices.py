"""Join the four WC3 decision packs to the zh-TW choices by slot and side."""
import csv
import json
import struct

from fontTools.ttLib import TTFont
from callsigns import check_callsigns
from phase1 import load_modules
from stage_ship import ROOT, GAME


def source_pairs(game):
    load_modules()
    import tre, rp
    pairs = {}
    for cd in range(1, 5):
        data, records, *_ = tre.read_tre(game / f"CD{cd}MISS.TRE")
        start, size = records[0]
        pack = data[start:start + size]
        if struct.unpack_from("<I", pack)[0] != len(pack):
            raise ValueError(f"Unexpected CD{cd} decisions")
        offsets = [n for n, in struct.iter_unpack("<I", pack[4:pack.index(b"PAKT")])]
        for slot, (a, b) in enumerate(zip(offsets, offsets[1:] + [size])):
            body = pack[a & 0x3fffffff:b & 0x3fffffff]
            if not body:
                continue
            if a >> 30 == 1:
                body = rp.refpack(body[4:])
            sides = []
            for kind in (b"TRUE", b"FALS"):
                pos = body.index(b"ENG_", body.index(kind)) + 4
                length, = struct.unpack_from(">I", body, pos)
                value = body[pos+4:pos+4+length].rstrip(b"\0").decode("ascii")
                if not value or len(value) > 128:
                    raise ValueError((cd, slot, kind))
                sides.append(value)
            if slot in pairs:
                raise ValueError(f"Duplicate slot {slot}")
            pairs[slot] = sides
    if set(pairs) != set(range(40)):
        raise ValueError("Unexpected WC3 choice slots")
    return pairs


def choices():
    pairs = source_pairs(GAME)
    with (ROOT / "translations/zh-TW/choices.tsv").open(encoding="utf-8-sig") as f:
        reader = csv.reader(f, delimiter="\t")
        next(reader)
        rows = list(reader)
    if [int(r[0]) for r in rows] != sorted(pairs):
        raise ValueError("Missing, duplicated or out-of-order decision")
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    with TTFont(config["font"]) as font:
        cmap = font.getBestCmap()
    lookup = {}
    for slot, first, second in rows:
        for en, zh in zip(pairs[int(slot)], (first, second), strict=True):
            check_callsigns(en, zh)
            if not zh.strip() or any(ord(c) not in cmap for c in zh):
                raise ValueError(f"Missing choice glyph: {zh}")
            if lookup.setdefault(en, zh) != zh:
                raise ValueError(f"Inconsistent translation: {en}")
    print(f"{len(rows)} pairs, {len(lookup)} distinct options")
    return lookup


def choice_header():
    entries = ",\n".join(f"    {{{json.dumps(en)}, L{json.dumps(zh, ensure_ascii=False)}}}"
                         for en, zh in choices().items())
    return "constexpr ShipRow movieChoices[] = {\n" + entries + "\n};\n"


if __name__ == "__main__":
    choices()
