"""Flight comms in the four mission discs and names in the object archive."""
import re

from phase1 import inspect_iff, load_modules, verify
from stage_ship import GAME

# In this release PROF, MISN and COCK precede the large MOVE entries.
DISCS = {
    "CD1MISS": (16, "e102e20dc6f9cd26a275968426dbb8ac5e220c385f9c796f4194c7d3aa7e7002"),
    "CD2MISS": (20, "f56aa89079416655fbd72e8b0d3ffad27a1dab3661d0534d2c09a1600b32aaff"),
    "CD3MISS": (17, "ebd742cccf41fe031e7aeafa1f756ab81e37c8fd6372ed3b8c2da0123ae76477"),
    "CD4MISS": (45, "9be8466e39efcd3bf00881b54734fa83a4ccfa8cefafddc123e13f449a4b885b"),
}
OBJECTS = "f065753c6d28a53f0bfaa94c74227a64706b73e50082e674460213220c38629e"


def read_blocks(name, digest, indices):
    import tre, lzwx, rp
    path = GAME / (name + ".TRE")
    verify(path, digest)
    data, records, *_ = tre.read_tre(path)
    offsets = sorted(offset for offset, _ in records) + [len(data)]
    ends = dict(zip(offsets, offsets[1:]))
    for i in indices:
        offset, flags = records[i]
        mode, size = divmod(flags, 1 << 30)
        block = {0: bytes, 2: lzwx.lzw, 3: rp.refpack}[mode](data[offset:ends[offset]])
        if len(block) != size:
            raise ValueError(f"Invalid {name} #{i} length")
        yield i, block


def extra_sources():
    load_modules()
    import iffx, units
    for name, (last, digest) in DISCS.items():
        for i, block in read_blocks(name, digest, range(1, last+1)):
            if block[8:12] not in (b"PROF", b"MISN", b"COCK"):
                raise ValueError(f"Unexpected {name} #{i} type")
            rows = []
            inspect_iff(block, name, i, rows)
            for r in rows:
                # Like the loose THRAKATC profile, this record tags all languages MSGS.
                if name == "CD4MISS" and i == 25 and r["path"] in ((0,1,5), (0,1,6)):
                    continue
                if not re.fullmatch(r"(misn|sc_)\w+", r["en"]):
                    yield r["id"], (r["kind"], r["en"])

    # All REAL/OBJT/GUNS and REAL/OBJT/MISL name records in the checked file.
    objects = (22, 86, 105, 126, 127, 163, 164, 185, 186, 190, 191, 192, 238, 247,
               256, 257, 258, 261, 269, 270, 297, 306, 308, 309, 310, 311, 320, 326,
               340, 372, 392, 397, 398, 410, 413, 414, 423)
    for i, block in read_blocks("OBJECTS", OBJECTS, objects):
        tree = iffx.parse(block)
        body, = (node.body for path, node in units.walk(tree) if node.tag == b"DATA"
                 and units.parent_chain(tree, path) in (["REAL", "OBJT", "GUNS"],
                                                        ["REAL", "OBJT", "MISL"]))
        if len(body) != 35:
            raise ValueError(f"Unexpected weapon name field in OBJECTS #{i}")
        yield f"OBJECTS/{i}", ("weapon", body[:15].split(b"\0")[0].decode("ascii"))
