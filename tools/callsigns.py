"""Check callsign punctuation in the ship and opening translations."""
import csv
from functools import lru_cache
from pathlib import Path
import re


@lru_cache(maxsize=1)
def callsigns():
    glossary = Path(__file__).resolve().parents[1] / "translations/zh-TW/glossary.tsv"
    names = {}
    with glossary.open(encoding="utf-8-sig", newline="") as file:
        for row in csv.DictReader(file, delimiter="\t"):
            if "呼號" in row["用法"]:
                zh = row["正體中文"]
                if not re.fullmatch(r"「[^「」\r\n]+」", zh):
                    raise ValueError(f"Invalid callsign in glossary: {zh}")
                names[row["英文"]] = zh
    return names


def check_callsigns(english, translation):
    # The corresponding English line disambiguates most ordinary Chinese nouns.
    for name, quoted in callsigns().items():
        if not re.search(rf"\b{re.escape(name)}\b", english, re.IGNORECASE):
            continue
        bare = quoted[1:-1]
        if (quoted not in translation or bare in translation.replace(quoted, "")
                or "「" + quoted in translation or quoted + "」" in translation):
            raise ValueError(f"Expected {quoted} in {english!r}, got {translation!r}")
