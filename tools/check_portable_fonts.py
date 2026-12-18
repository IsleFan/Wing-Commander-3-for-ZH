"""Verify the staged fonts and exercise DirectWrite away from the build tree."""
import json
from pathlib import Path
import shutil
import subprocess
from tempfile import TemporaryDirectory

from phase1 import verify
from stage_ship import GAME, OUT, ROOT, font_notices, font_path


def main():
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    dll = (GAME / "wc3en.dll").read_bytes()
    if dll != (OUT / "src/wc3en.dll").read_bytes():
        raise ValueError("Rebuild the test DLL before checking fonts")
    with TemporaryDirectory() as tmp:
        target = Path(tmp) / "異機 測試"
        target.mkdir()
        exe = target / "check_briefing.exe"
        shutil.copyfile(OUT / exe.name, exe)
        for face in (config, config["loadoutSmall"]):
            for name in (face["font"], str(Path(face["font"]))):
                for encoding in ("utf-8", "utf-16-le"):
                    if name.encode(encoding) in dll:
                        raise ValueError(f"Build path embedded in DLL: {name}")
            relative = font_path(face)
            verify(GAME / relative, face["sha256"])
            (target / relative).parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(GAME / relative, target / relative)
            notices = list(font_notices(face))
            if not any(b"SIL OPEN FONT LICENSE Version 1.1" in src.read_bytes() for src, _ in notices):
                raise ValueError(f"Missing OFL for {face['family']}")
            for source, relative in notices:
                if (GAME / relative).read_bytes() != source.read_bytes():
                    raise ValueError(f"Incorrect font notice: {relative}")
                shutil.copyfile(GAME / relative, target / relative)
        # Use a separate, empty working directory. Both faces must load.
        subprocess.run([exe], cwd=tmp, check=True)
        # Each font must actually be coming from the relocated copy.
        for face in (config, config["loadoutSmall"]):
            path = target / font_path(face)
            hidden = path.with_suffix(".bak")
            path.rename(hidden)
            result = subprocess.run([exe], cwd=tmp, capture_output=True)
            if result.returncode != 1 or b"Briefing:" not in result.stderr:
                raise ValueError(f"Unexpected missing-font test result for {path.name}: {result}")
            hidden.rename(path)
    print("Relocated fonts, license notices, missing-font controls and DLL paths OK")


if __name__ == "__main__":
    main()
