#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Composite BuildSettings scene roster for independently installed map patches.

Each map patch contributes one scene path. The roster is always rebuilt from the
pristine 12-scene UCF 1.7.1 globalgamemanagers plus currently enabled contributions.
This avoids one map patch overwriting another map's roster entry.
"""
from __future__ import annotations
import hashlib
import struct
from pathlib import Path


def sha_bytes(b: bytes) -> str:
    return hashlib.sha256(b).hexdigest()


def parse_bs(raw: bytes):
    cnt = struct.unpack_from('<i', raw, 0)[0]
    p = 4
    strings = []
    for _ in range(cnt):
        ln = struct.unpack_from('<i', raw, p)[0]; p += 4
        strings.append(raw[p:p + ln].decode('utf-8')); p += ln
        p += (-p) % 4
    return cnt, strings, p, raw[p:]


def compose(orig_bytes: bytes, scene_paths) -> bytes:
    """Return deterministic globalgamemanagers bytes with original order + appended paths."""
    import UnityPy
    env = UnityPy.load(orig_bytes)
    sf = next(v for v in env.files.values() if hasattr(v, 'objects'))
    bs = next((o for o in sf.objects.values() if o.type.name == 'BuildSettings'), None)
    if bs is None:
        raise RuntimeError('roster source has no BuildSettings')
    raw = bs.get_raw_data()
    cnt, strings, p, tail = parse_bs(raw)
    if cnt < 12 or strings[:12] == []:
        raise RuntimeError('unexpected baseline BuildSettings')
    new = bytearray(struct.pack('<i', cnt + len(scene_paths)))
    new += raw[4:p]
    for s in scene_paths:
        b = s.encode('utf-8')
        new += struct.pack('<i', len(b)) + b
        new += b'\x00' * ((-(len(b) + 4)) % 4)
    new += tail
    bs.set_raw_data(bytes(new))
    return bytes(sf.save())


def compose_contributions(orig_bytes: bytes, contributions) -> bytes:
    """contributions: iterable of (order, scene_path). Order ascending is append order."""
    ordered = sorted([(int(o), str(s)) for o, s in contributions], key=lambda x: (x[0], x[1]))
    return compose(orig_bytes, [s for _, s in ordered])


def all_known_hashes(orig_bytes: bytes, contributions) -> dict:
    """Hash map for pristine + every subset, for conflict classification and safe rollback."""
    ordered = sorted([(int(o), str(s)) for o, s in contributions], key=lambda x: (x[0], x[1]))
    out = {}
    n = len(ordered)
    for mask in range(1 << n):
        paths = [ordered[i][1] for i in range(n) if mask & (1 << i)]
        b = compose(orig_bytes, paths)
        out[sha_bytes(b)] = paths
    return out
