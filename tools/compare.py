"""Compare two installed WC3 editions without writing into either game directory."""
import argparse
import csv
import hashlib
import re
from collections import Counter
from pathlib import Path


def inventory(root):
    result = {}
    for parent, dirs, files in root.walk(on_error=fail):
        for name in dirs + files:
            path = parent / name
            key = path.relative_to(root).as_posix()
            if path.is_symlink() or path.is_junction():
                raise ValueError(f"Refusing to follow a link: {path}")
            if path.is_dir():
                result[key + "/"] = ("", "")
                continue
            before = path.stat()
            with path.open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            after = path.stat()
            if (before.st_size, before.st_mtime_ns) != (after.st_size, after.st_mtime_ns):
                raise RuntimeError(f"File changed during scan: {path}")
            result[key] = (before.st_size, digest)
    return result


def fail(exc):
    raise exc


def status(left, right):
    if left is None:
        return "steam_only"
    if right is None:
        return "gog_only"
    return "identical" if left == right else "different"


def compare(gog, steam, out):
    keys = sorted(gog.keys() | steam.keys())
    counts = Counter()
    with (out / "inventory.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["path", "type", "status", "gog_bytes", "gog_sha256",
                         "steam_bytes", "steam_sha256"])
        for key in keys:
            state = status(gog.get(key), steam.get(key))
            kind = "dir" if key.endswith("/") else "file"
            counts[kind, state] += 1
            writer.writerow([key, kind, state,
                             *gog.get(key, ("", "")), *steam.get(key, ("", ""))])
    print("Directory and file totals:", dict(counts))


STAMP = rb"(\d{2}:\d{2}:\d{2},\d{3})"
HEADER = re.compile(rb"(?m)^(\d+)\n" + STAMP + rb"[ \t]+-->[ \t]+" + STAMP + rb"[ \t]*$")


def parse_srt(raw):
    # Keep legacy text as bytes. A failed UTF-8 check must never erase a character.
    raw = raw.removeprefix(b"\xef\xbb\xbf").replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    matches = list(HEADER.finditer(raw))
    if not matches or len(matches) != raw.count(b"-->") or raw[:matches[0].start()].strip():
        raise ValueError("Unexpected SRT structure")
    timeline, texts, non_utf8, empty = [], [], [], []
    for index, match in enumerate(matches):
        number, start, end = match.groups()
        stop = matches[index + 1].start() if index + 1 < len(matches) else len(raw)
        text = raw[match.end():stop].strip()
        timeline.append((number, start, end))
        texts.append(text)
        if not text:
            empty.append(number.decode())
        try:
            text.decode("utf-8")
        except UnicodeDecodeError:
            non_utf8.append(number.decode())
    return timeline, texts, empty, non_utf8


def audit_srt(roots, scans, out):
    # Compare both movie sets in both stores by filename. Identical files are parsed once.
    variants = [(i, f"Kilrathi_Saga/Master_FMVs_{quality}/subtitles/")
                for i in range(2) for quality in ("Source", "Upscaled")]
    names = sorted({key[len(prefix):] for i, prefix in variants for key in scans[i]
                    if key.startswith(prefix) and key.lower().endswith(".srt")})
    counts = Counter()
    with (out / "subtitles.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["name", "copies", "distinct_sha256", "same_timeline", "same_text",
                         "reference", "cues", "nonempty", "empty_ids", "non_utf8_ids"])
        for name in names:
            copies = [(i, prefix + name) for i, prefix in variants if prefix + name in scans[i]]
            parsed = {}
            for i, key in copies:
                digest = scans[i][key][1]
                if digest not in parsed:
                    raw = (roots[i] / key).read_bytes()
                    if hashlib.sha256(raw).hexdigest() != digest:
                        raise RuntimeError(f"Subtitle changed after scan: {key}")
                    try:
                        parsed[digest] = parse_srt(raw)
                    except ValueError as exc:
                        raise ValueError(f"{key}: {exc}") from exc
            timeline, texts, empty, invalid = next(iter(parsed.values()))
            complete = len(copies) == len(variants)
            same_times = complete and all(p[0] == timeline for p in parsed.values())
            same_text = complete and all(p[1] == texts for p in parsed.values())
            i, key = copies[0]
            ref = ("GOG", "Steam")[i] + "/" + key
            writer.writerow([name, len(copies), len(parsed), same_times, same_text, ref,
                             len(timeline), len(timeline) - len(empty), " ".join(empty), " ".join(invalid)])
            counts["identical" if complete and len(parsed) == 1 else "review"] += 1
    print("Subtitle groups:", dict(counts))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gog", required=True, type=Path)
    parser.add_argument("--steam", required=True, type=Path)
    parser.add_argument("--out", default=Path(__file__).resolve().parents[1] / "reports", type=Path)
    args = parser.parse_args()
    roots = [args.gog.resolve(strict=True), args.steam.resolve(strict=True)]
    out = args.out.resolve()
    if roots[0].samefile(roots[1]):
        parser.error("The two installation directories must be different")
    for root in roots:
        if not (root / "Kilrathi_Saga" / "WC3W.EXE").is_file():
            parser.error(f"Expected the 30th Anniversary Edition root: {root}")
        if out.is_relative_to(root):
            parser.error("Output must be outside both game directories")
    out.mkdir(parents=True, exist_ok=True)
    scans = []
    for label, root in zip(("GOG", "Steam"), roots):
        print(f"Scanning {label} ...", flush=True)
        scans.append(inventory(root))
    compare(*scans, out)
    audit_srt(roots, scans, out)
    print(f"Results: {out}")


if __name__ == "__main__":
    main()
