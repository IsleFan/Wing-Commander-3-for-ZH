"""Read-only WC3 resource audit. Run with python -I tools/phase1.py <Kilrathi_Saga>."""
import argparse
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import struct
import subprocess
import sys
from tempfile import TemporaryDirectory
from zipfile import ZipFile
import zlib


ROOT = Path(__file__).resolve().parents[1]
REF = ROOT / "references"
PACK = REF / "polish/Spolszczenie_WC3_Kilrathi_Saga.zip"
WC1 = REF / "wc1_CHT"
BUILD = ROOT / "build/p1"
ARCHIVES = ("GAMEFLOW", "MISSIONS")


def check(condition, description):
    if not condition:
        raise ValueError(description)


def verify(path, digest, *, text=False):
    data = path.read_bytes()
    if text:
        data = data.replace(b"\r\n", b"\n")  # Git core.autocrlf
    check(sha256(data).hexdigest() == digest, f"Unexpected reference: {path}")


def load_modules():
    # Read the reviewed parsers directly from the author's ZIP. Do not run the installer.
    verify(PACK, "419425ad0754dd3792ee8580354dabeb465258990145b457e24ee80fcd713adf")
    old_path = sys.path.copy()
    try:
        sys.path.insert(0, str(PACK) + "/Dla_tlumaczy/narzedzia")
        import tre, rp, lzwx, lzwenc, iffx, units, fonts
        for module in (tre, rp, lzwx, lzwenc, iffx, units, fonts):
            check(Path(module.__file__).is_relative_to(PACK), f"Unexpected module: {module}")
    finally:
        sys.path[:] = old_path


def check_manifest(game):
    with ZipFile(PACK) as archive:
        lines = archive.read("manifest.txt").decode("utf-8-sig").splitlines()
    counts = Counter()
    for line in lines:
        name, mode, size, crc, *_ = line.split("|")
        path = game / name
        if mode == "new":
            check(not path.exists(), f"Local override present: {name}")
        else:
            check(mode == "delta" and path.stat().st_size == int(size), name)
            check(zlib.crc32(path.read_bytes()) == int(crc, 16), f"CRC mismatch: {name}")
        counts[mode] += 1
    return counts


def read_entries(path):
    import tre, lzwx, lzwenc, rp
    data, records, _, (_, _, index, start) = tre.read_tre(path)
    order = sorted(range(len(records)), key=lambda i: records[i][0])
    offsets = [records[i][0] for i in order] + [len(data)]
    check(offsets[0] == start and index + 8 * len(order) == start, path)
    decoded = {}
    flags = Counter()
    for i, begin, end in zip(order, offsets[:-1], offsets[1:], strict=True):
        packed = data[begin:end]
        mode, size = divmod(records[i][1], 1 << 30)
        kind, unpack = {0: ("raw", bytes), 2: ("lzw", lzwx.lzw), 3: ("refpack", rp.refpack)}[mode]
        block = unpack(packed)
        check(len(block) == size, f"{path.name} #{i} decoded length")
        if mode == 2:
            check(lzwx.lzw(lzwenc.lzw_encode(block)) == block, f"LZW #{i}")
        decoded[i] = block
        flags[kind] += 1
    return decoded, flags


def repack(path, changes):
    """Preserve untouched compressed bytes. Store the test replacement uncompressed."""
    import tre
    data, records, _, (_, _, index, start) = tre.read_tre(path)
    result = bytearray(data[:start])
    order = sorted(range(len(records)), key=lambda i: records[i][0])
    ends = [records[i][0] for i in order[1:]] + [len(data)]
    for i, end in zip(order, ends, strict=True):
        begin, field = records[i]
        blob = changes.get(i, data[begin:end])
        if i in changes:
            field = len(blob)
        struct.pack_into("<II", result, index + i * 8, len(result), field)
        result.extend(blob)
    return bytes(result)


def inspect_iff(block, source, entry, rows):
    import iffx, units
    tree = iffx.parse(block)
    check(iffx.ser(tree) == block, f"IFF roundtrip: {source} #{entry}")
    # Follow the selectors in collect.py and loose.py; fail loudly on malformed records.
    for path, node in units.walk(tree):
        chain = units.parent_chain(tree, path)
        if node.tag == b"ENG_" and chain[-1:] != ["TITL"]:
            continue
        if source == "GAMEFLOW":
            if chain[:1] == ["LOOK"] and entry != 7:
                continue
            if chain[:1] == ["BRF_"] and entry != 11:
                continue
        parsed = units.parse_unit(chain, node)
        if not parsed:
            continue
        kind, records, prefix = parsed
        check(units.build_body(kind, records, prefix) == node.body,
              f"Record roundtrip: {source} #{entry} {path}")
        # The verified stock profile contains adjacent EN, FR and DE MSGS chunks.
        if source == "DATA/PROFILE/THRAKATC.IFF" and path in ((0, 1, 5), (0, 1, 6)):
            check(kind == "prof" and len(records) == 10, "Changed language layout")
            continue
        for number, record in enumerate(records):
            key = "/".join(map(str, [source, entry, *path, number]))
            rows.append(dict(id=key, source=source, entry=entry, path=path, record=number,
                             kind=kind, en=record[1].decode("cp437")))
    return tree


