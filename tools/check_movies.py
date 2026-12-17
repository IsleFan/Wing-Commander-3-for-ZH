"""Validate translated movies and optionally sync them to the ship test copy."""
import argparse
import csv
import hashlib
import json
import re
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import subprocess
import tempfile

from fontTools.ttLib import TTFont
from PIL import Image
from callsigns import callsigns, check_callsigns
from compare import parse_srt
from font_preview import CONFIG, PROBE, seconds
from movie_choices import choices
from stage_ship import GAME, ORIGINALS, ROOT, check_game, keep_originals

SUBS = ROOT / "translations/zh-TW/subtitles"
MOVIES = GAME / "Master_FMVs_Upscaled"
ARCHIVE = SUBS.parent / "unmatched"
PREFIX = "Kilrathi_Saga/Master_FMVs_Upscaled/"
# Keys are playback filenames. The HD edition has the a/b dialogue reversed.
REFERENCES = {"sc_081a": "sc_081b", "sc_081b": "sc_081a"}
NO_MOVIE = {"enda", "sc_209f"}
EXTRA = {"sc_" + code for code in (
    "138a 209a 209b 209c 209d 209e 211b 211c 219a 221a a140a c149a "
    "501a 502a 503a 506a 507a 508a 509a 510a 512a 513a 514a 515a").split()}
# P2 and the first P4 batch split multi-speaker lines and restore omitted dialogue.
RECUTS = {"sc_007c": 7, "sc_010a": 7, "sc_011a": 32, "sc_012a": 2,
          "sc_013a": 8, "sc_014a": 18, "sc_016c": 4, "sc_084j": 22,
          "sc_169a": 8, "sc_178a": 21}


def movie_duration(stem):
    movie = MOVIES / (stem + ".mp4")
    return float(subprocess.check_output([
        "ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", movie]))


def check_movie(stem, cmap, duration, folder=SUBS):
    data = (folder / (stem + ".zh-TW.srt")).read_bytes()
    cues, texts, blank, bad = parse_srt(data)
    if bad or blank or not texts:
        raise ValueError(stem)
    last = 0
    fastest = 0
    for i, ((number, a, b), raw) in enumerate(zip(cues, texts, strict=True), 1):
        text = raw.decode()
        names = text.replace("守護天使", "").replace("閃電突襲", "")
        for zh in callsigns().values():
            if zh[1:-1] in names.replace(zh, ""):
                raise ValueError(f"{stem} #{i} unquoted {zh}: {text}")
        start, finish = seconds(a), seconds(b)
        if int(number) != i or not last <= start < finish <= duration:
            raise ValueError(f"{stem} #{i} invalid timing")
        lines = text.splitlines()
        if (not re.search("[一-鿿]", text) or len(lines) > 2
                or any(len(s) > 24 or s.count("「") != s.count("」") for s in lines)):
            raise ValueError(f"{stem} #{i}: {text}")
        if any(ord(c) not in cmap for c in "".join(lines)):
            raise ValueError(f"{stem} #{i} missing glyph: {text}")
        fastest = max(fastest, sum(c.isalnum() for c in text) / (finish - start))
        if fastest > 8:
            raise ValueError(f"{stem} #{i} reading speed: {text}")
        last = finish
    return data, [stem, len(cues), duration, round(fastest, 2)]


def check_source(stem, data, count, english):
    if stem in EXTRA:
        if stem == "sc_138a":
            check_callsigns("Hobbes", data.decode())
        if stem.startswith("sc_209"):
            if count != 5:
                raise ValueError(f"Expected five landing lines: {stem}")
            return "返航重配"
        return "聽譯"
    ref = REFERENCES.get(stem, stem)
    source, original_count = english[ref]
    if count != RECUTS.get(stem, original_count):
        raise ValueError(f"{stem} unexpected cue count: {count}")
    # This line refers to the project's protector, not Devereaux.
    if ref == "sc_116a":
        source = source.replace("guardian angel", "protector")
    if ref == "sc_207p":
        source = source.replace("cowboy", "Vaquero")
    check_callsigns(source, data.decode())
    return ref


def read_sources(hashes):
    result = {}
    prefix = PREFIX + "subtitles/"
    for key, digest in hashes.items():
        if not key.startswith(prefix) or not key.endswith(".en.srt"):
            continue
        name = key.removeprefix(prefix)
        original = (ORIGINALS / name).read_bytes()
        if hashlib.sha256(original).hexdigest() != digest:
            raise ValueError(f"Unexpected English subtitle: {name}")
        texts = parse_srt(original)[1]
        result[name.removesuffix(".en.srt")] = (original.decode("utf8", "surrogateescape"),
                                                sum(bool(t.strip()) for t in texts))
    if len(result) != 348:
        raise ValueError("Expected the complete P0 subtitle inventory")
    return result


