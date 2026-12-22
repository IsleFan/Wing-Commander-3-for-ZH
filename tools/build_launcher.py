"""Build the Windows launcher. Optionally create a local, patch-only Beta archive."""
import argparse
import csv
from hashlib import sha256
import json
import os
from pathlib import Path
import subprocess
from zipfile import ZipFile, ZIP_DEFLATED

from stage_ship import GAME, OUT, ROOT, check_game, font_notices, font_path


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def patch_files():
    """Only these files may be supplied by the translation project."""
    check_game(GAME)
    files = {"wc3en.dll": OUT / "src/wc3en.dll",
             "License_Files/wc3enh-MIT.txt": ROOT / "references/wc3enh/LICENSE"}
    config = json.loads((ROOT / "config/typography.json").read_text(encoding="utf8"))
    for face in (config, config["loadoutSmall"]):
        if digest(GAME / font_path(face)) != face["sha256"]:
            raise ValueError(face["family"])
        files[font_path(face).as_posix()] = GAME / font_path(face)
        for source, name in font_notices(face):
            files[name.as_posix()] = source
    with (ROOT / "reports/movies.csv").open(encoding="utf-8-sig") as stream:
        movies = {row["影片"] for row in csv.DictReader(stream)}
    subs = ROOT / "translations/zh-TW/subtitles"
    if len(movies) != 370 or movies != {p.name.split(".")[0] for p in subs.glob("*.zh-TW.srt")}:
        raise ValueError("Recheck the movie inventory")
    for stem in sorted(movies):
        files[f"Master_FMVs_Upscaled/subtitles/{stem}.en.srt"] = subs / f"{stem}.zh-TW.srt"
    for name, source in files.items():
        if (GAME / name).read_bytes() != source.read_bytes():
            raise ValueError(f"Rebuild and sync before compiling the launcher: {name}")
    return files


# These Source pairs have exchanged audio/video compared with the game branch
# IDs used by Upscaled and our subtitles. Remap only the private MP4 copies.
SOURCE_PAIRS = ("060de", "081cd", "095bc", "186bc")
SOURCE_NAMES = {f"sc_{pair[:3]}{a}.mp4": f"sc_{pair[:3]}{b}.mp4"
                for pair in SOURCE_PAIRS for a, b in (pair[3:], pair[3:][::-1])}


def write_manifest(path):
    patch = patch_files()
    rows = []
    with (ROOT / "reports/inventory.csv").open(encoding="utf-8-sig") as stream:
        for row in csv.DictReader(stream):
            name = row["path"]
            if row["type"] != "file" or not name.startswith("Kilrathi_Saga/"):
                continue
            name = name.removeprefix("Kilrathi_Saga/")
            # Player configuration varies between stores and after first launch.
            mutable = name.startswith("wc3w_en") and name.endswith(".ini") or name == "SFOSAVED.DAT"
            if not mutable and row["gog_sha256"] != row["steam_sha256"]:
                raise ValueError(f"Source mismatch: {name}")
            if name.startswith("Master_FMVs_Source/"):
                relative = name.removeprefix("Master_FMVs_Source/")
                rows.append(("source", relative, row["gog_sha256"], str(int(row["gog_bytes"])),
                             SOURCE_NAMES.get(relative, relative)))
                continue
            rows.append(("game", name, "-" if mutable else row["gog_sha256"]))
    optional = {row[4] for row in rows if row[0] == "source"}
    if len(optional) != 1986 or not SOURCE_NAMES.keys() <= optional or optional != {
            row[1].removeprefix("Master_FMVs_Upscaled/") for row in rows
            if row[1].startswith("Master_FMVs_Upscaled/")}:
        raise ValueError("Source and Upscaled movie inventories disagree")
    # The Chinese patch adds 24 tracks that have no English file to replace.
    # Include them in the optional copy plan as well as the base patch.
    for key, source in patch.items():
        if key.startswith("Master_FMVs_Upscaled/"):
            name = key.removeprefix("Master_FMVs_Upscaled/")
            if name not in optional:
                rows.append(("source", name, digest(source), str(source.stat().st_size), name))
                optional.add(name)
    rows.extend(("patch", name, digest(source)) for name, source in patch.items())
    with path.open("w", encoding="utf8", newline="\n") as stream:
        for row in rows:
            name = row[1]
            if any(part in ("", ".", "..") for part in name.split("/")) or any(c in name for c in "\\:\t\n"):
                raise ValueError(name)
            stream.write("\t".join(row) + "\n")
    print(f"{len(rows)-len(patch)-len(optional)} game files, {len(optional)} optional Source files, "
          f"{len(patch)} translation files ({sum(p.stat().st_size for p in patch.values())} bytes)")
    return patch


def package_beta(patch):
    # Never walk the installed game directory. It also contains saves and original assets.
    files = {"WC3-ZH.exe": OUT / "WC3-ZH.exe", "README.txt": ROOT / "reports/beta-readme.txt"}
    files.update({"Patch/" + name: source for name, source in patch.items()})
    path = ROOT / "build/p12/WC3-ZH-P14-Preview-Windows.zip"
    path.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(path, "w", compression=ZIP_DEFLATED) as archive:
        for name, source in files.items():
            archive.write(source, name)
    with ZipFile(path) as archive:
        if archive.namelist() != list(files) or any(
                archive.read(name) != source.read_bytes() for name, source in files.items()):
            raise ValueError("Beta archive verification failed")
    print(f"{path.name}: {len(files)} files, SHA-256 {digest(path)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", type=Path, action="append", help="Exercise a clean copy from this game")
    parser.add_argument("--beta", action="store_true", help="Create a local Windows preview zip under build/p12")
    args = parser.parse_args()
    directory = ROOT / "build/p12"
    directory.mkdir(parents=True, exist_ok=True)
    manifest = directory / "launcher.tsv"
    patch = write_manifest(manifest)
    csc = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework/v4.0.30319/csc.exe"
    icon = ROOT / "src/launcher/WC3-ZH.ico"
    common = [csc, "/nologo", "/codepage:65001", "/platform:x86", "/optimize+",
              "/r:System.IO.Compression.dll", "/r:System.IO.Compression.FileSystem.dll",
              f"/win32icon:{icon}", f"/resource:{icon},WC3-ZH.ico",
              f"/resource:{manifest},files.tsv"]
    launcher = sorted((ROOT / "src/launcher").glob("*.cs"))
    subprocess.run(common + ["/target:winexe", f"/out:{OUT / 'WC3-ZH.exe'}"] + launcher, check=True)
    if args.check:
        test = directory / "check_launcher.exe"
        subprocess.run(common + [f"/out:{test}", "/main:CheckLauncher"] + launcher +
                       [ROOT / "tools/CheckLauncher.cs"], check=True)
        for game in args.check:
            subprocess.run([test, game.resolve(), GAME, directory], check=True)
    if args.beta:
        package_beta(patch)


if __name__ == "__main__":
    main()
