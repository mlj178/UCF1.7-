#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""Embed the original CF(2) lobby title icon for 飓风危城 (Nano30_Storm).

Source: D:\Program Files\CF(2)\rez\rf192.rez!UI/MapIcon/LobbyMap438.BIN
44,343 bytes; Zstandard payload of 203x75 BGRA pixels. MAP.CFT row _id=439
registers it as _MapLobbyIcon=UI/MapIcon/LobbyMap438.png for nano30_storm.dat.

The original bytes are decoded with Pillow raw-mode BGRA to upright RGBA, then
rows are reversed only for Unity Texture2D.SetPixels bottom-up storage. This
generator writes only the C header; it creates no preview image or document.
"""
import hashlib
import struct
import sys
from pathlib import Path
from PIL import Image
import zstandard as zstd

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[2]
UCF = ROOT.parent.parent / "ucf_mod"
ARCHIVE = Path(r"D:\Program Files\CF(2)\rez\rf192.rez")
ENTRY = "UI/MapIcon/LobbyMap438.BIN"
RAW_SIZE = 44343
RAW_SHA256 = "bfee65f4e034fb4beb0162d4a85140392e61bbd57ea19bc829e04f41ac69632e"


def main():
    sys.path.insert(0, str(ROOT / "code" / "extract"))
    import rez_compat
    _header, _dirs, files = rez_compat.parse_archive(ARCHIVE)
    ent = next(f for f in files if f["path"] == ENTRY)
    assert ent["size"] == RAW_SIZE, ent["size"]
    with ARCHIVE.open("rb") as fp:
        fp.seek(ent["data_offset"])
        blob = fp.read(ent["size"])
    assert len(blob) == RAW_SIZE and hashlib.sha256(blob).hexdigest() == RAW_SHA256
    w, h, channels, _ = struct.unpack_from("<4I", blob, 0)
    assert (w, h, channels) == (203, 75, 4), (w, h, channels)
    raw = zstd.ZstdDecompressor().decompress(blob[16:], max_output_size=w*h*channels)
    assert len(raw) == w*h*4 and raw[3::4] == b"\xff" * (w*h)
    im = Image.frombytes("RGBA", (w, h), raw, "raw", "BGRA", 0, 1)
    px = list(im.get_flattened_data())
    rows = [px[y*w:(y+1)*w] for y in range(h)]
    flat = [c for row in reversed(rows) for p in row for c in p]
    assert len(flat) == 60900
    out = [
        "/* Auto-generated from original rf192.rez UI/MapIcon/LobbyMap438.BIN (203x75 BGRA, raw SHA256 " + RAW_SHA256 + ").",
        " * Decoded to upright RGBA, then reversed by row for Unity SetPixels bottom-up storage. */",
        "#pragma once",
        "#define STORM_ICON_W 203",
        "#define STORM_ICON_H 75",
        "static const unsigned char g_storm_icon_rgba[60900] = {",
    ]
    for i in range(0, len(flat), 32):
        out.append(",".join(str(x) for x in flat[i:i+32]) + ",")
    out.append("};")
    text = "\n".join(out) + "\n"
    target = UCF / "src" / "storm_icon_rgba.h"
    target.write_text(text, encoding="ascii")
    print("generated", len(flat), "bytes header", len(text), "dims", w, h, "sha256", hashlib.sha256(target.read_bytes()).hexdigest())


if __name__ == "__main__":
    main()
