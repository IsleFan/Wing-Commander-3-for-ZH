"""Check P1 text against the generated runtime tables, without publishing game text."""
from collections import Counter
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]


def audit(src):
    # Keys are JSON-escaped string literals in each generated C++ header.
    def keys(file, prefix):
        rows = (src / file).read_text(encoding="utf8").splitlines()
        return {json.JSONDecoder().raw_decode(row.lstrip()[len(prefix):])[0]
                for row in rows if row.lstrip().startswith(prefix+'"')}

    hud = keys("FlightTable.h", "{Group::Hud, ")
    nav = keys("FlightTable.h", "{Group::Nav, ")
    radio = keys("FlightTable.h", "{Group::Radio, ")
    text = {"titl": keys("ShipTable.h", "{"), "brf": keys("BriefingTable.h", "{Role::Body, "),
            "look": keys("JumpTable.h", "{"), "prof": radio, "asks": hud & radio,
            "cock34": hud, "dmg16": hud, "text40": nav, "obj32": nav & hud, "misn": nav & hud}
    found, excluded, missing = Counter(), [], []
    with (ROOT / "build/p1/candidates.jsonl").open(encoding="utf8") as file:
        for row in map(json.loads, file):
            kind, en = row["kind"], row["en"]
            if kind == "misn" and re.fullmatch(r"(misn|sc_)\w+", en):
                excluded.append(row["id"])
                continue
            parts = [en] if kind in ("titl","look","brf") else [
                " ".join(line.lower().split()) for line in en.split("\n")]
            if all(key in text[kind] for key in parts):
                found[kind] += 1
            else:
                missing.append(row["id"])
    report = {"matched": dict(found), "technical": excluded, "missing": missing}
    path = ROOT / "build/p9"
    path.mkdir(parents=True, exist_ok=True)
    (path / "coverage.json").write_text(json.dumps(report, indent=2)+"\n", encoding="utf8")
    print(f"UI audit: {sum(found.values())} matched, {len(excluded)} IDs excluded, {len(missing)} missing")
    if missing or set(found) != set(text):
        raise ValueError("Incomplete UI table coverage. See build/p9/coverage.json")


if __name__ == "__main__":
    audit(ROOT / "build/p3/src")
