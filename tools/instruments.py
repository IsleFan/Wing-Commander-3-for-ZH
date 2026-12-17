"""Generate exact 8-bit instrument signatures from the local SVGA cockpit art."""
import json
import struct
import sys
from pathlib import Path

from fontTools.ttLib import TTFont
from briefing import DIR, MISSIONS, read_table
from flight_extras import DISCS, read_blocks
from phase1 import PACK, load_modules
from stage_ship import ROOT


def cockpit_shapes(raw):
    pos = 0
    while pos < len(raw):
        index, size = struct.unpack_from("<II", raw, pos)
        pos += 8
        shape = raw[pos:pos+size]
        if len(shape) != size or not shape.startswith(b"1.11"):
            raise ValueError(f"Unexpected cockpit shape {index}")
        yield index, shape
        pos += size


def frames(shape):
    import vfx
    for offset, _ in vfx.parse_hdr(shape)[1]:
        xmin, ymin, xmax, ymax = struct.unpack_from("<4i", shape, offset+8)
        if not (0 <= xmax-xmin < 640 and 0 <= ymax-ymin < 480):
            raise ValueError("Unexpected instrument dimensions")
        yield vfx.decode_shape(shape, offset)[:5]


def instruments(block):
    import iffx, units
    tree = iffx.parse(block)
    nodes = dict(units.walk(tree))
    shapes = dict(cockpit_shapes(nodes[0,0].body))
    bx, by, _, _, panel = next(frames(shapes[0]))

    def crop(x, y, width, height):
        if x < bx or y < by:
            raise ValueError("Instrument outside cockpit")
        return bytes(c for row in panel[y-by:y-by+height] for c in row[x-bx:x-bx+width])

    # INST uses 42-byte records. The two SVGA views use different positions.
    for view in (0, 4):
        inst = nodes[0,3,view,8]
        if inst.tag != b"INST":
            raise ValueError("Missing SVGA instrument positions")
        for kind, _, x, y, index in struct.iter_unpack("<BBii28xi", inst.body):
            if kind not in (13, 14):
                continue
            if index != kind+8:
                raise ValueError("Unexpected instrument sprite")
            for state, (dx, dy, w, h, img) in enumerate(frames(shapes[index])):
                if dx or dy or state > 2:
                    raise ValueError("Unexpected indicator state")
                key = "LOCK" if kind == 14 else "JUMP" if state == 2 else "AUTO"
                # The square status lamp occupies the first part of the sprite.
                skip = 10 if min(w,h) == 10 else 13 if w == 53 else 11
                yield key, x, y, w, h, skip, bool(state), bytes(c for row in img for c in row)

    # Hellcat F/W letters are part of the front panel, outside the bar graphs.
    if nodes[0,1].body == b"meddeath.iff\0":
        for key, x in (("F", 218), ("W", 400)):
            yield key, x, 308, 22, 14, 0, True, crop(x,308,22,14)


def instrument_header():
    load_modules()
    sys.path.insert(0, str(PACK) + "/Dla_tlumaczy/narzedzia")
    try:
        import vfx
        if not Path(vfx.__file__).is_relative_to(PACK):
            raise ValueError("Unexpected shape decoder")
    finally:
        sys.path.pop(0)
    words = read_table("instruments.tsv")
    if set(words) != {"AUTO","LOCK","JUMP","F","W"} or any(len(v)!=2 for v in words.values()):
        raise ValueError("Each indicator has room for two characters")
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    for face in (config, config["loadoutSmall"]):
        with TTFont(face["font"]) as font:
            cmap = font.getBestCmap()
            if any(ord(c) not in cmap for value in words.values() for c in value):
                raise ValueError("Missing cockpit glyphs")

    images, rows = {}, {}
    for pack, digest, indices in [("MISSIONS", MISSIONS, [5,7,10,11,13,15]),
                                  ("CD4MISS", DISCS["CD4MISS"][1], [1])]:
        for i, block in read_blocks(pack, digest, indices):
            for key,x,y,w,h,skip,active,data in instruments(block):
                if len(data)!=w*h or x<0 or y<0 or x+w>640 or y+h>480:
                    raise ValueError(f"Invalid {pack} cockpit {i}")
                idx = images.setdefault(data, len(images))
                item = (key,skip,active)
                if rows.setdefault((x,y,w,h,idx),item) != item:
                    raise ValueError(f"Ambiguous {key} sprite")
    out = []
    for data, idx in images.items():
        out.append(f"constexpr BYTE sample{idx}[] = {{" + ",".join(map(str,data)) + "};")
    out.append("constexpr Indicator patterns[] = {")
    for (x,y,w,h,idx),(key,skip,active) in rows.items():
        color = {"AUTO": 0xACFF74, "LOCK": 0xFF6255, "JUMP": 0xFFDB68,
                 "F": 0xFF9166, "W": 0xFF9166}[key]
        if not active:
            color = 0x55734F if key=="AUTO" else 0x884B49
        out.append(f'    {{{x},{y},{w},{h},{skip},0x{color:06X},L"{words[key]}",sample{idx}}},')
    out.append("};")
    print(f"Instruments: {len(images)} images, {len(rows)} signatures")
    return "\n".join(out)+"\n"


if __name__ == "__main__":
    instrument_header()