def render_choices(config, options):
    menu = config["roles"]["menu"]
    colors = config["choiceColors"]
    count = 0
    with tempfile.TemporaryDirectory() as tmp:
        for w, h in ((640, 480), (1516, 1007), (1920, 1080)):
            scale = h / config["reference_height"]
            size = max(18, scale * menu["size"])
            height = int(2 * size + .999)
            for zh in set(options.values()):
                for style in ("available", "selected", "unavailable"):
                    display = "【" + zh + "】" if style == "selected" else zh
                    png = Path(tmp) / f"{count}.png"
                    subprocess.run([PROBE, config["font"], config["family"], png, str(w),
                                    str(height), str(size), str(max(1, scale * menu["outline"])),
                                    colors[style], display], check=True)
                    with Image.open(png) as image:
                        box = image.getchannel("A").getbbox()
                        if not box or min(box[:2]) <= 0 or box[2] >= w or box[3] >= height:
                            raise ValueError(f"{display} clipped at {w}x{h}")
                    count += 1
    print(f"{count} choice renders OK")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sync", action="store_true")
    parser.add_argument("--render", action="store_true")
    parser.add_argument("--source", type=Path, help="Original Kilrathi_Saga folder for existing P3 copies")
    args = parser.parse_args()
    check_game(GAME)
    if b"UAC_AWARE=0" not in (GAME / "wc3w_en.ini").read_bytes().splitlines():
        raise ValueError("Expected isolated game copy")
    if args.source:
        keep_originals(args.source)
    if not ORIGINALS.is_dir():
        parser.error("Run once with --source pointing to the original Kilrathi_Saga directory")
    with (ROOT / "reports/inventory.csv").open(encoding="utf-8-sig", newline="") as f:
        hashes = {row["path"]: row["gog_sha256"] for row in csv.DictReader(f)}
    cfg = json.loads(CONFIG.read_text(encoding="utf8"))
    if hashlib.sha256(Path(cfg["font"]).read_bytes()).hexdigest() != cfg["sha256"]:
        raise ValueError("Unexpected typeface")
    options = choices()
    if args.render:
        render_choices(cfg, options)
    summary, updates = [], []
    english = read_sources(hashes)
    stems = {p.name.removesuffix(".zh-TW.srt") for p in SUBS.glob("*.zh-TW.srt")}
    expected = (set(english) - NO_MOVIE) | EXTRA
    if stems != expected:
        raise ValueError(f"Missing or unexpected subtitles: {sorted(stems ^ expected)}")
    stems = sorted(stems)
    with ThreadPoolExecutor(max_workers=4) as pool:
        durations = list(pool.map(movie_duration, stems))
    with TTFont(cfg["font"]) as font:
        cmap = font.getBestCmap()
        # Orphaned English cues are retained for other edits but never deployed.
        for stem, count in (("enda", 1), ("sc_209f", 5), ("sc_169a", 1)):
            _, row = check_movie(stem, cmap, float("inf"), ARCHIVE)
            if row[1] != count:
                raise ValueError(f"Missing unmatched lines: {stem}")
        for stem, duration in zip(stems, durations, strict=True):
            data, row = check_movie(stem, cmap, duration)
            target = MOVIES / "subtitles" / (stem + ".en.srt")
            if (not target.resolve().is_relative_to(GAME.resolve()) or target.is_symlink()
                    or (target.exists() and target.stat().st_nlink != 1)):
                raise ValueError(f"Not an independent test file: {target}")
            row.append(check_source(stem, data, row[1], english))
            updates.append((target, data))
            summary.append(row)
    if args.sync:
        for target, data in updates:
            if not target.exists() or target.read_bytes() != data:
                target.write_bytes(data)
    with (ROOT / "reports/movies.csv").open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(["影片", "字幕則數", "片長（秒）", "最高每秒字數", "原字幕或來源"])
        writer.writerows(summary)
    installed = sum(t.exists() and t.read_bytes() == data for t, data in updates)
    if args.sync and installed != len(updates):
        raise ValueError("Test copy verification failed")
    print(f"{len(summary)} films, {sum(row[1] for row in summary)} cues, {installed} installed")


if __name__ == "__main__":
    main()
