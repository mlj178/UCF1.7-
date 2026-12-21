#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""RF035 DTX decoder: plain DTX (bpp 3/4/5/6) and CF LZMA-wrapped textures.
Based on RF205 dtx_to_png.py; adds LZMA unwrap and DXT3 (bpp=5).
"""
import lzma
import struct
from pathlib import Path
from PIL import Image


def unwrap(data: bytes):
    """Return (dtx_bytes, wrapper). Plain DTX starts 00 00 00 00 FB FF FF FF."""
    if len(data) >= 8 and data[:4] == b'\x00\x00\x00\x00' and struct.unpack_from('<i', data, 4)[0] in (-2, -3, -5):
        return data, 'plain'
    # CF compressed texture: bare LZMA1 stream with known uncompressed size.
    dec = lzma.decompress(data, format=lzma.FORMAT_ALONE)
    if len(dec) < 164 or dec[:4] != b'\x00\x00\x00\x00':
        raise ValueError('LZMA payload is not a DTX header')
    return dec, 'lzma'


def read_header(data: bytes):
    if len(data) < 32:
        raise ValueError('DTX too small')
    first = struct.unpack_from('<i', data, 0)[0]
    supported = (-2, -3, -5)
    cur = 0
    if first == 0 and len(data) >= 36 and struct.unpack_from('<i', data, 4)[0] in supported:
        ver = struct.unpack_from('<i', data, 4)[0]; cur = 8
    elif first in supported:
        ver = first; cur = 4
    else:
        raise ValueError('unsupported DTX version: %d' % first)
    w, h, mips, nsec = struct.unpack_from('<4H', data, cur); cur += 8
    flags, userflags = struct.unpack_from('<2I', data, cur); cur += 8
    group, use_mips, bpp, mip_off, mip_coord_off, priority = struct.unpack_from('<6B', data, cur); cur += 6
    cur += 4 + 2
    if ver in (-3, -5):
        cur += 128
    return {'version': ver, 'width': w, 'height': h, 'mipmaps': mips, 'flags': flags, 'bpp': bpp,
            'mipmaps_to_use': use_mips, 'data_offset': cur}


def rgb565(c):
    return (((c >> 11) & 31) * 255 // 31, ((c >> 5) & 63) * 255 // 63, (c & 31) * 255 // 31)


def color_block(block, allow_alpha):
    c0, c1 = struct.unpack_from('<HH', block, 0)
    bits = struct.unpack_from('<I', block, 4)[0]
    r0, g0, b0 = rgb565(c0); r1, g1, b1 = rgb565(c1)
    p = [(r0, g0, b0, 255), (r1, g1, b1, 255)]
    if c0 > c1 or not allow_alpha:
        p += [((2*r0+r1)//3, (2*g0+g1)//3, (2*b0+b1)//3, 255),
              ((r0+2*r1)//3, (g0+2*g1)//3, (b0+2*b1)//3, 255)]
    else:
        p += [((r0+r1)//2, (g0+g1)//2, (b0+b1)//2, 255), (0, 0, 0, 0)]
    return [p[(bits >> (2*i)) & 3] for i in range(16)]


def decode_dxt1(data, off, w, h):
    rgba = bytearray(w*h*4); bw = (w+3)//4; bh = (h+3)//4
    for by in range(bh):
        for bx in range(bw):
            block = data[off:off+8]; off += 8
            pixels = color_block(block, True)
            for py in range(4):
                yy = by*4+py
                if yy >= h: continue
                for px in range(4):
                    xx = bx*4+px
                    if xx >= w: continue
                    i = (yy*w+xx)*4; rgba[i:i+4] = bytes(pixels[py*4+px])
    return Image.frombytes('RGBA', (w, h), bytes(rgba))


def decode_dxt3(data, off, w, h):
    rgba = bytearray(w*h*4); bw = (w+3)//4; bh = (h+3)//4
    for by in range(bh):
        for bx in range(bw):
            block = data[off:off+16]; off += 16
            abits = int.from_bytes(block[:8], 'little')
            pixels = color_block(block[8:16], False)
            for py in range(4):
                yy = by*4+py
                if yy >= h: continue
                for px in range(4):
                    xx = bx*4+px
                    if xx >= w: continue
                    ci = py*4+px
                    r, g, b, _ = pixels[ci]
                    a = ((abits >> (4*ci)) & 15) * 17
                    i = (yy*w+xx)*4; rgba[i:i+4] = bytes((r, g, b, a))
    return Image.frombytes('RGBA', (w, h), bytes(rgba))


def decode_dxt5(data, off, w, h):
    rgba = bytearray(w*h*4); bw = (w+3)//4; bh = (h+3)//4
    for by in range(bh):
        for bx in range(bw):
            block = data[off:off+16]; off += 16
            a0, a1 = block[0], block[1]
            abits = int.from_bytes(block[2:8], 'little')
            if a0 > a1:
                alphas = [a0, a1] + [((7-i)*a0 + i*a1)//7 for i in range(1, 7)]
            else:
                alphas = [a0, a1] + [((5-i)*a0 + i*a1)//5 for i in range(1, 5)] + [0, 255]
            pixels = color_block(block[8:16], False)
            for py in range(4):
                yy = by*4+py
                if yy >= h: continue
                for px in range(4):
                    xx = bx*4+px
                    if xx >= w: continue
                    ci = py*4+px
                    r, g, b, _ = pixels[ci]
                    a = alphas[(abits >> (3*ci)) & 7]
                    i = (yy*w+xx)*4; rgba[i:i+4] = bytes((r, g, b, a))
    return Image.frombytes('RGBA', (w, h), bytes(rgba))


def decode_bytes(raw: bytes):
    data, wrapper = unwrap(raw)
    h = read_header(data)
    w, ht, off, bpp = h['width'], h['height'], h['data_offset'], h['bpp']
    if bpp == 3:
        n = w*ht*4
        if len(data) < off+n: raise ValueError('RGBA data truncated')
        px = data[off:off+n]
        # DTX flags!=136 stores 32-bit pixels as BGRA (same rule as RF205 dtx_to_png).
        # R1 wrongly decoded NClear sky as RGBA, swapping R/B and turning blue sky orange.
        order = 'RGBA' if h['flags'] == 136 else 'BGRA'
        img = Image.frombytes('RGBA', (w, ht), px, 'raw', order, 0, 1)
    elif bpp == 4:
        img = decode_dxt1(data, off, w, ht)
    elif bpp == 5:
        img = decode_dxt3(data, off, w, ht)
    elif bpp == 6:
        img = decode_dxt5(data, off, w, ht)
    else:
        raise ValueError('unsupported bpp %d' % bpp)
    h['wrapper'] = wrapper; h['decoded_bytes'] = len(data)
    return img, h


def decode_file(path: Path):
    raw = path.read_bytes()
    img, h = decode_bytes(raw)
    rec = dict(h); rec['raw_bytes'] = len(raw); rec['sha256'] = __import__('hashlib').sha256(raw).hexdigest()
    return img, rec
