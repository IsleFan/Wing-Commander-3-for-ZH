"""Create an isolated WC3 opening-only test copy. No hard links or install edits."""
import argparse
from pathlib import Path
import shutil

from opening import OUT, TRANSLATION, check


def stage(game, dest):
    check((game / "WC3W.EXE").is_file(), "Point to Kilrathi_Saga")
    check(not dest.resolve().is_relative_to(game.resolve()), "Test path inside game")
    # Intentionally require a new destination. Do not replace saves or a user's install.
    dest.mkdir(parents=True, exist_ok=False)
    for f in game.iterdir():
        if f.name.startswith("Master_FMVs_"):
            continue
        if f.is_dir():
            shutil.copytree(f, dest / f.name)
        else:
            shutil.copyfile(f, dest / f.name)
    for name in ["wc3w_en.ini", "wc3w_en_ingame.ini"]:
        path = dest / name
        settings = {b"UAC_AWARE": b"0", b"WINDOWED": b"1", b"ENABLE_SUBTITLES": b"1",
                    b"LANGUAGE_REF": b"0", b"MOVIE": b"1"}
        rows = []
        for row in path.read_bytes().splitlines():
            key = row.partition(b"=")[0]
            rows.append(key+b"="+settings[key] if key in settings else row)
        path.write_bytes(b"\r\n".join(rows)+b"\r\n")
    for quality in ("Source", "Upscaled"):
        folder = f"Master_FMVs_{quality}"
        target = dest / folder
        (target / "subtitles").mkdir(parents=True)
        for file in ("origin_sa.mp4", "movies.ini", "sc_001a.mp4"):
            shutil.copyfile(game / folder / file, target / file)
        for lang in ("fr", "de"):
            file = f"subtitles/sc_001a.{lang}.srt"
            shutil.copyfile(game / folder / file, target / file)
        shutil.copyfile(TRANSLATION, target / "subtitles/sc_001a.en.srt")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path)
    stage(parser.parse_args().game, OUT / "Kilrathi_Saga")
