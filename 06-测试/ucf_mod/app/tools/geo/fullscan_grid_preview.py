#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""fullscan_grid_preview.py - 全自动扫描预览的“平整格网版”（只读对比）

视频方案是扫描可站立面再连成网。原始碰撞烘焙面（unity_level9_low.navmesh）
三角大小不一、含大量斜坡和近乎垂直的面，直接给人机用会出问题（2026-12-07 实测）：
  * 36.5% 三角 >10°，p90 44°，最大 89°
  * 三角面积 CV 2.95，228 个 <0.1 m²，96 个 >20 m²
  * 74 个连通块，主块只占 48%

这里按“可用的面网”重新生成一版预览：
  1) 只取水平面（<= flat-ang）和受控坡道（<= ramp-ang，楼梯/坡道）；
  2) 统一 cell 米格网，每格一个高度；水平格四角同高，三角形水平；
  3) 坡道格按原始坡面取四角高度，保留真实上下层连接；
  4) 角点 0.20 m 内合并，让水平面与坡道接上；
  5) 小碎块清理（< min-tris 个三角的连通块丢掉）；
  6) 生成质量门槛：坡度、主块占比、连通块数、三角中位面积不合格就报错。

只写 --out / 统计 json / 对比 png，不碰 edit/navmesh.bin、map.json、final/。
"""
import argparse
import json
import math
import os
import struct
import sys
import time
from collections import defaultdict, deque

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fullscan_preview as F


def tri_geom(v, a, b, c):
    ax, ay, az = v[a * 3:a * 3 + 3]
    bx, by, bz = v[b * 3:b * 3 + 3]
    cx, cy, cz = v[c * 3:c * 3 + 3]
    ux, uy, uz = bx - ax, by - ay, bz - az
    wx, wy, wz = cx - ax, cy - ay, cz - az
    nx, ny, nz = uy * wz - uz * wy, uz * wx - ux * wz, ux * wy - uy * wx
    ln = math.sqrt(nx * nx + ny * ny + nz * nz)
    if ln < 1e-9:
        return None
    nyu = ny / ln
    if nyu < 0:
        nx, ny, nz, nyu = -nx, -ny, -nz, -nyu
    return {
        "a": (ax, ay, az), "b": (bx, by, bz), "c": (cx, cy, cz),
        "n": (nx / ln, ny / ln, nz / ln), "ang": math.degrees(math.acos(max(-1.0, min(1.0, nyu)))),
        "area": 0.5 * ln,
    }


def bary(x, z, ax, az, bx, bz, cx, cz):
    den = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
    if abs(den) < 1e-12:
        return None
    w1 = ((bz - cz) * (x - cx) + (cx - bx) * (z - cz)) / den
    w2 = ((cz - az) * (x - cx) + (ax - cx) * (z - cz)) / den
    w3 = 1 - w1 - w2
    if w1 < -1e-6 or w2 < -1e-6 or w3 < -1e-6:
        return None
    return w1, w2, w3


def plane_h(g, x, z):
    ax, ay, az = g["a"]
    nx, ny, nz = g["n"]
    return ay - (nx * (x - ax) + nz * (z - az)) / ny


def median(a):
    a = sorted(a)
    return a[len(a) // 2]


def raster(v, idx, cell, ny_min, y_max, clip=None, pad=0.0):
    """把三角形按格心采样成 {(ix,iz): [(h, angle, geom)]}。

    clip = [x0,z0,x1,z1] 时只收重心在框内（外扩 pad）的三角形。
    """
    cells = defaultdict(list)
    for t in range(len(idx) // 3):
        a, b, c = idx[t * 3:t * 3 + 3]
        g = tri_geom(v, a, b, c)
        if g is None or g["n"][1] < ny_min:
            continue
        ax, ay, az = g["a"]
        bx, by, bz = g["b"]
        cx, cy, cz = g["c"]
        if max(ay, by, cy) > y_max:
            continue
        if clip is not None:
            mx, mz = (ax + bx + cx) / 3.0, (az + bz + cz) / 3.0
            if not (clip[0] - pad <= mx <= clip[2] + pad and clip[1] - pad <= mz <= clip[3] + pad):
                continue
        i0, i1 = int(math.floor(min(ax, bx, cx) / cell)), int(math.floor(max(ax, bx, cx) / cell))
        j0, j1 = int(math.floor(min(az, bz, cz) / cell)), int(math.floor(max(az, bz, cz) / cell))
        for ix in range(i0, i1 + 1):
            for iz in range(j0, j1 + 1):
                x, z = (ix + 0.5) * cell, (iz + 0.5) * cell
                w = bary(x, z, ax, az, bx, bz, cx, cz)
                if w is None:
                    continue
                h = w[0] * ay + w[1] * by + w[2] * cy
                cells[(ix, iz)].append((h, g["ang"], g))
    return cells


def components(idx, nv):
    """按共享顶点算连通块：{root: [triangle_index...]}。"""
    parent = list(range(nv))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    for t in range(len(idx) // 3):
        a, b, c = idx[t * 3:t * 3 + 3]
        union(a, b)
        union(b, c)
    out = defaultdict(list)
    for t in range(len(idx) // 3):
        out[find(idx[t * 3])].append(t)
    return out, find


def filter_components(verts, idx, min_tris):
    """丢掉三角数少于 min_tris 的碎块，返回 (verts, idx, kept, dropped)。"""
    nv = len(verts) // 3
    comp, find = components(idx, nv)
    keep_tris = []
    kept = dropped = 0
    for ts in comp.values():
        if len(ts) >= min_tris:
            keep_tris.extend(ts)
            kept += 1
        else:
            dropped += 1
    if not keep_tris:
        return verts, [], kept, dropped
    used = sorted({i for t in keep_tris for i in idx[t * 3:t * 3 + 3]})
    remap = {old: new for new, old in enumerate(used)}
    nv2 = []
    for old in used:
        nv2.extend(verts[old * 3:old * 3 + 3])
    ni = [remap[i] for t in keep_tris for i in idx[t * 3:t * 3 + 3]]
    return nv2, ni, kept, dropped


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True, help="碰撞烘焙面（UCFN v2）")
    ap.add_argument("--out", required=True, help="预览面网输出")
    ap.add_argument("--current", default="", help="当前编辑中的面网，用于参考高度和对比图")
    ap.add_argument("--png", default="", help="俯视对比图输出")
    ap.add_argument("--map", default="", help="地图名")
    ap.add_argument("--cell", type=float, default=2.5, help="格网边长（米）")
    ap.add_argument("--y-max", type=float, default=8.0, help="只收这个高度以下的源面")
    ap.add_argument("--flat-ang", type=float, default=16.0, help="水平面判定（度）")
    ap.add_argument("--ramp-ang", type=float, default=35.0, help="受控坡道最大坡度（度）")
    ap.add_argument("--corner-tol", type=float, default=0.20, help="角点合并容差（米）")
    ap.add_argument("--min-tris", type=int, default=8, help="连通块最少三角数")
    ap.add_argument("--ref-radius", type=int, default=4, help="找当前面网参考高度的格数")
    ap.add_argument("--clip-pad", type=float, default=2.0, help="按当前面网包围盒裁剪，外扩米数")
    ap.add_argument("--stage", choices=("preview", "final"), default="preview",
                    help="preview=只读预览；final=最终候选（仍不安装）")
    args = ap.parse_args()

    src_meta, v, idx = F.load_ucfn(args.src)
    cur = F.load_ucfn(args.current) if args.current and os.path.isfile(args.current) else None
    clip = F.bbox_of(cur[1]) if cur else None
    cells = raster(v, idx, args.cell, math.cos(math.radians(args.ramp_ang)),
                   args.y_max, clip, args.clip_pad)
    ref = raster(cur[1], cur[2], args.cell, -1.0, 99.0) if cur else {}
    refh = {k: median([h for h, _, _ in hs]) for k, hs in ref.items()}

    def nearest_ref(k):
        if k in refh:
            return refh[k]
        q = deque([(k, 0)])
        seen = {k}
        while q:
            (ix, iz), d = q.popleft()
            if d >= args.ref_radius:
                continue
            for nb in ((ix + 1, iz), (ix - 1, iz), (ix, iz + 1), (ix, iz - 1)):
                if nb in seen:
                    continue
                seen.add(nb)
                if nb in refh:
                    return refh[nb]
                q.append((nb, d + 1))
        return None

    # 每格选一个面：优先水平面，没有水平面才用坡道面
    chosen = {}
    skipped_far = 0
    for k, samples in cells.items():
        rf = nearest_ref(k)
        flat = [s for s in samples if s[1] <= args.flat_ang]
        pool = flat if flat else [s for s in samples if s[1] <= args.ramp_ang]
        if not pool:
            continue
        if rf is not None:
            pool.sort(key=lambda s: abs(s[0] - rf))
            h, ang, g = pool[0]
            if abs(h - rf) > 2.5:
                skipped_far += 1
                continue
        else:
            h, ang, g = min(pool, key=lambda s: s[0])
        chosen[k] = (h, ang, g, rf)

    # 角点：水平格四角同高；坡道格按坡面取四角高度并夹到三角高度范围
    corners = defaultdict(list)
    verts = []

    def get_corner(ix, iz, y):
        for old, vid in corners[(ix, iz)]:
            if abs(old - y) <= args.corner_tol:
                return vid
        vid = len(verts) // 3
        verts.extend([ix * args.cell, y, iz * args.cell])
        corners[(ix, iz)].append((y, vid))
        return vid

    vidx = []
    for (ix, iz), (h, ang, g, rf) in chosen.items():
        if ang <= args.flat_ang:
            ys = [h, h, h, h]
        else:
            ys = []
            for cx, cz in ((ix * args.cell, iz * args.cell),
                           ((ix + 1) * args.cell, iz * args.cell),
                           ((ix + 1) * args.cell, (iz + 1) * args.cell),
                           (ix * args.cell, (iz + 1) * args.cell)):
                y = plane_h(g, cx, cz)
                lo = min(g["a"][1], g["b"][1], g["c"][1]) - 0.05
                hi = max(g["a"][1], g["b"][1], g["c"][1]) + 0.05
                y = max(lo, min(hi, y))
                if rf is not None:
                    y = max(rf - 3.0, min(rf + 3.0, y))
                ys.append(y)
        a = get_corner(ix, iz, ys[0])
        b = get_corner(ix + 1, iz, ys[1])
        c = get_corner(ix + 1, iz + 1, ys[2])
        d = get_corner(ix, iz + 1, ys[3])
        if a == b or b == c or c == d or d == a:
            continue
        vidx.extend([a, b, c, a, c, d])

    verts, vidx, kept, dropped = filter_components(verts, vidx, args.min_tris)
    st = F.stats(verts, vidx)
    comp, _ = components(vidx, len(verts) // 3)
    sizes = sorted((len(ts) for ts in comp.values()), reverse=True)
    main_pct = round(sizes[0] * 100.0 / max(1, sum(sizes)), 1) if sizes else 0.0
    st["components"] = len(sizes)
    st["main_pct"] = main_pct

    gates = []
    if st["slope_over10_pct"] > 15.0:
        gates.append("坡度 >10° 占比 %.1f%% > 15%%" % st["slope_over10_pct"])
    if main_pct < 70.0:
        gates.append("主连通块只占 %.1f%% < 70%%" % main_pct)
    if st["components"] > 20:
        gates.append("连通块 %d > 20" % st["components"])
    if not (2.0 <= st["median_tri_m2"] <= 6.0):
        gates.append("三角中位面积 %.2f m² 不在 2~6" % st["median_tri_m2"])

    summary = dict(st, ok=not gates, gates=gates, skipped_far=skipped_far,
                   kept_components=kept, dropped_components=dropped,
                   cell=args.cell, y_max=args.y_max)
    if gates:
        print(json.dumps(summary, ensure_ascii=False))
        raise SystemExit("质量门槛未通过：" + "；".join(gates))

    is_final = args.stage == "final"
    meta = {
        "map": args.map or src_meta.get("map", ""),
        "source": "storm-flatgrid-final" if is_final else "fullscan-grid-preview",
        "stage": "final-candidate" if is_final else "preview",
        "preview": not is_final,
        "method": "horizontal-grid-controlled-ramps",
        "cell": args.cell,
        "flat_angle_deg": args.flat_ang,
        "ramp_max_deg": args.ramp_ang,
        "y_max": args.y_max,
        "component_min_tris": args.min_tris,
        "base": os.path.basename(args.src),
        "verts": st["verts"],
        "tris": st["tris"],
        "area_m2": st["area_m2"],
        "median_tri_m2": st["median_tri_m2"],
        "slope_over10_pct": st["slope_over10_pct"],
        "components": st["components"],
        "main_pct": main_pct,
        "bbox": st["bbox"],
        "y_range": st["y_range"],
        "note": ("final candidate; not installed; do not replace edit/navmesh.bin until approved"
                 if is_final else "preview only; not installed; does not replace edit/navmesh.bin"),
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
    }
    nv, nt = F.write_ucfn(args.out, meta, verts, vidx)
    side = os.path.splitext(args.out)[0] + ".json"
    with open(side, "w", encoding="utf-8") as f:
        json.dump(dict(meta, output=args.out, source_file=args.src), f,
                  ensure_ascii=False, indent=2)

    if args.png and cur:
        title = args.map or os.path.basename(os.path.dirname(os.path.dirname(args.out)))
        if is_final:
            png_title = "%s · 最终版面网（%.1fm 平整格网）" % (title, args.cell)
            png_note = "候选版 · 未安装 · 不替换 edit/navmesh.bin"
            png_label = "最终版面网（平整格网 %.1fm）" % args.cell
        else:
            png_title = "%s · 全自动扫描平整格网预览（只读对比）" % title
            png_note = "预览用 · 不替换 edit/navmesh.bin"
            png_label = "全自动预览（平整格网 %.1fm）" % args.cell
        footer = ("候选版，未安装，不替换 edit/navmesh.bin；源：%s（水平面 + 受控坡道）。"
                  % os.path.basename(args.src)) if is_final else ""
        F.draw_compare(args.png, cur, (meta, verts, vidx),
                       png_title, png_note, os.path.basename(args.src), png_label, footer)

    print(json.dumps(dict(summary, ok=True, out=args.out, json=side, png=args.png,
                          verts=nv, tris=nt), ensure_ascii=False))


if __name__ == "__main__":
    main()
