#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 RF205 需要的 LithTech DTX 贴图转换为 PNG，并生成占位图和贴图报告。"""
import argparse
import json
import struct
from pathlib import Path
from PIL import Image, ImageDraw

MISSING_MAP2 = [
    ('ALPHA', 'map2/ALPHA.dtx'),
    ('dust2_1x4', 'map2/advertis/dust2_1x4.dtx'),
    ('dust2_4x3', 'map2/advertis/dust2_4x3.dtx'),
    ('italy_obj_box_001-1', 'map2/italy_obj_box_001-1.dtx'),
    ('sbox_01', 'map2/sbox_01.dtx'),
    ('sbox_02', 'map2/sbox_02.dtx'),
    ('tboxtop', 'map2/tboxtop.dtx'),
]


def read_dtx_header(data: bytes):
    if len(data) < 32:
        raise ValueError('DTX too small')
    cursor = 0
    first = struct.unpack_from('<i', data, 0)[0]
    supported = (-2, -3, -5)
    if first == 0 and len(data) >= 36 and struct.unpack_from('<i', data, 4)[0] in supported:
        version = struct.unpack_from('<i', data, 4)[0]
        cursor = 8
    elif first in supported:
        version = first
        cursor = 4
    else:
        raise ValueError('unsupported DTX version: %d' % first)
    width = struct.unpack_from('<H', data, cursor)[0]; cursor += 2
    height = struct.unpack_from('<H', data, cursor)[0]; cursor += 2
    mipmaps = struct.unpack_from('<H', data, cursor)[0]; cursor += 2
    cursor += 2  # section count
    flags = struct.unpack_from('<I', data, cursor)[0]; cursor += 4
    cursor += 4  # user flags
    texture_group = data[cursor]; cursor += 1
    mipmaps_to_use = data[cursor]; cursor += 1
    bpp = data[cursor]; cursor += 1
    cursor += 1  # mipmap offset
    cursor += 1  # mipmap texture coord offset
    cursor += 1  # texture priority
    cursor += 4  # detail texture scale
    cursor += 2  # detail texture angle
    if version in (-3, -5):
        cursor += 128
    return {
        'version': version, 'width': width, 'height': height, 'mipmaps': mipmaps,
        'flags': flags, 'texture_group': texture_group, 'mipmaps_to_use': mipmaps_to_use,
        'bpp': bpp, 'data_offset': cursor,
    }


def rgb565(c):
    r = ((c >> 11) & 0x1f) * 255 // 31
    g = ((c >> 5) & 0x3f) * 255 // 63
    b = (c & 0x1f) * 255 // 31
    return r, g, b


