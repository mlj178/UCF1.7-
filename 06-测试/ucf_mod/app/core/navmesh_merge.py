# -*- coding: utf-8 -*-
r"""把 navedit.txt 的补块焊进 navmesh.bin（定稿用，离线）。

规则和插件 src/ed_nmrect.c 的 nr_merge_all / nr_tsplit 一致：

1. 底座的顶点、三角形原样保留；
2. 每块补块按自己的高度表铺格点，顶点按 0.02 m 焊接；
3. 格心如果已经被现有三角形盖住（0.35 m 高差内），这一格跳过，不叠两层；
4. 每格切两个三角形，对角线的长短决定方向（和插件一样，绕序跟着底座）；
5. 全部焊完做一次 T 型接点劈分：某条边中间压着别的顶点，就插一个重心、
   按边界扇形切成多个三角形，保证共享边的索引成对（A* 才会认成相邻）。

只处理 add 行。cut 行 2026-12-14 起已废弃，读到只计数，不参与合并。
"""

import json
import math
import os
import struct

WELD = 0.02          # 焊接容差（米），和 NMR_WELD 一致
WELD2 = WELD * WELD
FIT_TOL = 0.35       # 格心与已有面的高差容差（米）
ON_SEG_TOL = 0.025   # T 型接点的判据（米）
VMAX = 4095          # A* 顶点索引 12 位
MAGIC = b"UCFN"


# ---------- navmesh.bin（UCFN v2） -----------------------------------------

def read_ucfn(path):
    r"""返回 (verts, tris, meta)。verts 是 [(x,y,z)]，tris 是 [(a,b,c)]。"""
    with open(path, "rb") as f:
        raw = f.read()
    if raw[:4] != MAGIC:
        raise ValueError("不是 UCFN v2：%s" % path)
    ver, jl, nv, nt = struct.unpack_from("<IIII", raw, 4)
    if ver != 2:
        raise ValueError("UCFN 版本不对（%d）：%s" % (ver, path))
    off = 20 + jl
    verts = [struct.unpack_from("<3f", raw, off + i * 12) for i in range(nv)]
    off2 = off + nv * 12
    tris = [struct.unpack_from("<3I", raw, off2 + i * 12) for i in range(nt)]
    try:
        meta = json.loads(raw[20:20 + jl].decode("utf-8", "replace"))
    except ValueError:
        meta = {}
    return verts, tris, meta


