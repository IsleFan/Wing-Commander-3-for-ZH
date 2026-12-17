"""Localize the native Alt+J dialogs in the build copy only."""
import csv
import ctypes
from ctypes import wintypes as w
import re

from stage_ship import ROOT, OUT

TABLE = ROOT / "translations/zh-TW/controllers.tsv"
RESOURCE = "joystick_config.rc"
SOURCE = ROOT / "references/wc3enh/wc3w_en"
FIELD = re.compile(r'^(\s*(IDS_\w+|(?:DEF)?PUSHBUTTON|GROUPBOX|CONTROL|[CLR]TEXT|CAPTION)\s+)"((?:[^"\r\n]|"")*)"', re.M)
BUTTONS = {"B1", "B2", "B3", "X1", "X2"}


def translations():
    with TABLE.open(encoding="utf-8-sig") as f:
        reader = csv.reader(f, delimiter="\t")
        next(reader)
        result = {}
        for key, value in reader:
            if key in result or not value.strip() or '"' in value or len(value) >= 64:
                raise ValueError(f"Check controller text: {key}")
            result[key] = value
        return result


def localize(out):
    table = translations()
    used = set()

    def replace(m):
        _, kind, text = m.groups()
        key = kind if kind.startswith("IDS_") else text
        if key in BUTTONS or not re.search(r'[a-zA-Z]', key):
            return m[0]
        used.add(key)
        return m[1] + '"' + table[key] + '"'

    source = (SOURCE / RESOURCE).read_text(encoding="utf16")
    result = FIELD.sub(replace, source)
    if unused := table.keys() - used:
        raise ValueError(f"Unused controller text: {unused}")
    result = result.replace('FONT 8, "MS Shell Dlg", 400, 0, 0x1',
                            'FONT 9, "Microsoft JhengHei UI", 400, 0, 0x88')
    (out / RESOURCE).write_text(result, encoding="utf16")
    print(f"Controller Setup: {len(used)} labels and actions")


def verify(dll):
    # Read PE resources without running WC3W or the patch's entry point.
    kernel = ctypes.WinDLL("kernel32", use_last_error=True)
    user = ctypes.WinDLL("user32", use_last_error=True)
    load = kernel.LoadLibraryExW
    load.argtypes, load.restype = [w.LPCWSTR, w.HANDLE, w.DWORD], w.HMODULE
    kernel.FreeLibrary.argtypes = [w.HMODULE]
    user.LoadStringW.argtypes = [w.HMODULE, w.UINT, w.LPWSTR, ctypes.c_int]
    module = load(str(dll.resolve()), None, 0x22)
    if not module:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        defines = (SOURCE / "resource.h").read_text(encoding="cp1252")
        ids = dict(re.findall(r'#define\s+(IDS_\w+)\s+(\d+)', defines))
        data = dll.read_bytes()
        buf = ctypes.create_unicode_buffer(64)
        for key, text in translations().items():
            if key.startswith("IDS_"):
                if not user.LoadStringW(module, int(ids[key]), buf, 64) or buf.value != text:
                    raise ValueError(f"Unexpected string resource {key}")
            elif (text+"\0").encode("utf-16-le") not in data:
                raise ValueError(f"Missing dialog caption: {key}")
        print("Controller dialog text and string resources OK")
    finally:
        kernel.FreeLibrary(module)


if __name__ == "__main__":
    verify(OUT / "src/wc3en.dll")
