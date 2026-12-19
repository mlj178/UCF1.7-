#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""给 globalgamemanagers 的 BuildSettings 追加第 13 个场景（12 -> 13）。"""
import argparse
import struct
from pathlib import Path
import UnityPy


def parse_bs(raw):
    cnt = struct.unpack_from('<i', raw, 0)[0]
    p = 4; strings = []
    for _ in range(cnt):
        l = struct.unpack_from('<i', raw, p)[0]; p += 4
        strings.append(raw[p:p + l].decode('utf-8')); p += l
        p += (-p) % 4
    return cnt, strings, p, raw[p:]


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--in-file', type=Path, required=True)
    ap.add_argument('--out-file', type=Path, required=True)
    ap.add_argument('--scene-path', default='Assets/Scenes/TeamDeath/Desert205.unity')
    args = ap.parse_args()
    env = UnityPy.load(str(args.in_file))
    sf = None
    for k, v in env.files.items():
        if hasattr(v, 'objects'):
            sf = v; break
    if sf is None:
        raise RuntimeError('no serialized file')
    bs = None
    for pid, o in sf.objects.items():
        if o.type.name == 'BuildSettings':
            bs = o; break
    if bs is None:
        raise RuntimeError('BuildSettings not found')
    raw = bs.get_raw_data()
    cnt, strings, p, tail = parse_bs(raw)
    print('original scenes:', cnt, strings)
    if args.scene_path in strings:
        raise RuntimeError('scene path already present')
    # 新 raw: 新 count + 原有字符串区 + 新字符串 + tail
    new = bytearray()
    new += struct.pack('<i', cnt + 1)
    new += raw[4:p]
    sb = args.scene_path.encode('utf-8')
    new += struct.pack('<i', len(sb)) + sb
    new += b'\x00' * ((-(len(sb) + 4)) % 4)
    new += tail
    bs.set_raw_data(bytes(new))
    out = sf.save()
    args.out_file.parent.mkdir(parents=True, exist_ok=True)
    args.out_file.write_bytes(out)
    print('written', args.out_file, 'size', len(out), 'old', args.in_file.stat().st_size, 'bs raw old/new', len(raw), len(new))
    env2 = UnityPy.load(str(args.out_file))
    sf2 = None
    for k, v in env2.files.items():
        if hasattr(v, 'objects'):
            sf2 = v; break
    bs2 = next(o for o in sf2.objects.values() if o.type.name == 'BuildSettings')
    cnt2, strings2, p2, tail2 = parse_bs(bs2.get_raw_data())
    print('reload scenes:', cnt2, strings2[-2:], 'tail same:', tail2 == tail, 'objects', len(sf2.objects))
    if cnt2 != cnt + 1 or strings2[-1] != args.scene_path or tail2 != tail:
        raise RuntimeError('verification failed')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
