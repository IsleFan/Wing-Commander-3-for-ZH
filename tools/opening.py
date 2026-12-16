"""Validate the WC3 opening translation and build a local DirectWrite proof."""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import subprocess

from fontTools.ttLib import TTFont
from PIL import Image

from compare import parse_srt
from callsigns import check_callsigns
from font_preview import CONFIG, PROBE, ROOT, SAMPLE, coverage, seconds


OUT = ROOT / "build/p2"
TRANSLATION = ROOT / "translations/zh-TW/subtitles/sc_001a.zh-TW.srt"
BLANK = {11, 16, 20, 35, 53, 74, 81, 95, 104, 135}


def check(value, message):
    if not value:
        raise ValueError(message)


def validate(game, config):
    originals = [(game / f"Master_FMVs_{q}/subtitles/sc_001a.en.srt").read_bytes()
                 for q in ("Source", "Upscaled")]
    check(originals[0] == originals[1], "Original subtitle sets differ")
    source, english, empty, _ = parse_srt(originals[0])
    check(len(source) == 135 and set(map(int, empty)) == BLANK, "Unknown opening")
    cues, texts, empty, invalid = parse_srt(TRANSLATION.read_bytes())
    check(len(cues) == 125 and not empty and not invalid, "Invalid translated SRT")
    check((cues[:3], texts[:3]) == parse_srt(SAMPLE.read_bytes())[:2], "Changed approved timings")
    check(hashlib.sha256(Path(config["font"]).read_bytes()).hexdigest() == config["sha256"],
          "Unexpected typeface")
    with TTFont(config["font"]) as font:
        glyphs = coverage(font.getBestCmap(), "".join(t.decode() for t in texts))
        check(not glyphs["missing"], glyphs)
    rows, results = [], []
    previous = 0
    for (i, start, end), original in zip(source, english, strict=True):
        row = [int(i), start.decode(), end.decode()]
        if int(i) in BLANK:
            rows.append(row + ["", "", "", "", "", "原檔空白"])
            continue
        j = len(results)
        num, a, b = cues[j]
        begin, finish = seconds(a), seconds(b)
        text = texts[j].decode("utf-8")
        # The game's English SRT mixes legacy punctuation with ASCII callsigns.
        check_callsigns(original.decode("utf-8", errors="surrogateescape"), text)
        check(int(num) == j + 1 and previous <= begin < finish <= 681.714, num)
        check(abs(begin - seconds(start)) < 3, f"Check scene alignment: {i}")
        lines = text.splitlines()
        check(1 <= len(lines) <= 2 and all(0 < len(s) <= 24 for s in lines), text)
        check("\ufffd" not in text and "|" not in text, text)
        rate = sum(c.isalnum() for c in text) / (finish - begin)
        check(rate <= 8, f"Reading speed: {text}")
        rows.append(row + [j+1, a.decode(), b.decode(), round(finish-begin, 3),
                           round(rate, 2), text.replace("\n", " / ")])
        results.append((begin, finish, text))
        previous = finish
    with (ROOT / "reports/opening.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["原編號", "原開始", "原結束", "正體編號", "新開始", "新結束",
                         "秒數", "每秒字數", "正體字幕"])
        writer.writerows(rows)
    print(f"Validated {len(results)} cues, {glyphs['characters']} distinct characters", flush=True)
    return results


def layers(cues, config):
    style = config["roles"]["subtitle"]
    size = style["size"]
    check(config["reference_height"] == 1080, "The opening is 1080p")
    paths = []
    for lines in (1, 2):
        h = round((1.35 * lines + 0.65) * size)
        events = {0.0: "empty"}

        def raster(name, text):
            path = OUT / f"{name}-{lines}.png"
            subprocess.run([PROBE, config["font"], config["family"], path, "1600", str(h),
                            str(size), str(style["outline"]), style["color"], text], check=True)
            with Image.open(path) as image:
                box = image.getchannel("A").getbbox()
            if text.strip():
                check(box and min(box[:2]) > 0 and box[2] < 1600 and box[3] < h, name)
            else:
                check(not box, "Nonempty spacer")

        raster("empty", " ")
        for j, (start, end, text) in enumerate(cues, 1):
            if len(text.splitlines()) == lines:
                raster(str(j), text)
                events[start] = str(j)
                events[end] = "empty"
        path = OUT / f"track-{lines}.ffconcat"
        paths.append(path)
        stamps = sorted(events)
        with path.open("w", encoding="ascii", newline="\n") as f:
            print("ffconcat version 1.0", file=f)
            for n, t in enumerate(stamps):
                print(f"file {events[t]}-{lines}.png\noption framerate 1000", file=f)
                if n+1 < len(stamps):
                    print(f"duration {stamps[n+1]-t:.3f}", file=f)
    return paths


def encode(movie, tracks, qsv):
    cmd = ["ffmpeg", "-nostdin", "-v", "warning", "-y", "-i", movie]
    for track in tracks:
        cmd.extend(["-f", "concat", "-safe", "0", "-i", track])
    cmd.extend(["-filter_complex", "[0:v][1:v]overlay=(W-w)/2:H-h-60[one];"
                "[one][2:v]overlay=(W-w)/2:H-h-60[out]", "-map", "[out]", "-map", "0:a:0"])
    if qsv:
        cmd.extend(["-c:v", "h264_qsv", "-global_quality", "18", "-preset", "fast"])
    else:
        cmd.extend(["-c:v", "libx264", "-preset", "veryfast", "-crf", "16"])
    cmd.extend(["-c:a", "copy", "-movflags", "+faststart", OUT/"sc_001a.zh-TW.mp4"])
    subprocess.run(cmd, check=True)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("game", type=Path, help="Stock Kilrathi_Saga directory")
    p.add_argument("--video", action="store_true")
    p.add_argument("--qsv", action="store_true", help="Use Intel Quick Sync")
    args = p.parse_args()
    OUT.mkdir(exist_ok=True, parents=True)
    config = json.loads(CONFIG.read_text("utf-8"))
    cues = validate(args.game, config)
    if args.video:
        tracks = layers(cues, config)
        encode(args.game / "Master_FMVs_Upscaled/sc_001a.mp4", tracks, args.qsv)


if __name__ == "__main__":
    main()
