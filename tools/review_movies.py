"""Compare cue timing and reading speed against a previous translation revision."""
import argparse
import csv
from io import BytesIO
from pathlib import Path
import subprocess
from zipfile import ZipFile

from compare import parse_srt
from font_preview import seconds

ROOT = Path(__file__).resolve().parents[1]
SUBS = Path("translations/zh-TW/subtitles")
SUFFIX = ".zh-TW.srt"


def read(data):
    timeline, texts, blank, invalid = parse_srt(data)
    if blank or invalid:
        raise ValueError("Expected nonempty UTF-8 captions")
    for (_, start, end), raw in zip(timeline, texts, strict=True):
        start_ms, end_ms = round(seconds(start) * 1000), round(seconds(end) * 1000)
        text = raw.decode()
        rate = sum(c.isalnum() for c in text) * 1000 / (end_ms - start_ms)
        yield start_ms, end_ms, text, rate


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("revision", help="Commit before the proofreading pass")
    args = parser.parse_args()
    commit = subprocess.check_output(
        ["git", "rev-parse", "--verify", "--end-of-options", args.revision + "^{commit}"],
        cwd=ROOT, text=True).strip()
    archive = subprocess.check_output(
        ["git", "archive", "--format=zip", commit, SUBS.as_posix()], cwd=ROOT)
    with ZipFile(BytesIO(archive)) as files:
        baseline = {Path(p).name: list(read(files.read(p))) for p in files.namelist()
                    if p.endswith(SUFFIX)}
    current = {p.name: list(read(p.read_bytes())) for p in (ROOT / SUBS).glob("*" + SUFFIX)}
    if baseline.keys() != current.keys():
        raise ValueError("Movie inventory changed. Compare revisions with the same films.")
    changes = []
    for name in sorted(current):
        if len(current[name]) != len(baseline[name]):
            raise ValueError(f"{name} was recut. Review the new cue boundaries manually.")
        for i, (old, new) in enumerate(zip(baseline[name], current[name], strict=True), 1):
            if old != new:
                changes.append((name.removesuffix(SUFFIX), i, new[0] - old[0], new[1] - old[1],
                                round(old[3], 3), round(new[3], 3), old[2], new[2]))
    report = ROOT / "build/p10/changes.csv"
    report.parent.mkdir(parents=True, exist_ok=True)
    with report.open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(["影片", "序號", "起點差毫秒", "終點差毫秒", "原每秒字數", "新每秒字數", "原譯", "修訂"])
        writer.writerows(changes)
    for label, films in ((commit[:10], baseline), ("Working tree", current)):
        rates = [cue[3] for film in films.values() for cue in film]
        print(f"{label}: {len(films)} films, {len(rates)} cues, max {max(rates):.3f}/s, "
              f"{sum(r >= 7 for r in rates)} >= 7/s, {sum(r >= 7.5 for r in rates)} >= 7.5/s")
    print(f"Changed: {len({row[0] for row in changes})} films, {len(changes)} cues, "
          f"{sum(r[6] != r[7] for r in changes)} texts, {sum(r[2] != 0 for r in changes)} starts, "
          f"{sum(r[3] > 0 for r in changes)} extended, {sum(r[3] < 0 for r in changes)} shortened")
    print(report)


if __name__ == "__main__":
    main()
