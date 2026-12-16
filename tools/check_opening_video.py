"""Check that the encoded preview matches the audio, frames and subtitle timing."""
import argparse
import json
import math
from pathlib import Path
import subprocess

import numpy as np
from PIL import Image
from opening import OUT, TRANSLATION, check, parse_srt, seconds


def probe(path):
    stream = json.loads(subprocess.check_output([
        "ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
        "stream=width,height,r_frame_rate,nb_frames,start_time", "-of", "json", path
    ]))["streams"][0]
    audio = subprocess.check_output(["ffmpeg", "-v", "error", "-i", path, "-map",
                                     "0:a:0", "-c", "copy", "-f", "hash", "-"]).strip()
    return stream, audio


def mask(layer):
    data = np.asarray(Image.open(layer).convert("RGBA"))
    # Sample both the white strokes and dark outline, independent of background.
    white = (data[:, :, 0] > 248) & (data[:, :, 3] > 248)
    black = (data[:, :, 0] < 6) & (data[:, :, 3] > 248)
    # YUV 4:2:0 rounds the overlay origin down to an even row.
    top = (162 - len(data)) & ~1
    return tuple(np.flatnonzero(m)[::5] + top * 1600 for m in (white, black))


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("game", type=Path)
    game = cli.parse_args().game
    video = OUT / "sc_001a.zh-TW.mp4"
    meta, audio = probe(video)
    check((meta, audio) == probe(game / "Master_FMVs_Upscaled/sc_001a.mp4"), "A/V mismatch")
    check(meta["r_frame_rate"] == "30000/1001", meta)
    cues, texts, *_ = parse_srt(TRANSLATION.read_bytes())
    checks = {}
    for j, ((_, a, b), text) in enumerate(zip(cues, texts, strict=True), 1):
        lines = len(text.splitlines())
        pixels = mask(OUT / f"{j}-{lines}.png")
        first, stop = (math.ceil(seconds(x) * 30000 / 1001) for x in (a, b))
        for frame in (first-1, first, (first+stop)//2, stop-1, stop):
            checks.setdefault(frame, []).append((j, pixels, first <= frame < stop))

    cmd = ["ffmpeg", "-v", "error", "-i", video, "-an", "-vf", "crop=1600:162:160:858",
           "-fps_mode", "passthrough", "-f", "rawvideo", "-pix_fmt", "gray", "-"]
    failures = []
    with subprocess.Popen(cmd, stdout=subprocess.PIPE) as proc:
        for frame in range(int(meta["nb_frames"])):
            data = proc.stdout.read(1600*162)
            check(len(data) == 1600*162, f"Truncated at frame {frame}")
            for j, (white, black), expected in checks.pop(frame, []):
                luma = np.frombuffer(data, dtype=np.uint8)
                contrast = luma[white].mean() - luma[black].mean()
                if (contrast > 160) != expected:
                    failures.append((j, frame, expected, round(float(contrast))))
        check(proc.wait() == 0 and not checks, "Incomplete decode")
    print(meta, audio.decode())
    check(not failures, f"Review {len(failures)} samples: {failures[:15]}")
    print(f"Passed: {len(cues)} cues, {5*len(cues)} visibility checks")


if __name__ == "__main__":
    main()