def decode_dxt_color_block(block, allow_alpha):
    c0, c1 = struct.unpack_from('<HH', block, 0)
    bits = struct.unpack_from('<I', block, 4)[0]
    r0, g0, b0 = rgb565(c0)
    r1, g1, b1 = rgb565(c1)
    palette = [None] * 4
    palette[0] = (r0, g0, b0, 255)
    palette[1] = (r1, g1, b1, 255)
    if c0 > c1 or not allow_alpha:
        palette[2] = ((2 * r0 + r1) // 3, (2 * g0 + g1) // 3, (2 * b0 + b1) // 3, 255)
        palette[3] = ((r0 + 2 * r1) // 3, (g0 + 2 * g1) // 3, (b0 + 2 * b1) // 3, 255)
    else:
        palette[2] = ((r0 + r1) // 2, (g0 + g1) // 2, (b0 + b1) // 2, 255)
        palette[3] = (0, 0, 0, 0)
    out = []
    for i in range(16):
        out.append(palette[(bits >> (2 * i)) & 3])
    return out


def decode_dxt1(data: bytes, w: int, h: int):
    rgba = bytearray(w * h * 4)
    bw = (w + 3) // 4
    bh = (h + 3) // 4
    off = 0
    for by in range(bh):
        for bx in range(bw):
            block = data[off:off + 8]; off += 8
            pixels = decode_dxt_color_block(block, True)
            for py in range(4):
                yy = by * 4 + py
                if yy >= h:
                    continue
                for px in range(4):
                    xx = bx * 4 + px
                    if xx >= w:
                        continue
                    r, g, b, a = pixels[py * 4 + px]
                    idx = (yy * w + xx) * 4
                    rgba[idx:idx + 4] = bytes((r, g, b, a))
    return Image.frombytes('RGBA', (w, h), bytes(rgba))


def decode_dxt5(data: bytes, w: int, h: int):
    rgba = bytearray(w * h * 4)
    bw = (w + 3) // 4
    bh = (h + 3) // 4
    off = 0
    for by in range(bh):
        for bx in range(bw):
            block = data[off:off + 16]; off += 16
            a0, a1 = block[0], block[1]
            alpha_bits = block[2] | (block[3] << 8) | (block[4] << 16) | (block[5] << 24) | (block[6] << 32) | (block[7] << 40)
            if a0 > a1:
                alphas = [a0, a1] + [((7 - i) * a0 + i * a1) // 7 for i in range(1, 7)]
            else:
                alphas = [a0, a1] + [((5 - i) * a0 + i * a1) // 5 for i in range(1, 5)] + [0, 255]
            color_pixels = decode_dxt_color_block(block[8:16], False)
            for py in range(4):
                yy = by * 4 + py
                if yy >= h:
                    continue
                for px in range(4):
                    xx = bx * 4 + px
                    if xx >= w:
                        continue
                    ci = py * 4 + px
                    ai = (alpha_bits >> (3 * ci)) & 7
                    r, g, b, _ = color_pixels[ci]
                    a = alphas[ai]
                    idx = (yy * w + xx) * 4
                    rgba[idx:idx + 4] = bytes((r, g, b, a))
    return Image.frombytes('RGBA', (w, h), bytes(rgba))


def decode_dtx(data: bytes):
    h = read_dtx_header(data)
    w, ht, off, bpp = h['width'], h['height'], h['data_offset'], h['bpp']
    if h['version'] in (-2, -3) or bpp == 0:
        raise ValueError('palette DTX not supported by this script')
    if bpp == 3:
        n = w * ht * 4
        px = data[off:off + n]
        if len(px) != n:
            raise ValueError('DTX pixel data truncated')
        if h['flags'] == 136:
            img = Image.frombytes('RGBA', (w, ht), px, 'raw', 'RGBA', 0, 1)
        else:
            img = Image.frombytes('RGBA', (w, ht), px, 'raw', 'BGRA', 0, 1)
        return img, h
    if bpp == 4:
        n = ((w + 3) // 4) * ((ht + 3) // 4) * 8
        return decode_dxt1(data[off:off + n], w, ht), h
    if bpp == 6:
        n = ((w + 3) // 4) * ((ht + 3) // 4) * 16
        return decode_dxt5(data[off:off + n], w, ht), h
    raise ValueError('unsupported DTX bpp: %d' % bpp)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('rez_dir', type=Path)
    ap.add_argument('out_dir', type=Path)
    ap.add_argument('--report', type=Path, default=None)
    args = ap.parse_args()
    out_duST = args.out_dir / 'DUST'
    out_sky = args.out_dir / 'Sky'
    out_missing = args.out_dir / 'MISSING_MAP2'
    for d in (out_duST, out_sky, out_missing):
        d.mkdir(parents=True, exist_ok=True)
    records = []
    errors = []
    dust_dir = args.rez_dir / 'MAP8' / 'DUST'
    for p in sorted(dust_dir.glob('*.DTX')):
        try:
            img, h = decode_dtx(p.read_bytes())
            out = out_duST / (p.stem + '.png')
            img.save(out)
            records.append({'name': p.stem, 'kind': 'DUST', 'source': p.name, 'png': str(out), 'width': h['width'], 'height': h['height'], 'format': 'DTX bpp=%d' % h['bpp'], 'status': 'converted'})
        except Exception as exc:
            errors.append({'file': p.name, 'error': str(exc)})
    sky_dir = args.rez_dir / 'TEXFX' / 'SKY'
    for p in sorted(sky_dir.glob('EAGLESKY_*.DTX')):
        try:
            img, h = decode_dtx(p.read_bytes())
            out = out_sky / (p.stem + '.png')
            img.save(out)
            records.append({'name': p.stem, 'kind': 'Sky', 'source': p.name, 'png': str(out), 'width': h['width'], 'height': h['height'], 'format': 'DTX bpp=%d' % h['bpp'], 'status': 'converted'})
        except Exception as exc:
            errors.append({'file': p.name, 'error': str(exc)})
    # 缺失 map2 贴图占位，后续用户测试时再决定是否补源文件。
    for name, norm in MISSING_MAP2:
        img = Image.new('RGBA', (128, 128), (96, 96, 112, 255))
        d = ImageDraw.Draw(img)
        d.rectangle((0, 0, 127, 127), outline=(255, 80, 255, 255), width=3)
        d.line((0, 0, 127, 127), fill=(255, 80, 255, 255), width=1)
        d.line((0, 127, 127, 0), fill=(255, 80, 255, 255), width=1)
        out = out_missing / (name + '.png')
        img.save(out)
        records.append({'name': name, 'kind': 'MISSING_MAP2', 'source': norm + '.dtx', 'png': str(out), 'width': 128, 'height': 128, 'format': 'placeholder PNG', 'status': 'placeholder (source missing, deferred)'})
    report = args.report or (args.out_dir / 'texture_report.md')
    lines = []
    lines.append('# 贴图转换报告')
    lines.append('')
    lines.append('- 已转换 DUST: %d 张；EagleSky: %d 张；缺失 map2 占位: %d 张；错误: %d 个' % (sum(1 for r in records if r['kind'] == 'DUST'), sum(1 for r in records if r['kind'] == 'Sky'), sum(1 for r in records if r['kind'] == 'MISSING_MAP2'), len(errors)))
    lines.append('')
    lines.append('| 分类 | 名称 | 源文件 | 尺寸 | 状态 | 输出 |')
    lines.append('| --- | --- | --- | --- | --- | --- |')
    for r in records:
        lines.append('| %s | `%s` | `%s` | %dx%d | %s | `%s` |' % (r['kind'], r['name'], r['source'], r['width'], r['height'], r['status'], Path(r['png']).name))
    if errors:
        lines.append('')
        lines.append('## 转换错误')
        lines.append('')
        for e in errors:
            lines.append('- `%s`: %s' % (e['file'], e['error']))
    report.write_text('\n'.join(lines) + '\n', encoding='utf-8')
    (args.out_dir / 'texture_map.json').write_text(json.dumps({'records': records, 'errors': errors}, ensure_ascii=False, indent=2), encoding='utf-8')
    print('converted DUST=%d Sky=%d placeholders=%d errors=%d' % (sum(1 for r in records if r['kind']=='DUST'), sum(1 for r in records if r['kind']=='Sky'), sum(1 for r in records if r['kind']=='MISSING_MAP2'), len(errors)))
    return 0 if not errors else 1


if __name__ == '__main__':
    raise SystemExit(main())
