"""Render every ship label through the native DirectWrite probe and check its bounds."""
import csv
import json
import math
import subprocess
from tempfile import TemporaryDirectory
from pathlib import Path

from PIL import Image

from prepare_ship import table
from stage_ship import ROOT, GAME, check_game


def check():
    check_game(GAME)
    table()
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    role = config["roles"]["menu"]
    probe = ROOT / "build/font/font_probe.exe"
    with (ROOT / "translations/zh-TW/ship.tsv").open(encoding="utf-8-sig") as f:
        rows = list(csv.reader(f, delimiter="\t"))[1:]
    with TemporaryDirectory() as tmp:
        for h in (480, 758, 1080, 1694, 2160):
            scale = h / config["reference_height"]
            size = max(18, role["size"] * scale)
            outline = max(1, role["outline"] * scale)
            w, height = round(h * 4 / 3), math.ceil(size * 2)
            for i, (en, zh) in enumerate(rows):
                path = Path(tmp) / f"{h}-{i}.png"
                subprocess.run([probe, config["font"], config["family"], path,
                                str(w), str(height), str(size), str(outline),
                                role["color"], zh], check=True)
                with Image.open(path) as image:
                    box = image.getchannel("A").getbbox()
                    if not box or min(box[:2]) <= 0 or box[2] >= w or box[3] >= height:
                        raise ValueError(f"Clipped or empty label at {h}: {en}")
            print(f"{h}px: {len(rows)} OK")


if __name__ == "__main__":
    check()
