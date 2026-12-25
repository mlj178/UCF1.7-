#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""RF035 死亡隧道：从原版物理 BSP 导出独立碰撞网格（R27，取代渲染三角全并入碰撞）。

数据来源是原版 KNIFE_DOWNTD.DAT 的 Physics WorldTree（文件头 CollisionDataPos 指向），
不是渲染节点。WorldTree 字段布局参考公开的 LithTech Jupiter v85 解析资料 DAT2LTA85
（lokea2/lth_header.py 的 WorldModel 布局）；本脚本只做只读解析与碰撞导出。

收录规则：
  * PhysicsBSP：物理表面 Flags 带 SOLID(bit0) 的面；NONEXISTENT 的装饰面不收。
  * WorldModel0：两张 knife_downtd_21 表面（半透明滑道外壳，原版两张都是 SOLID）全部收。
  * Sky1100 / CSubGravityZone13 / CNullObject0：辅助对象，不是地图碰撞，不收。
输出：RGB 已变换到与 work/unity/input/rf035_mesh*.bin 同一套 Unity 坐标（米）。
二进制 RFCOL1：6 字节魔数 + u32 三角数 + 每个三角 9 个 float32（三顶点 xyz）。
"""
import argparse
import collections
import hashlib
import json
import math
import struct
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
DEFAULT_DAT = ROOT / 'work' / 'extracted' / 'raw' / 'KNIFE_DOWNTD.DAT'
SCALE = 0.01
CX = 26.000244140625
MINY = -10000.0
CZ = -25.9996337890625
MAGIC = b'RFCOL1'
EXPECT_TRIS = 3278

FLAG_NAMES = {1: 'SOLID', 2: 'NONEXISTENT', 4: 'INVISIBLE', 16: 'SKY', 0x1000: 'GOURAUDSHADE',
              0x2000: 'LIGHTMAP', 0x100000: 'PHYSICSBLOCKER', 0x400000: 'VISBLOCKER',
              0x1000000: 'RECEIVELIGHT', 0x2000000: 'RECEIVESHADOWS', 0x4000000: 'RECEIVESUNLIGHT'}


def sha256(data):
    return hashlib.sha256(data).hexdigest()


class PhysicsWorld:
    r"""只读 WorldTree：文件头 60B 后是 WorldInfo，再后是物理 WorldTree。"""
    def __init__(self, data):
        self.d = data
        self.pos = 0

    def take(self, fmt):
        vals = struct.unpack_from('<' + fmt, self.d, self.pos)
        self.pos += struct.calcsize('<' + fmt)
        return vals

    def one(self, fmt):
        return self.take(fmt)[0]

    def rstr(self):
        n = self.one('H')
        s = self.d[self.pos:self.pos + n].decode('utf-8', errors='ignore')
        self.pos += n
        return s

    def read(self):
        hdr = self.take('15I')
        self.version = hdr[0]
        self.header = hdr
        if self.version != 85:
            raise RuntimeError('unsupported DAT version %r' % self.version)
        # WorldInfo：info string + extents min/max + world offset（3 vec3）
        _s = self.one('I'); self.pos += _s; self.pos += 36
        root_min = self.take('3f'); root_max = self.take('3f')
        sub_nodes = self.one('I'); terrain_depth = self.one('I')
        self.pos += (sub_nodes + 7) // 8
        wm_count = self.one('I')
        wms = []
        for _ in range(wm_count):
            wm = {'dummy': self.one('I'), 'flags': self.one('I'), 'name': self.rstr()}
            dims = self.take('10I')
            (wm['pts'], wm['planes'], wm['surfs'], wm['portals'], wm['polies'], wm['leaves'],
             wm['pverts'], wm['vislist'], wm['leaf_list'], wm['nodes']) = dims
            wm['bbox_min'] = self.take('3f'); wm['bbox_max'] = self.take('3f'); wm['trans'] = self.take('3f')
            tsz = self.one('I'); self.one('I')
            wm['tex'] = [x.decode('utf-8', errors='ignore').replace('\\', '/') for x in self.d[self.pos:self.pos + tsz].split(b'\x00') if x]
            self.pos += tsz
            wm['vcounts'] = list(self.d[self.pos:self.pos + wm['polies']]); self.pos += wm['polies']
            wm['planes_data'] = []
            for _pi in range(wm['planes']):
                nx, ny, nz, dist = self.take('4f'); wm['planes_data'].append((nx, ny, nz, dist))
            wm['surfaces'] = []
            for _si in range(wm['surfs']):
                flags, texidx, texflags = self.take('IHH')
                wm['surfaces'].append({'flags': flags, 'tex': texidx, 'texflags': texflags})
            wm['polys'] = []
            for vc in wm['vcounts']:
                si, pi = self.take('2I'); idx = list(self.take('%dI' % vc))
                wm['polys'].append((si, pi, idx))
            self.pos += wm['nodes'] * 14
            wm['points'] = [self.take('3f') for _ in range(wm['pts'])]
            self.one('i'); self.one('I')          # root_node_index, sections
            wms.append(wm)
        self.wms = wms


def to_unity(p):
    return ((p[0] - CX) * SCALE, (p[1] - MINY) * SCALE, (p[2] - CZ) * SCALE)


def newell(pts):
    nx = ny = nz = 0.0
    for i in range(len(pts)):
        a = pts[i]; b = pts[(i + 1) % len(pts)]
        nx += (a[1] - b[1]) * (a[2] + b[2])
        ny += (a[2] - b[2]) * (a[0] + b[0])
        nz += (a[0] - b[0]) * (a[1] + b[1])
    return nx, ny, nz


def triangulate_polygon(raw_pts, where):
    r"""凸多边形直接扇形；若出现凹角则投影后耳切。BSP 物理面通常是凸面。"""
    pts = []
    for p in raw_pts:
        if not pts or max(abs(p[k] - pts[-1][k]) for k in range(3)) > 1e-9:
            pts.append(p)
    if len(pts) > 1 and max(abs(pts[0][k] - pts[-1][k]) for k in range(3)) <= 1e-9:
        pts.pop()
    n = len(pts)
    if n < 3:
        return []
    nrm = newell(pts)
    if math.sqrt(sum(v * v for v in nrm)) < 1e-9:
        return []
    # 凸性：所有相邻边叉积在 Newell 法线上同号。
    convex = True
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        u = [b[k] - a[k] for k in range(3)]; v = [c[k] - b[k] for k in range(3)]
        cr = [u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0]]
        if sum(cr[k] * nrm[k] for k in range(3)) < -1e-7:
            convex = False; break
    if convex:
        return [(0, i, i + 1) for i in range(1, n - 1)]
    # 凹多边形：丢掉法线最大的轴投影到二维耳切。
    drop = max(range(3), key=lambda k: abs(nrm[k]))
    keep = [k for k in range(3) if k != drop]
    p2 = [(p[keep[0]], p[keep[1]]) for p in pts]
    area2 = sum(p2[i][0] * p2[(i + 1) % n][1] - p2[(i + 1) % n][0] * p2[i][1] for i in range(n))
    sign = 1.0 if area2 > 0 else -1.0
    def cross(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    def inside(p, a, b, c):
        return sign * cross(a, b, p) >= -1e-9 and sign * cross(b, c, p) >= -1e-9 and sign * cross(c, a, p) >= -1e-9
    rem = list(range(n)); out = []
    while len(rem) > 3:
        found = False
        for ri, i in enumerate(rem):
            ia, ib, ic = rem[ri - 1], i, rem[(ri + 1) % len(rem)]
            if sign * cross(p2[ia], p2[ib], p2[ic]) <= 1e-9:
                continue
            if any(inside(p2[j], p2[ia], p2[ib], p2[ic]) for j in rem if j not in (ia, ib, ic)):
                continue
            out.append((ia, ib, ic)); rem.pop(ri); found = True; break
        if not found:
            raise RuntimeError('ear clipping failed at %s' % where)
    out.append(tuple(rem))
    return out


def export(dat_path):
    data = Path(dat_path).read_bytes()
    world = PhysicsWorld(data); world.read()
    by_name = {w['name']: w for w in world.wms}
    chosen = [('PhysicsBSP', by_name['PhysicsBSP']), ('WorldModel0', by_name['WorldModel0'])]
    tris = []
    rows = []
    for wname, wm in chosen:
        per = collections.OrderedDict()
        for poly_i, (si, pi, idx) in enumerate(wm['polys']):
            s = wm['surfaces'][si]
            if not (s['flags'] & 1):
                continue                      # 只收 SOLID；NONEXISTENT 等装饰/灯光面不进碰撞
            tpts = [to_unity(wm['points'][j]) for j in idx]
            local = triangulate_polygon(tpts, '%s poly%d surf%d' % (wname, poly_i, si))
            key = (si, wm['tex'][s['tex']] if s['tex'] < len(wm['tex']) else '?')
            row = per.setdefault(key, {'surface': si, 'texture': key[1], 'flags': '0x%08X' % s['flags'],
                                       'texflags': '0x%04X' % s['texflags'], 'polygons': 0, 'triangles': 0})
            for a, b, c in local:
                tris.append((tpts[a], tpts[b], tpts[c])); row['triangles'] += 1
            row['polygons'] += 1
        rows.extend([dict(source=wname, **r) for r in per.values()])
    if len(tris) != EXPECT_TRIS:
        raise RuntimeError('collision triangle count %d != expected %d' % (len(tris), EXPECT_TRIS))
    return data, tris, rows


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--dat', type=Path, default=DEFAULT_DAT)
    ap.add_argument('--out-bin', type=Path, default=ROOT / 'work' / 'unity' / 'input' / 'rf035_collision.bin')
    ap.add_argument('--out-report', type=Path, default=ROOT / 'work' / 'geometry' / 'physics_collision_report.json')
    a = ap.parse_args()
    data, tris, rows = export(a.dat)
    buf = bytearray(MAGIC); buf += struct.pack('<I', len(tris))
    for tri in tris:
        for p in tri:
            buf += struct.pack('<3f', *p)
    a.out_bin.parent.mkdir(parents=True, exist_ok=True); a.out_bin.write_bytes(bytes(buf))
    rep = {'generator': 'code/extract/export_collision_rf035.py', 'source_dat_sha256': sha256(data),
           'dat_bytes': len(data), 'magic': MAGIC.decode(), 'triangles': len(tris), 'vertices': len(tris) * 3,
           'bin_bytes': len(buf), 'bin_sha256': sha256(bytes(buf)), 'coordinate_space': 'Unity world, scale 0.01',
           'rules': 'PhysicsBSP: Flags&SOLID; WorldModel0 (_21): all SOLID; auxiliary sky/gravity/null omitted',
           'by_source': rows}
    a.out_report.parent.mkdir(parents=True, exist_ok=True)
    a.out_report.write_text(json.dumps(rep, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print('DAT', len(data), sha256(data)[:16])
    for r in rows:
        print('%-13s surf%-2d %-24s flags=%s texflags=%s polys=%3d tris=%4d' % (r['source'], r['surface'], r['texture'].split('/')[-1], r['flags'], r['texflags'], r['polygons'], r['triangles']))
    print('TOTAL triangles', len(tris), 'bytes', len(buf), 'sha256', sha256(bytes(buf)))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
