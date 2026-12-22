"""Prepare the isolated WC3W ship test with upscaled movies and private saves."""
from pathlib import Path
import hashlib
import os
import shutil
import struct
import sys

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / ("build/p12" if os.environ.get("WC3_P12_ISOLATED") == "1" else "build/p3")
GAME = OUT / "Kilrathi_Saga"
ORIGINALS = OUT / "original-subtitles"
EXE_HASH = "1fffd1840356ea09b4e475c6648eda98e9485e1e421336dc927a25db274cd91f"


def font_path(face):
    return Path("zh-TW/fonts") / Path(face["font"]).name


def font_notices(face):
    for name in face["notices"]:
        yield ROOT / "licenses/fonts" / name, font_path(face).parent / name


def check_game(game):
    if hashlib.sha256((game / "WC3W.EXE").read_bytes()).hexdigest() != EXE_HASH:
        raise ValueError("Unsupported WC3W.EXE")


def keep_originals(game):
    """Keep the reference text independent of the live .en.srt replacements."""
    check_game(game)
    if game.resolve() == GAME.resolve():
        raise ValueError("Use an unmodified game as the subtitle source")
    ORIGINALS.mkdir(parents=True, exist_ok=True)
    for source in (game / "Master_FMVs_Upscaled/subtitles").glob("*.en.srt"):
        shutil.copyfile(source, ORIGINALS / source.name)


def add_xbox_bluetooth_preset(game):
    # Xbox Series reports 0b13 over Bluetooth. The bundled 0b12 preset
    # uses the same Gamepad layout. Keep existing presets and user profiles.
    presets = game / "controllers/presets"
    source = presets / "045e0b12_XboxOne_Default.joy"
    if source.is_file() and not any(presets.glob("045e0b13_*.joy")):
        shutil.copyfile(source, presets / "045e0b13_XboxBluetooth_Default.joy")


def stage(game):
    check_game(game)
    if GAME.resolve().is_relative_to(game.resolve()) or GAME.exists():
        raise ValueError("Use a fresh build/p3/Kilrathi_Saga directory")
    shutil.copytree(game, GAME, ignore=shutil.ignore_patterns("Master_FMVs_Source"))
    add_xbox_bluetooth_preset(GAME)
    placement = struct.pack("<11i", 44, 0, 1, -1, -1, -1, -1, 50, 40, 1090, 854)
    win = (placement + bytes([sum(placement) % 256])).hex().upper().encode()
    settings = {b"UAC_AWARE": b"0", b"WINDOWED": b"1", b"WIN_DATA": win,
                b"ENABLE_SUBTITLES": b"1", b"LANGUAGE_REF": b"0"}
    for name in ("wc3w_en.ini", "wc3w_en_ingame.ini"):
        path = GAME / name
        rows = []
        for row in path.read_bytes().splitlines():
            key = row.partition(b"=")[0]
            rows.append(key + b"=" + settings[key] if key in settings else row)
        path.write_bytes(b"\r\n".join(rows) + b"\r\n")
    if b"UAC_AWARE=0" not in (GAME / "wc3w_en.ini").read_bytes().splitlines():
        raise ValueError("Private configuration unavailable")
    keep_originals(game)
    shutil.copyfile(ROOT / "translations/zh-TW/subtitles/sc_001a.zh-TW.srt",
                    GAME / "Master_FMVs_Upscaled/subtitles/sc_001a.en.srt")


if __name__ == "__main__":
    stage(Path(sys.argv[1]))
