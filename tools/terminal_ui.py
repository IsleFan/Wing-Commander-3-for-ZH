"""Build terminal label masks from the user's unmodified WC3W resources."""
from collections import Counter, defaultdict
import csv
import json
from pathlib import Path
import struct
import sys

from fontTools.ttLib import TTFont
from phase1 import PACK, load_modules, verify
from stage_ship import ROOT, GAME


def resources():
    load_modules()
    import tre, rp, lzwx
    sys.path.insert(0, str(PACK) + "/Dla_tlumaczy/narzedzia")
    try:
        import vfx
        if not Path(vfx.__file__).is_relative_to(PACK):
            raise ValueError("Unexpected shape decoder")
    finally:
        sys.path.pop(0)

    def entry(name, idx, digest):
        path = GAME / name
        verify(path, digest)
        data, records, *_ = tre.read_tre(path)
        off, info = records[idx]
        mode, length = divmod(info, 1 << 30)
        end = min(n for n, _ in records if n > off)
        raw = {0: bytes, 3: rp.refpack}[mode](data[off:end])
        if len(raw) != length:
            raise ValueError(name)
        return raw

    pack = entry("GAMEFLOW.TRE", 6, "9545856e39e4ed2fcee54f003af97ce14473bb56d6345e534eac31cf927574cd")
    digest = "75d7208173c1f655da7fff16943da6c3efcb88c92b2063fdccc6300be95384a5"
    flight = {"flight": entry("MISSIONS.TRE", 111, digest),
              "held": entry("MISSIONS.TRE", 110, digest)}
    offsets = [n[0] for n in struct.iter_unpack("<I", pack[4:int.from_bytes(pack[4:8], "little")])]

    def frames(key):
        if key in flight:
            raw = flight[key]
        else:
            flag, off = divmod(offsets[int(key)], 1 << 24)
            end = min(n & 0xffffff for n in offsets if (n & 0xffffff) > off)
            raw = pack[off:end]
            if flag == 0x20:
                raw = lzwx.lzw(raw[4:])[:int.from_bytes(raw[:4], "little")]
        if raw[:4] != b"1.11":
            raise ValueError(key)
        return [vfx.decode_shape(raw, i)[:5] for i, _ in vfx.parse_hdr(raw)[1]]
    return frames


# Coordinates in each source panel, independent of monitor size or aspect ratio.
# x is the left edge of a label, y is its vertical centre.
HEAD, BODY, TITLE = 0x82CE62, 0xD1EABD, 0xCED9ED
SETTINGS = [
    (60, 76, HEAD), (92, 92, BODY), (92, 111, BODY),
    (252, 92, BODY), (252, 114, BODY),
    (60, 168, HEAD), (70, 187, HEAD), (90, 205, BODY), (90, 222, BODY),
    (70, 245, HEAD), (90, 262, BODY), (90, 279, BODY),
    (228, 174, HEAD), (248, 199, BODY), (248, 216, BODY), (248, 233, BODY),
    (227, 255, HEAD), (247, 272, BODY), (247, 289, BODY), (247, 306, BODY),
    (406, 164, HEAD), (406, 180, HEAD),
    (426, 198, BODY), (426, 216, BODY), (426, 233, BODY),
]
# Each group starts with a heading followed by its checkbox rows.
FLIGHT = [
    (90, 110, 104, [121, 136, 151, 166, 181]),
    (90, 110, 205, [222, 237, 252]), (90, 110, 275, [292, 307]),
    (241, 261, 104, [121, 136, 151, 166]),
    (241, 261, 188, [203, 218, 233, 248]), (241, 261, 269, [285, 300, 315]),
    (432, 452, 104, [121, 136, 151, 166, 181]),
    (432, 452, 209, [225, 240, 255, 270, 285, 300]),
]
FLIGHT_BUTTONS = [(135, 219), (241, 319), (341, 393), (411, 517)]