def write_ucfn(path, verts, tris, meta=None):
    if not verts or not tris:
        raise ValueError("空面不能写")
    if len(verts) > VMAX:
        raise ValueError("顶点 %d 超过上限 %d" % (len(verts), VMAX))
    js = json.dumps(meta or {}, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    buf = bytearray()
    buf += MAGIC
    buf += struct.pack("<IIII", 2, len(js), len(verts), len(tris))
    buf += js
    for v in verts:
        buf += struct.pack("<3f", *v)
    for t in tris:
        buf += struct.pack("<3I", *t)
    tmp = path + ".tmp"
    with open(tmp, "wb") as f:
        f.write(buf)
    os.replace(tmp, path)


# ---------- navedit.txt -----------------------------------------------------

def parse_navedit(path):
    r"""返回 (rects, cut_count)。rect = a/yaw/w/d/nx/nz/h。"""
    rects, cur, cuts = [], None, 0
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        for line in f:
            s = line.strip()
            if not s or s.startswith("#"):
                continue
            if s.startswith("add "):
                a = s.split()
                cur = {
                    "id": int(a[1]),
                    "a": (float(a[2]), float(a[3]), float(a[4])),
                    "yaw": float(a[5]),
                    "w": float(a[6]), "d": float(a[7]),
                    "nx": int(a[9]), "nz": int(a[10]),
                    "h": {},
                }
                rects.append(cur)
            elif s.startswith("h ") and cur is not None:
                a = s.split()
                cur["h"][int(a[2])] = [float(x) for x in a[3:]]
            elif s.startswith("cut "):
                cuts += 1
    out = []
    for r in rects:
        if len(r["h"]) != r["nz"] + 1:
            raise ValueError("补块 %d 高度表不全" % r["id"])
        rows = []
        for j in range(r["nz"] + 1):
            row = r["h"].get(j)
            if row is None or len(row) != r["nx"] + 1:
                raise ValueError("补块 %d 第 %d 行高度不对" % (r["id"], j))
            rows.append(row)
        r["rows"] = rows
        out.append(r)
    return out, cuts


# ---------- 几何 -------------------------------------------------------------

def _sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def _dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def _basis(yaw):
    r = math.radians(yaw)
    return ((math.sin(r), 0.0, math.cos(r)),
            (math.cos(r), 0.0, -math.sin(r)))


class _Buf(object):
    def __init__(self):
        self.v = []
        self.t = []
        self.grid = {}

    def _cell(self, p):
        c = 1.0
        return (int(math.floor(p[0] / c)), int(math.floor(p[2] / c)))

    def add_tri(self, tri):
        self.t.append(tri)
        xs = [self.v[i][0] for i in tri]
        zs = [self.v[i][2] for i in tri]
        for gx in range(int(math.floor(min(xs))), int(math.floor(max(xs))) + 1):
            for gz in range(int(math.floor(min(zs))), int(math.floor(max(zs))) + 1):
                self.grid.setdefault((gx, gz), []).append(len(self.t) - 1)

    def covered(self, x, y, z):
        c = 1.0
        for gx in (int(math.floor(x / c)) - 1, int(math.floor(x / c)), int(math.floor(x / c)) + 1):
            for gz in (int(math.floor(z / c)) - 1, int(math.floor(z / c)), int(math.floor(z / c)) + 1):
                for ti in self.grid.get((gx, gz), ()):
                    a, b, cc = self.t[ti]
                    ax, az = self.v[a][0], self.v[a][2]
                    bx, bz = self.v[b][0], self.v[b][2]
                    cx, cz = self.v[cc][0], self.v[cc][2]
                    d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
                    if abs(d) < 1e-6:
                        continue
                    l1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / d
                    l2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / d
                    l3 = 1.0 - l1 - l2
                    if l1 < 0.001 or l2 < 0.001 or l3 < 0.001:
                        continue
                    py = (l1 * self.v[a][1] + l2 * self.v[b][1] + l3 * self.v[cc][1])
                    if abs(py - y) <= FIT_TOL:
                        return True
        return False


def _weld(buf, p):
    gx = int(math.floor(p[0] / WELD))
    gy = int(math.floor(p[1] / WELD))
    gz = int(math.floor(p[2] / WELD))
    best = -1
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for i in buf.grid.get((gx + dx, gy + dy, gz + dz), ()):
                    if best >= 0 and i >= best:
                        continue
                    d = _dot(_sub(buf.v[i], p), _sub(buf.v[i], p))
                    if d <= WELD2:
                        best = i
    if best >= 0:
        return best
    if len(buf.v) >= VMAX:
        raise ValueError("补块焊进去以后顶点超过 %d，整批不合并" % VMAX)
    idx = len(buf.v)
    buf.v.append(p)
    buf.grid.setdefault((gx, gy, gz), []).append(idx)
    return idx


def _vlen2(a):
    return _dot(a, a)


def merge(base_verts, base_tris, rects):
    r"""返回 (verts, tris, stats)。stats 里给块数、顶点、三角、跳过格数。"""
    buf = _Buf()
    buf.v = [tuple(v) for v in base_verts]
    for i, p in enumerate(buf.v):
        buf.grid.setdefault((int(math.floor(p[0] / WELD)),
                             int(math.floor(p[1] / WELD)),
                             int(math.floor(p[2] / WELD))), []).append(i)
    for tri in base_tris:
        buf.add_tri(tuple(tri))
    skipped = 0
    for r in rects:
        u, v = _basis(r["yaw"])
        nx, nz = r["nx"], r["nz"]
        cw, cd = r["w"] / nx, r["d"] / nz
        idx = {}
        for j in range(nz + 1):
            for i in range(nx + 1):
                p = (r["a"][0] + u[0] * i * cw + v[0] * j * cd,
                     r["rows"][j][i],
                     r["a"][2] + u[2] * i * cw + v[2] * j * cd)
                idx[(i, j)] = _weld(buf, p)
        for j in range(nz):
            for i in range(nx):
                i00 = idx[(i, j)]
                i10 = idx[(i + 1, j)]
                i01 = idx[(i, j + 1)]
                i11 = idx[(i + 1, j + 1)]
                c = (sum(buf.v[k][0] for k in (i00, i10, i01, i11)) / 4.0,
                     sum(buf.v[k][1] for k in (i00, i10, i01, i11)) / 4.0,
                     sum(buf.v[k][2] for k in (i00, i10, i01, i11)) / 4.0)
                if buf.covered(c[0], c[1], c[2]):
                    skipped += 1
                    continue
                d1 = _vlen2(_sub(buf.v[i00], buf.v[i11]))
                d2 = _vlen2(_sub(buf.v[i10], buf.v[i01]))
                if d1 <= d2:
                    buf.add_tri((i00, i01, i11))
                    buf.add_tri((i00, i11, i10))
                else:
                    buf.add_tri((i00, i01, i10))
                    buf.add_tri((i10, i01, i11))
    _tsplit(buf)
    stats = {"rects": len(rects), "verts": len(buf.v), "tris": len(buf.t), "skipped": skipped}
    return buf.v, buf.t, stats


def _on_seg(p, a, b):
    d = _sub(b, a)
    L = _dot(d, d)
    if L < 1e-8:
        return None
    t = _dot(_sub(p, a), d) / L
    if t <= 0.002 or t >= 0.998:
        return None
    c = (a[0] + d[0] * t, a[1] + d[1] * t, a[2] + d[2] * t)
    if _dot(_sub(p, c), _sub(p, c)) > ON_SEG_TOL * ON_SEG_TOL:
        return None
    return t


def _edge_pts(V, ia, ib):
    a, b = V[ia], V[ib]
    lo = (min(a[0], b[0]) - ON_SEG_TOL, min(a[1], b[1]) - ON_SEG_TOL,
          min(a[2], b[2]) - ON_SEG_TOL)
    hi = (max(a[0], b[0]) + ON_SEG_TOL, max(a[1], b[1]) + ON_SEG_TOL,
          max(a[2], b[2]) + ON_SEG_TOL)
    hits = []
    for k, p in enumerate(V):
        if k == ia or k == ib:
            continue
        if p[0] < lo[0] or p[0] > hi[0] or p[1] < lo[1] or p[1] > hi[1] or \
                p[2] < lo[2] or p[2] > hi[2]:
            continue
        t = _on_seg(p, a, b)
        if t is not None:
            hits.append((t, k))
    hits.sort()
    return [k for _t, k in hits]


def _degenerate(V, a, b, c):
    ux, uy, uz = V[b][0] - V[a][0], V[b][1] - V[a][1], V[b][2] - V[a][2]
    vx, vy, vz = V[c][0] - V[a][0], V[c][1] - V[a][1], V[c][2] - V[a][2]
    return abs(uy * vx - ux * vy) + abs(uz * vx - ux * vz) + abs(uy * vz - uz * vy) < 1e-7


def _tsplit(buf):
    V = list(buf.v)
    out_t = []
    for tri in buf.t:
        a, b, c = tri
        bd = [a]
        bd += _edge_pts(V, a, b)
        bd.append(b)
        bd += _edge_pts(V, b, c)
        bd.append(c)
        bd += _edge_pts(V, c, a)
        if len(bd) == 3:
            if not _degenerate(V, a, b, c):
                out_t.append((a, b, c))
            continue
        if len(V) >= VMAX:
            raise ValueError("T 型接点劈分后顶点超过 %d" % VMAX)
        ct = len(V)
        V.append(((V[a][0] + V[b][0] + V[c][0]) / 3.0,
                  (V[a][1] + V[b][1] + V[c][1]) / 3.0,
                  (V[a][2] + V[b][2] + V[c][2]) / 3.0))
        for i in range(len(bd) - 1):
            if not _degenerate(V, ct, bd[i], bd[i + 1]):
                out_t.append((ct, bd[i], bd[i + 1]))
    buf.v = V
    buf.t = out_t


def merge_files(bin_path, navedit_path, meta=None):
    r"""读 bin + navedit，合并后返回 (verts, tris, stats)，不写盘。"""
    base_v, base_t, _m = ([], [], {})
    if bin_path and os.path.isfile(bin_path):
        base_v, base_t, _m = read_ucfn(bin_path)
    rects, cuts = parse_navedit(navedit_path)
    if not rects:
        raise ValueError("navedit 里没有补块")
    v, t, stats = merge(base_v, base_t, rects)
    if meta is not None:
        stats = dict(stats)
        stats["cuts_ignored"] = cuts
        stats["base_verts"] = len(base_v)
        stats["base_tris"] = len(base_t)
    return v, t, stats
