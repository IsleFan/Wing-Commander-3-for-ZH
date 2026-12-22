"""Package the checked, isolated Windows build and player documents locally."""
import argparse
from datetime import datetime
from hashlib import sha256
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

os.environ["WC3_P12_ISOLATED"] = "1"
from build_launcher import OUT, ROOT, digest, write_manifest

VERSION = "1.0.0"
RELEASE = ROOT / "build/release" / VERSION
PDF = ROOT / "output/pdf"


def windows_text(filename):
    text = (ROOT / "reports" / filename).read_text(encoding="utf-8-sig")
    if VERSION not in text.splitlines()[0]:
        raise ValueError(f"Update version in {filename}")
    return text.replace("\n", "\r\n").encode("utf-8-sig")


def package(directory, release=RELEASE, suffix=""):
    exe = OUT / "WC3-ZH.exe"
    version = subprocess.check_output(
        ["powershell.exe", "-NoProfile", "-Command",
         "(Get-Item -LiteralPath $env:WC3_LAUNCHER).VersionInfo.ProductVersion"],
        env={**os.environ, "WC3_LAUNCHER": str(exe)}, text=True).strip()
    if version != VERSION:
        raise ValueError(f"Expected {VERSION}, got {version}")

    # Recreate the allowlist from the current translations. No directory walks
    # over the private game copy, which contains saves and original assets.
    manifest = directory / "files.tsv"
    patch = write_manifest(manifest)
    launcher = exe.read_bytes()
    if manifest.read_bytes() not in launcher:
        raise ValueError("Rebuild launcher with the current patch and movie inventory")
    files = {
        "WC3-ZH.exe": launcher,
        "README.txt": windows_text("windows-readme.txt"),
        "新增功能.txt": windows_text("windows-features.txt"),
        "01_使用說明與新增功能.pdf": (PDF / "銀河飛將III_使用說明與新增功能_Windows.pdf").read_bytes(),
        "02_操作速查卡.pdf": (PDF / "銀河飛將III_操作速查卡_30週年版_含手把與飛行搖桿.pdf").read_bytes(),
    }
    files.update({"Patch/" + name: source.read_bytes() for name, source in patch.items()})
    for line in manifest.read_text(encoding="utf8").splitlines():
        if line.startswith("patch\t"):
            _, name, expected = line.split("\t")
            if sha256(files["Patch/" + name]).hexdigest() != expected:
                raise ValueError(name)

    path = directory / f"WC3-ZH-{VERSION}-Windows{suffix}.zip"
    stamp = datetime.fromtimestamp(exe.stat().st_mtime).timetuple()[:6]
    with ZipFile(path, "w") as archive:
        for name, data in files.items():
            info = ZipInfo(name, stamp)
            info.create_system = 0
            info.external_attr = 0x20
            archive.writestr(info, data, compress_type=ZIP_DEFLATED, compresslevel=9)
    with ZipFile(path) as archive:
        if archive.namelist() != list(files) or any(archive.read(n) != data for n, data in files.items()):
            raise ValueError("Windows archive verification failed")
    checksum = digest(path)
    sums = directory / "SHA256SUMS.txt"
    sums.write_bytes(f"{checksum}  {path.name}\n".encode("ascii"))
    # A completed cross-platform release also has a Mac line. Keep it intact.
    existing = release / sums.name
    if existing.exists() and sums.read_bytes() in existing.read_bytes().splitlines(keepends=True):
        sums.write_bytes(existing.read_bytes())
    for src in (path, sums):
        dest = release / src.name
        if dest.exists() and digest(dest) != digest(src):
            raise FileExistsError(f"Refusing to overwrite different release: {dest}")
    for src in (path, sums):
        if not (release / src.name).exists():
            src.rename(release / src.name)
    print(f"{release / path.name}: {len(files)} files, SHA-256 {checksum}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview", action="store_true", help="Keep a test build separate from the release")
    preview = parser.parse_args().preview
    release = ROOT / "build/p15/preview" if preview else RELEASE
    release.mkdir(parents=True, exist_ok=True)
    with TemporaryDirectory(dir=release) as temp:
        package(Path(temp), release, "-Light-Preview" if preview else "")
