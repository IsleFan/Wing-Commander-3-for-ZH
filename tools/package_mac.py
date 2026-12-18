"""Combine the private Actions helper with the tested Beta 1 patch, entirely locally."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import struct

BUILD = Path(__file__).resolve().parents[1] / "build"
RELEASE = BUILD / "release"
WINDOWS = RELEASE / "WC3-ZH-Beta-1-Windows.zip"
MAC = RELEASE / "WC3-ZH-Beta-1-Mac-AppleSilicon-CrossOver.zip"
HELPER = BUILD / "mac-arm64/MacHelper.zip"
EXEC = "WC3-ZH.app/Contents/MacOS/WC3-ZH"


def require(condition, name):
    if not condition:
        raise ValueError(f"Beta verification failed: {name}")


def checksum(path):
    return sha256(path.read_bytes()).hexdigest()


def main():
    manifest = (BUILD / "p10/launcher.tsv").read_bytes()
    expected = sha256(manifest).hexdigest()
    patch = {"Patch/" + name: digest for kind, name, digest in
             (line.split("\t") for line in manifest.decode().splitlines()) if kind == "patch"}
    require(len(patch) == 377, "patch size")
    # Reuse the Windows ZIP already exercised on GOG and Steam. No game directory scan.
    require(checksum(WINDOWS) == "80a18e26679fdde57689972c1c9c9a2678d91d27a10286e2e347d22594f7fae8",
            "Windows Beta 1 archive")
    readme = (BUILD.parent / "reports/mac-beta-readme.txt").read_bytes().replace(b"\r\n", b"\n")
    with ZipFile(HELPER) as app, ZipFile(WINDOWS) as pc:
        binary = app.read(EXEC)
        require(struct.unpack_from("<II", binary) == (0xfeedfacf, 0x0100000c), "Mach-O arm64")
        require(expected.encode("ascii") in binary, "app manifest binding")
        require(set(app.namelist()) == {EXEC, "WC3-ZH.app/", "WC3-ZH.app/Contents/",
                "WC3-ZH.app/Contents/Info.plist", "WC3-ZH.app/Contents/MacOS/",
                "WC3-ZH.app/Contents/_CodeSignature/", "WC3-ZH.app/Contents/_CodeSignature/CodeResources"},
                "app contents")
        require(set(pc.namelist()) == set(patch) | {"README.txt", "WC3-ZH.exe"}, "PC contents")
        require(manifest in pc.read("WC3-ZH.exe"), "Windows manifest binding")
        temporary = MAC.with_suffix(".tmp")
        with ZipFile(temporary, "w", compression=ZIP_DEFLATED) as out:
            for entry in app.infolist():
                out.writestr(entry, app.read(entry))
            out.writestr("Files.tsv", manifest)
            out.writestr("README.txt", readme)
            for name in patch:
                out.writestr(name, pc.read(name))
    with ZipFile(temporary) as test, ZipFile(HELPER) as app:
        require(test.testzip() is None, "CRC")
        require(test.read("Files.tsv") == manifest and test.read("README.txt") == readme, "metadata")
        for name in app.namelist():
            require(test.read(name) == app.read(name), name)
        require(test.getinfo(EXEC).external_attr >> 16 == 0o100755, "executable mode")
        for name, digest in patch.items():
            require(sha256(test.read(name)).hexdigest() == digest, name)
    temporary.replace(MAC)
    hashes = "".join(f"{checksum(path)}  {path.name}\n" for path in (WINDOWS, MAC))
    (RELEASE / "SHA256SUMS.txt").write_text(hashes, encoding="ascii", newline="\n")
    print(hashes, end="")


if __name__ == "__main__":
    main()
