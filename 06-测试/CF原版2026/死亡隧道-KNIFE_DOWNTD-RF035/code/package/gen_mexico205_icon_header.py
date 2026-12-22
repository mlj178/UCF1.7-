#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Decode LobbyMap12.BIN from the original CF archive into an upright PNG and a Unity header.

The original LobbyMap pixel bytes are stored as B,G,R,A. Pillow raw-mode BGRA
converts those bytes to upright RGBA for the reference PNG. Unity SetPixels
wants bottom-up rows, so the RGBA bytes are reversed by row only. RGB values
are not swapped a second time. The former RGBA reader turned warm red into blue.
"""
import hashlib
import json
import struct
from pathlib import Path
from PIL import Image
import zstandard as zstd

ROOT = Path(__file__).resolve().parents[2]
UCF = ROOT.parent.parent / 'ucf_mod'
BIN = ROOT / 'work/extracted/rez_ui_mapicon/LobbyMap12.BIN'
META = BIN.with_suffix('.json')
PNG = ROOT / 'work/reference/rez_mapicon/LobbyMap12_沙漠灰.png'


def main():
    blob = BIN.read_bytes()
    w, h, channels, _ = struct.unpack_from('<4I', blob, 0)
    assert (w, h, channels) == (203, 75, 4), (w, h, channels)
    raw = zstd.ZstdDecompressor().decompress(blob[16:], max_output_size=w*h*channels)
    assert len(raw) == w*h*4 and raw[3::4] == b'\xff' * (w*h)
    im = Image.frombytes('RGBA', (w, h), raw, 'raw', 'BGRA', 0, 1)
    PNG.parent.mkdir(parents=True, exist_ok=True)
    im.save(PNG)
    px = list(im.get_flattened_data())
    rows = [px[y*w:(y+1)*w] for y in range(h)]
    flat = [c for row in reversed(rows) for p in row for c in p]
    assert len(flat) == w*h*4
    out = ['/* Auto-generated from original LobbyMap12.BIN (stored BGRA) converted to upright RGBA, then reversed by row for Unity SetPixels. */', '#pragma once', '#define MEXICO205_ICON_W %d' % w, '#define MEXICO205_ICON_H %d' % h, 'static const unsigned char g_mexico205_icon_rgba[%d] = {' % len(flat)]
    for i in range(0, len(flat), 32):
        out.append(','.join(str(x) for x in flat[i:i+32]) + ',')
    out.append('};')
    text = '\n'.join(out) + '\n'
    (UCF / 'src/mexico205_icon_rgba.h').write_text(text, encoding='ascii')
    (ROOT / 'work/reference/mexico205_icon_rgba.h').write_text(text, encoding='ascii')
    meta = json.loads(META.read_text(encoding='utf-8'))
    meta.update(stored_order='BGRA', png_order='RGBA', png_sha256=hashlib.sha256(PNG.read_bytes()).hexdigest(), png='work/reference/rez_mapicon/LobbyMap12_沙漠灰.png', rgb_mean=[round(sum(flat[c::4])/(w*h), 2) for c in range(3)])
    META.write_text(json.dumps(meta, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('generated', len(flat), 'bytes header', len(text), 'dims', w, h, 'png_sha256', meta['png_sha256'])


if __name__ == '__main__':
    main()