def probe(path, blocks, row, temp):
    """Test one modified record, including downstream offsets, without installing anything."""
    import iffx, units
    i = row["entry"]
    tree = iffx.parse(blocks[i])
    node = units.node_at(tree, row["path"])
    chain = units.parent_chain(tree, row["path"])
    kind, records, prefix = units.parse_unit(chain, node)
    j = row["record"]
    test = b"P1 TEST"
    records[j] = (records[j][0], test, *records[j][2:])
    node.body = units.build_body(kind, records, prefix)
    changed = iffx.ser(tree)
    check(changed != blocks[i], "Probe did not change the entry")
    dest = temp / path.name
    dest.write_bytes(repack(path, {i: changed}))
    reread, _ = read_entries(dest)
    check(reread == {**blocks, i: changed}, "Unexpected changes in rebuilt TRE")
    parsed = iffx.parse(reread[i])
    recovered = units.parse_unit(chain, units.node_at(parsed, row["path"]))
    check(recovered[1] == records, "Probe text mismatch")


def summarize(rows):
    return dict(records=len(rows), unique=len({r["en"] for r in rows}),
                kinds=Counter(r["kind"] for r in rows))


def scan(game, temp):
    import fonts
    rows, summary = [], {}
    verify(game / "DATA/PROFILE/THRAKATC.IFF",
           "fbe50cea06886c2dccf061ff481d9897bbc5a61ad06b212d3cf99be481110a8c")
    for name, kind in zip(ARCHIVES, ("titl", "text40"), strict=True):
        path = game / (name + ".TRE")
        blocks, flags = read_entries(path)
        check(repack(path, {}) == path.read_bytes(), f"{name} identity rebuild")
        start, forms = len(rows), 0
        for i in sorted(blocks):
            if blocks[i].startswith(b"FORM"):
                inspect_iff(blocks[i], name, i, rows)
                forms += 1
        group = rows[start:]
        target = next(r for r in group if r["kind"] == kind)
        probe(path, blocks, target, temp)
        summary[name] = dict(entries=len(blocks), compression=flags, forms=forms,
                             text_entries=len({r["entry"] for r in group}),
                             verified_probe=target["id"], **summarize(group))
    for folder in ("GAMEFLOW", "PROFILE", "PROFILE/sound", "OBJECTS"):
        start = len(rows)
        files = sorted((game / "DATA" / folder).glob("*.IFF"))
        for path in files:
            inspect_iff(path.read_bytes(), path.relative_to(game).as_posix(), 0, rows)
        summary["DATA/" + folder] = dict(files=len(files), **summarize(rows[start:]))
    tree = inspect_iff((game / "GLOBALS.IFF").read_bytes(), "GLOBALS.IFF", 0, rows)
    summary["game_fonts"] = {}
    for node in fonts.font_chunks(tree).children:
        f = fonts.Font(node.body)
        summary["game_fonts"][node.tag.decode()] = dict(height=f.h, slots=f.ne)
    check(len({r["id"] for r in rows}) == len(rows), "Duplicate resource identifier")
    summary["excluded_profile_records"] = {"fr": 10, "de": 10}
    summary["total"] = summarize(rows)
    return summary, rows


def font_test(temp):
    converter = WC1 / "tools/bdf_to_czht_fnt.py"
    verify(converter, "de195258a19d44ecb6a20a11bc2e691ed725221b4c8f4a961bed0000be8fb83f", text=True)
    verify(WC1 / "BDF/Nightgazer-12B-12px.bdf",
           "c8a7bb222933d88f8963f68f9ba82c93186e6d84dbaa65b05332c554c36bc408", text=True)
    verify(WC1 / "BDF/Nightgazer-15-15px.bdf",
           "cc1283a43b678311549f01495a888fc3ae068ad2d88c38da2e8dc8379621159f", text=True)
    results = {}
    for size, name in [(12, "Nightgazer-12B-12px.bdf"), (15, "Nightgazer-15-15px.bdf")]:
        dest = temp / f"ng{size}.fnt"
        subprocess.run([sys.executable, "-I", converter, WC1 / "BDF" / name, dest,
                        "--size", str(size), "--target-charset", "unicode", "--quiet"], check=True)
        data = dest.read_bytes()
        magic, version, count = struct.unpack_from("<4sHH", data)
        stride = 2 + size * ((size + 7) // 8)
        check((magic, version, len(data)) == (b"CZHT", 256, 8 + count * stride), name)
        visible = {chr(int.from_bytes(data[i:i+2], "little")) for i in range(8, len(data), stride)
                   if any(data[i+2:i+stride])}
        sample = "銀河飛將「虎之心」：…"
        check(set(sample) <= visible, f"Missing glyphs: {set(sample) - visible}")
        results[name] = dict(records=count, nonblank=len(visible), verified=sample,
                             ascii_nonblank=sum(32 <= ord(c) <= 126 for c in visible))
    return results


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path, help="Path to Kilrathi_Saga")
    args = parser.parse_args()
    game = args.game.resolve(strict=True)
    check(not BUILD.resolve().is_relative_to(game), "Work folder inside installation")
    check(__debug__, "Do not use -O: upstream parsers use assertions")
    load_modules()
    manifest = check_manifest(game)
    BUILD.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=BUILD) as tmp:
        summary, rows = scan(game, Path(tmp))
        summary["wc1_conversion"] = font_test(Path(tmp))
    summary["polish_manifest"] = manifest
    # Keep original text strictly in the ignored work area. Never use this as a translation master.
    with (BUILD / "candidates.jsonl").open("w", encoding="utf-8") as output:
        for row in rows:
            print(json.dumps(row, ensure_ascii=False), file=output)
    result = json.dumps(summary, ensure_ascii=False, indent=2)
    (BUILD / "summary.json").write_text(result + "\n", encoding="utf-8")
    print(result)


if __name__ == "__main__":
    main()
