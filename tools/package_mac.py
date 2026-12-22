"""Combine the verified Windows patch and signed Apple silicon helper locally."""
import argparse
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED
import plistlib
import struct
from package_windows import VERSION, RELEASE, PDF

BUILD = Path(__file__).resolve().parents[1] / "build"
EXEC = "WC3-ZH.app/Contents/MacOS/WC3-ZH"
ICON = "WC3-ZH.app/Contents/Resources/WC3-ZH.icns"


def require(condition, name):
    if not condition:
        raise ValueError(f"Release verification failed: {name}")


def checksum(path):
    return sha256(path.read_bytes()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--helper", type=Path, required=True, help="MacHelper.zip from the arm64 build")
    parser.add_argument("--release", type=Path, default=RELEASE, help="Folder with the matching Windows release")
    args = parser.parse_args()
    windows = args.release / f"WC3-ZH-{VERSION}-Windows.zip"
    mac = args.release / f"WC3-ZH-{VERSION}-Mac-AppleSilicon-CrossOver.zip"
    manifest = (BUILD / "p12/launcher.tsv").read_bytes()
    expected = sha256(manifest).hexdigest()
    patch = {"Patch/" + name: digest for kind, name, digest in
             (line.split("\t", 2) for line in manifest.decode().splitlines()) if kind == "patch"}
    require(len(patch) == 377, "patch size")
    # Reuse the Windows ZIP already exercised on GOG and Steam. No game directory scan.
    require(expected in (BUILD.parent / "src/mac/Install.swift").read_text(encoding="utf8"),
            "re-pin and rebuild the arm64 helper for this Windows manifest")
    docs = {"01_使用說明與新增功能.pdf": (PDF / "銀河飛將III_使用說明與新增功能_Mac.pdf").read_bytes()}
    for dest, src in (("README.txt","mac-readme.txt"), ("新增功能.txt","mac-features.txt")):
        text = (BUILD.parent / "reports" / src).read_text(encoding="utf-8-sig")
        require(VERSION in text.splitlines()[0], src)
        docs[dest] = text.encode("utf8")
    with ZipFile(args.helper) as app, ZipFile(windows) as pc:
        binary = app.read(EXEC)
        info = plistlib.loads(app.read("WC3-ZH.app/Contents/Info.plist"))
        require(info["CFBundleShortVersionString"] == VERSION and info["CFBundleExecutable"] == "WC3-ZH", "app version")
        require(struct.unpack_from("<II", binary) == (0xfeedfacf, 0x0100000c), "Mach-O arm64")
        require(expected.encode("ascii") in binary, "app manifest binding")
        require(set(app.namelist()) == {EXEC, "WC3-ZH.app/", "WC3-ZH.app/Contents/",
                "WC3-ZH.app/Contents/Info.plist", "WC3-ZH.app/Contents/MacOS/",
                "WC3-ZH.app/Contents/Resources/", ICON,
                "WC3-ZH.app/Contents/_CodeSignature/", "WC3-ZH.app/Contents/_CodeSignature/CodeResources"},
                "app contents")
        require(app.read(ICON) == (BUILD.parent / "src/mac/WC3-ZH.icns").read_bytes(), "app icon")
        docs["02_操作速查卡.pdf"] = pc.read("02_操作速查卡.pdf")
        require(set(pc.namelist()) == set(patch) | set(docs) | {"WC3-ZH.exe"}, "PC contents")
        require(manifest in pc.read("WC3-ZH.exe"), "Windows manifest binding")
        temporary = mac.with_suffix(".tmp")
        with ZipFile(temporary, "w", compression=ZIP_DEFLATED) as out:
            for entry in app.infolist():
                out.writestr(entry, app.read(entry))
            # Use a stable timestamp for all non-bundle files.
            stamp = pc.getinfo("WC3-ZH.exe").date_time
            for name, data in {"Files.tsv": manifest, **docs}.items():
                out.writestr(ZipInfo(name,stamp), data, compress_type=ZIP_DEFLATED)
            for name in patch:
                out.writestr(ZipInfo(name,stamp), pc.read(name), compress_type=ZIP_DEFLATED)
    with ZipFile(temporary) as test, ZipFile(args.helper) as app:
        require(test.testzip() is None, "CRC")
        require(test.read("Files.tsv") == manifest and all(test.read(n)==data for n,data in docs.items()), "metadata")
        for name in app.namelist():
            require(test.read(name) == app.read(name), name)
        require(test.getinfo(EXEC).external_attr >> 16 == 0o100755, "executable mode")
        for name, digest in patch.items():
            require(sha256(test.read(name)).hexdigest() == digest, name)
    if mac.exists():
        require(checksum(mac) == checksum(temporary), "refusing to overwrite a different Mac release")
        temporary.unlink()
    else:
        temporary.rename(mac)
    hashes = "".join(f"{checksum(path)}  {path.name}\n" for path in (windows, mac))
    (args.release / "SHA256SUMS.txt").write_text(hashes, encoding="ascii", newline="\n")
    print(hashes, end="")


if __name__ == "__main__":
    main()
