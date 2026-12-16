"""Check font coverage and render private DirectWrite samples for WC3."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import sys

from fontTools.ttLib import TTFont
from PIL import Image
from compare import parse_srt

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "build/font"
PROBE = OUT / "font_probe.exe"
SAMPLE = ROOT / "samples/sc_001a.zh-TW.srt"
CONFIG = ROOT / "config/typography.json"


def seconds(stamp):
    h, m, s = stamp.decode().replace(",", ".").split(":")
    return 3600 * int(h) + 60 * int(m) + float(s)


def coverage(cmap, text):
    chars = set(text) - set("\t\r\n")
    return {"characters": len(chars), "missing": sorted(c for c in chars if ord(c) not in cmap)}


def render(config, role, height, name, text):
    style = config["roles"][role]
    scale = height / config["reference_height"]
    size = round(style["size"] * scale)
    stroke = style["outline"] * scale
    width = 2 * round(800 * scale)
    rows = text.count("\n") + 1
    box_height = round((1.35 * rows + 0.65) * size)
    path = OUT / f"{name}-{height}.png"
    subprocess.run([PROBE, config["font"], config["family"], path, str(width),
                    str(box_height), str(size), str(stroke), style["color"], text], check=True)
    with Image.open(path) as img:
        bounds = img.getchannel("A").getbbox()
        if not bounds or min(bounds[:2]) <= 0 or bounds[2] >= width or bounds[3] >= box_height:
            raise ValueError(f"Empty or clipped layer: {path}")
    return path


def validate_timing(timeline, original):
    """Leave cue numbers and starts intact, but allow individually tuned end times."""
    if not timeline or len(timeline) > len(original):
        raise ValueError("Unexpected number of sample cues")
    for i, (number, start, end) in enumerate(timeline):
        if (number, start) != original[i][:2]:
            raise ValueError(f"Cue {i+1}: number or start differs from the installed opening")
        if seconds(end) <= seconds(start):
            raise ValueError(f"Cue {i+1}: non-positive duration")
        if i+1 < len(original) and seconds(end) > seconds(original[i+1][1]):
            raise ValueError(f"Cue {i+1}: overlaps the next cue")


def preview(game, timeline, layers, original_timing=False):
    base = game / "Master_FMVs_Upscaled"
    original, *_ = parse_srt((base / "subtitles/sc_001a.en.srt").read_bytes())
    validate_timing(timeline, original)
    if original_timing:
        timeline = original[:len(timeline)]
    filename = "sc_001a-preview.mp4" if original_timing else "sc_001a-extended.mp4"
    offset = seconds(timeline[0][1]) - 1
    duration = seconds(timeline[-1][2]) - offset + 1
    args = ["ffmpeg", "-nostdin", "-v", "error", "-y", "-ss", str(offset),
            "-t", str(duration), "-i", str(base / "sc_001a.mp4")]
    filters = []
    label = "0:v"
    for i, ((_, start, end), layer) in enumerate(zip(timeline, layers, strict=True), 1):
        args.extend(["-i", str(layer)])
        begin, finish = seconds(start) - offset, seconds(end) - offset
        filters.append(f"[{label}][{i}:v]overlay=(W-w)/2:H-h-60:"
                       f"enable='gte(t,{begin:.3f})*lt(t,{finish:.3f})'[v{i}]")
        label = f"v{i}"
    subprocess.run([*args, "-filter_complex", ";".join(filters), "-map", f"[{label}]",
                    "-map", "0:a:0", "-c:v", "libx264", "-preset", "veryfast", "-crf", "16",
                    "-pix_fmt", "yuv420p", "-c:a", "aac", "-movflags", "+faststart",
                    str(OUT / filename)], check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, help="Kilrathi_Saga folder, for optional clip")
    parser.add_argument("--original-timing", action="store_true", help="Recreate the original timing comparison clip")
    options = parser.parse_args()
    config = json.loads(CONFIG.read_text("utf-8"))
    path = Path(config["font"])
    if hashlib.sha256(path.read_bytes()).hexdigest() != config["sha256"]:
        raise ValueError("Font file does not match the project configuration")
    binary = PROBE.read_bytes()
    pe = int.from_bytes(binary[60:64], "little")
    if struct.unpack_from("<4sH", binary, pe) != (b"PE\0\0", 0x14C):
        raise ValueError("Expected a Win32 x86 test executable")
    with TTFont(path) as font:
        cmap = font.getBestCmap()
        results = {"family": config["family"], "mapped": len(cmap)}
    timeline, texts, _, _ = parse_srt(SAMPLE.read_bytes())
    examples = [(f"cue-{i}", "subtitle", t.decode("utf-8")) for i, t in enumerate(texts, 1)]
    examples += [("menu", "menu", "勝利號　／　飛行甲板　　任務簡報　　導航地圖"),
                 ("hud", "hud", "通訊頻道 02　　TCS Victory　　距離 1,250 m"),
                 ("double", "subtitle", "布萊爾上校，歡迎登上「勝利號」。\n我們已經準備好了。")]
    results["samples"] = coverage(cmap, "".join(t for _, _, t in examples))
    if results["samples"]["missing"]:
        raise ValueError(results["samples"])
    results["ascii"] = coverage(cmap, "".join(map(chr, range(32, 127))))
    candidates = ROOT / "build/p1/candidates.jsonl"
    if candidates.exists():
        results["wc3_source"] = coverage(cmap, "".join(
            json.loads(line)["en"] for line in candidates.read_text("utf-8").splitlines()))
    previous = ROOT / "references/wc1_CHT/wc1zh.trs"
    if previous.exists():
        results["wc1_reference"] = coverage(cmap, "".join(line.split("\t")[1]
            for line in previous.read_text("utf-8-sig").splitlines() if "\t" in line))
    for height in (1080, 1440, 2160):
        layers = [render(config, role, height, name, text) for name, role, text in examples]
        if height == 1080 and options.game:
            preview(options.game, timeline, layers[:len(timeline)], options.original_timing)
    report = json.dumps(results, ensure_ascii=False, indent=2)
    (OUT / "coverage.json").write_text(report + "\n", encoding="utf-8")
    # Legacy Windows consoles may not support the very characters flagged as missing.
    sys.stdout.reconfigure(errors="backslashreplace")
    print(report)


if __name__ == "__main__":
    main()