def held_buttons(sprites, released, points, labels, tests):
    """Record only the changed ink of the four Alt+O button sprites."""
    ink = {(x, y) for x, y, _, _ in points}
    alternate = {}
    # The first sprite is the checkbox. The remaining four include a 2px rim.
    for n, ((left, right), (_, _, w, h, img)) in enumerate(zip(FLIGHT_BUTTONS, sprites[1:], strict=True)):
        label = len(labels) - len(FLIGHT_BUTTONS) + n
        if (w, h) != (right-left+4, 17) or labels[label][0][0] != left:
            raise ValueError("Unexpected Alt+O button layout")
        scene = [list(row) for row in released]
        for j, row in enumerate(img):
            for i, color in enumerate(row):
                x, y = left-2+i, 358+j
                if color == released[y][x]:
                    continue
                if (x, y) not in ink or (released[y][x], color) != (50, 60):
                    raise ValueError("Unexpected Alt+O pressed ink")
                scene[y][x] = color
                alternate[x, y] = (color, label)
        (tests / f"flight-held-{n}.raw").write_bytes(bytes(c for row in scene for c in row))
    return alternate


def panel(key, img, frame):
    """Return text boxes and only the pixels occupied by original lettering."""
    h, w = len(img), len(img[0])
    points, boxes = [], []

    def erase(left, top, right, bottom, colors, background):
        for y in range(top, bottom):
            for x in range(left, right):
                c = img[y][x]
                if c in colors:
                    points.append((x, y, c, background(x, y)))

    def label(x, y, size, color, width=0):
        # Positive width centres the text, zero requests left alignment.
        boxes.append((x, y, size, color, width))

    if key == "flight":
        for x, item, title, rows in FLIGHT:
            label(x, title, 13, HEAD)
            for y in rows:
                label(item, y, 12, BODY)
            right = {90: 238, 241: 428, 432: 575}[x]
            grid = lambda x, y: img[326 + (y - 326) % 12][x]
            erase(x, title-7, right, title+8, {52}, grid)
            erase(item-1, title+8, right, rows[-1]+10, {60}, grid)
        for left, right in FLIGHT_BUTTONS:
            erase(left, 360, right, 373, {50, 51, 57}, lambda x, y: 54)
            label(left, 366, 12, 0xF0FFDB, right-left)
        return boxes, points, [0, 49, 50, 54]

    if key in ("117", "126", "132", "133"):
        # Infer the grid from unobstructed scanlines. Preserve both weights.
        if key == "126":
            for x, y, color in SETTINGS:
                label(x, y, 14, color)
            area, ink = (55, 68, 535, 319), {5, 32}
        elif key == "133":
            label(100, 94, 23, TITLE, 400)
            area, ink = (120, 60, 490, 130), {67}
        else:
            label(116, 40, 22, TITLE, 368)
            label(116, 68, 17, 0xAABACE, 368)
            area, ink = (132, 28, 471, 78), {75, 94}
        # Grid index 136 takes precedence over 9 at intersections.
        plain_y = 137 if key == "126" else 139 if key == "133" else 22
        def grid(x, y):
            horizontal = Counter(img[y][495:545]).most_common(1)[0][0]
            return max(horizontal, img[plain_y][x])
        erase(*area, ink, grid)
        return boxes, points, [0, 9, 136]

    # Pressed and released buttons have independent dimensions and palettes.
    fill = Counter(c for row in img[3:-3] for c in row[3:-3]).most_common(1)[0][0]
    erase(2, 2, w-2, h-2, set(range(256)) - {fill}, lambda x, y: fill)
    label(3, h//2, 18 if key == "130" else 19, 0xFFFFFF if frame else 0xF1F7ED, w-6)
    return boxes, points, [fill]


def anchors(img, points):
    # Pick distinctive runs near opposite ends, so the cursor can cover one.
    candidates = []
    for x, y, c, _ in points:
        row = img[y][x:x+8]
        if len(row) == 8 and None not in row and row[1] != c:
            candidates.append((x, y, bytes(row)))
    freq = Counter(a[2] for a in candidates)
    candidates.sort()
    third = len(candidates)//3
    if not third:
        raise ValueError("Insufficient distinctive runs")
    for i in range(3):
        group = candidates[i*third:(i+1)*third]
        target = candidates[(len(candidates)-1)*i//2][0]
        yield min(group, key=lambda a: (abs(a[0]-target)//10, freq[a[2]], -len(set(a[2]))))


def layouts(frames):
    by_key = defaultdict(list)
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    with TTFont(config["font"]) as font:
        cmap = font.getBestCmap()
    with (ROOT / "translations/zh-TW/terminal.tsv").open(encoding="utf-8-sig") as f:
        rows = csv.reader(f, delimiter="\t")
        next(rows)
        for key, en, zh in rows:
            if not zh.strip() or any(ord(c) not in cmap for c in zh):
                raise ValueError(f"Missing label or glyph for {en}")
            by_key[key].append(zh)
    for key, texts in by_key.items():
        sprites = frames(key)
        ox, oy, width, height, released = sprites[0]
        for frame, (left, top, w, h, img) in enumerate(sprites):
            boxes, points, bg = panel(key, img, frame)
            labels = list(zip(boxes, texts, strict=True))
            # Use stable headings and rows, never the changing button captions.
            probes = list(anchors(img, [p for p in points if p[1] < 358] if key == "flight" else points))
            opaque = len(points)
            if frame:
                # Transparent runs in a pressed sprite reveal the bevel and
                # lettering of the released button. Some sprites are inset.
                dx, dy = left - ox, top - oy
                if dx < 0 or dy < 0 or dx+w > width or dy+h > height or len(bg) != 1:
                    raise ValueError(f"Unexpected pressed button geometry: {key}")
                for y, row in enumerate(img):
                    for x, c in enumerate(row):
                        if c is not None:
                            continue
                        value = released[y+dy][x+dx]
                        row[x] = value
                        if (2 <= x+dx < width-2 and 2 <= y+dy < height-2
                                and value is not None and value != bg[0]):
                            points.append((x, y, value, bg[0]))
            yield f"{key}_{frame}", img, labels, points, bg, probes, opaque


def build_ui(out):
    # Keep all masks and test fixtures local, derived from the installed game.
    stamps, probes = [], []
    tests = out.parent / "ui-tests"
    tests.mkdir(exist_ok=True)
    with (out / "TerminalTable.h").open("w", encoding="utf8") as f:
        frames = resources()
        for i, (name, img, labels, points, bg, runs, opaque) in enumerate(layouts(frames)):
            w, h = len(img[0]), len(img)
            if not points or not all(p[3] in bg for p in points):
                raise ValueError(f"Unexpected pixel data in {name}")
            (tests / f"{name}.raw").write_bytes(bytes(c or 0 for r in img for c in r))
            held = held_buttons(frames("held"), img, points, labels, tests) if name == "flight_0" else {}
            print(f"constexpr UiPixel ink{i}[] = {{", file=f)
            for x, y, before, after in points:
                extra = ",%d,%d" % held[x, y] if (x, y) in held else ""
                print(f"{{{x},{y},{before},{after}{extra}}},", file=f)
            print(f"}};\nconstexpr UiLabel labels{i}[] = {{", file=f)
            for (x, y, size, rgb, width), text in labels:
                print(f'{{{x},{y},{size},0x{rgb:06x},{width},L{json.dumps(text,ensure_ascii=False)}}},', file=f)
            print("};", file=f)
            for x, y, data in runs:
                probes.append(f"{{{i},{x},{y},0x{data[::-1].hex()}ULL}}")
            stamps.append(f'{{"{name}",{w},{h},ink{i},{len(points)},{opaque},labels{i},{len(labels)},'
                          + "{" + ",".join(map(str, bg)) + "}," + str(len(bg)) + "}")
        print("constexpr UiStamp stamps[] = {\n" + ",\n".join(stamps) + "\n};", file=f)
        print("constexpr UiAnchor anchors[] = {\n" + ",\n".join(probes) + "\n};", file=f)
    print(f"UI: {len(stamps)} shapes including pressed states")


if __name__ == "__main__":
    build_ui(ROOT / "build/p3/src")
