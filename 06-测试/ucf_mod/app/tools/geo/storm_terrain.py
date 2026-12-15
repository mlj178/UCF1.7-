#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""飓风危城（level9）地形探针：按坐标读可走面 + 渲染面。

为什么要这个工具：B 链的台阶是旋转、中间空心的，光看 y 坐标对不上真实台阶。
本工具把两份数据放在同一个 x/z 坐标下读：

  * unity_level9.navmesh（UCFN v2）—— Unity 烘焙的可走面，回答"人机能站在哪、多宽"；
  * level9.npz（p/i）—— 渲染三角面，回答"眼前真实台阶长什么样"。

坐标口径：路点 / 人机日志里的 y 是角色容器中心，脚下地面 = y - 1.40。

用法（在 06-测试/ucf_mod 下）：
  python app/tools/geo/storm_terrain.py probe -25.56 18.747
  python app/tools/geo/storm_terrain.py probe -25.56 18.747 --y 10.388
  python app/tools/geo/storm_terrain.py chain
  python app/tools/geo/storm_terrain.py section -13.914 20.743 -29.077 10.650 --out log/b_chain_section.png
  python app/tools/geo/storm_terrain.py probe -25.56 18.747 --json

默认读 data/maps/10_Nano30_Storm飓风危城/edit；换图/换目录用 --map-dir。
本工具只读，不写地图数据。
"""
import argparse
import json
import math
import os
import re
import struct
import sys

import numpy as np

ROOT = os.path.dirname(os.path.abspath(__file__))
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

DEFAULT_MAP = os.path.join(ROOT, "data", "maps", "10_Nano30_Storm飓风危城", "edit")
DEFAULT_NAV = os.path.join(DEFAULT_MAP, "_backup", "bake", "unity_level9.navmesh")
DEFAULT_GEO = os.path.join(ROOT, "workbench-data", "geo", "level9.npz")
DEFAULT_N0 = os.path.join(DEFAULT_MAP, "output", "n0-0000000000000000.txt")
NODE_CENTER_OFFSET = 1.40


# ------------------------------------------------------------------ 基础数据
def load_nav(path):
    raw = open(path, "rb").read()
    if raw[:4] != b"UCFN" or struct.unpack_from("<I", raw, 4)[0] != 2:
        raise SystemExit("不是 UCFN v2 可走面：%s" % path)
    jl, nv, nt = struct.unpack_from("<III", raw, 8)
    off = 20 + jl
    verts = np.frombuffer(raw, dtype="<f4", count=nv * 3, offset=off).reshape(-1, 3).astype(float)
    off += nv * 12
    tris = np.frombuffer(raw, dtype="<u4", count=nt * 3, offset=off).reshape(-1, 3).astype(int)
    return {"path": path, "verts": verts, "tris": tris, "json": json.loads(raw[20:20 + jl].decode("utf-8"))}


def load_geo(path):
    z = np.load(path, allow_pickle=True)
    return {"path": path, "verts": z["p"].astype(float), "tris": z["i"].astype(int), "raw": z}


def _edges(tris):
    from collections import defaultdict
    em = defaultdict(list)
    for t, (a, b, c) in enumerate(tris):
        for e in ((a, b), (b, c), (c, a)):
            em[tuple(sorted(e))].append(t)
    return em


def nav_components(nav):
    """按共享边拆可走面连通块。返回 [{'tris': [...], 'y':..., 'bbox':...}]。"""
    if "_comps" in nav:
        return nav["_comps"]
    from collections import defaultdict
    em = _edges(nav["tris"])
    adj = defaultdict(set)
    for _, ts in em.items():
        for i in ts:
            for j in ts:
                if i != j:
                    adj[i].add(j)
    seen, out = set(), []
    for t in range(len(nav["tris"])):
        if t in seen:
            continue
        stack = [t]
        seen.add(t)
        cc = []
        while stack:
            q = stack.pop()
            cc.append(q)
            for r in adj[q]:
                if r not in seen:
                    seen.add(r)
                    stack.append(r)
        P = nav["verts"][nav["tris"][cc].reshape(-1)]
        out.append({"tris": cc, "y": float(P[:, 1].mean()),
                    "bbox": (P.min(0), P.max(0)), "vertices": P})
    nav["_comps"] = out
    return out


def component_width(comp, nav, stations=9):
    """窄条可走面的中位宽度（垂直长轴量）。"""
    P = comp["vertices"][:, [0, 2]]
    c = P.mean(0)
    w, v = np.linalg.eigh(np.cov(P.T))
    ax = v[:, np.argmax(w)]
    perp = np.array([-ax[1], ax[0]])
    u = P @ ax
    lo, hi = u.min(), u.max()
    widths = []
    for frac in np.linspace(0.1, 0.9, stations):
        uu = lo + (hi - lo) * frac
        vals = []
        for t in comp["tris"]:
            tri = nav["verts"][nav["tris"][t]][:, [0, 2]]
            tu, tp = tri @ ax, tri @ perp
            for i in range(3):
                a, b = tu[i], tu[(i + 1) % 3]
                pa, pb = tp[i], tp[(i + 1) % 3]
                if (a - uu) * (b - uu) <= 0 and abs(a - b) > 1e-9:
                    s = (uu - a) / (b - a)
                    vals.append(pa + s * (pb - pa))
        if len(vals) >= 2:
            vals.sort()
            widths.append(vals[-1] - vals[0])
    return {"length": float(hi - lo), "width": float(np.median(widths)) if widths else 0.0,
            "axis": ax.tolist(), "center": c.tolist(), "u": [float(lo), float(hi)]}


def _ray_hits(verts, tris, x, z, ymin=2.0, ymax=17.0):
    out = []
    for t, (a, b, c) in enumerate(tris):
        p0, p1, p2 = verts[a], verts[b], verts[c]
        if x < min(p0[0], p1[0], p2[0]) - 1e-6 or x > max(p0[0], p1[0], p2[0]) + 1e-6:
            continue
        if z < min(p0[2], p1[2], p2[2]) - 1e-6 or z > max(p0[2], p1[2], p2[2]) + 1e-6:
            continue
        v0 = p1[[0, 2]] - p0[[0, 2]]
        v1 = p2[[0, 2]] - p0[[0, 2]]
        v2 = np.array([x, z]) - p0[[0, 2]]
        den = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(den) < 1e-10:
            continue
        u = (v2[0] * v1[1] - v1[0] * v2[1]) / den
        w = (v0[0] * v2[1] - v2[0] * v0[1]) / den
        if u >= -1e-6 and w >= -1e-6 and u + w <= 1 + 1e-6:
            y = p0[1] + u * (p1[1] - p0[1]) + w * (p2[1] - p0[1])
            if ymin <= y <= ymax:
                out.append(float(y))
    return sorted(set(round(y, 3) for y in out), reverse=True)


def _nearest_tri(verts, tris, x, z, y=None, ytol=0.8):
    """最近三角形：返回 (距离(xz), 点, 三角形号, 该点高度)。y 给定时只找高度接近的三角形。"""
    best = None
    for t, (a, b, c) in enumerate(tris):
        p0, p1, p2 = verts[a], verts[b], verts[c]
        if y is not None and max(abs(p0[1] - y), abs(p1[1] - y), abs(p2[1] - y)) > ytol:
            continue
        # 点到三角形（2D）最近点；先做包含判断
        v0 = p1[[0, 2]] - p0[[0, 2]]
        v1 = p2[[0, 2]] - p0[[0, 2]]
        v2 = np.array([x, z]) - p0[[0, 2]]
        den = v0[0] * v1[1] - v1[0] * v0[1]
        if abs(den) > 1e-10:
            u = (v2[0] * v1[1] - v1[0] * v2[1]) / den
            w = (v0[0] * v2[1] - v2[0] * v0[1]) / den
            if u >= 0 and w >= 0 and u + w <= 1:
                q = p0 + u * (p1 - p0) + w * (p2 - p0)
                d = 0.0
                if best is None or d < best[0]:
                    best = (d, q, t, q[1])
                continue
        for i in range(3):
            q0, q1 = (p0, p1) if i == 0 else ((p1, p2) if i == 1 else (p2, p0))
            e = q1[[0, 2]] - q0[[0, 2]]
            l2 = e @ e
            if l2 < 1e-12:
                continue
            s = max(0.0, min(1.0, ((np.array([x, z]) - q0[[0, 2]]) @ e) / l2))
            q = q0 + s * (q1 - q0)
            d = float(np.linalg.norm(np.array([x, z]) - q[[0, 2]]))
            if best is None or d < best[0]:
                best = (d, q, t, q[1])
    return best


def _nearest_component(comps, nav, x, z, y=None, ytol=0.8, narrow=False):
    best = None
    for ci, comp in enumerate(comps):
        lo, hi = comp["bbox"]
        if x < lo[0] - 3 or x > hi[0] + 3 or z < lo[2] - 3 or z > hi[2] + 3:
            continue
        # 高处找落脚面时排除整张大地形，否则 3.4 m 的地面会抢在 8.9 m 的叶片前面
        if narrow and ((hi[0] - lo[0]) > 20 or (hi[2] - lo[2]) > 20):
            continue
        # 只对该连通块里的三角形找最近点
        idx = nav["tris"][comp["tris"]]
        best2 = None
        for ti, (a, b, c) in enumerate(idx):
            p0, p1, p2 = nav["verts"][a], nav["verts"][b], nav["verts"][c]
            # 先判点是否在三角形内，在里面就是 0 距离
            v0 = p1[[0, 2]] - p0[[0, 2]]
            v1 = p2[[0, 2]] - p0[[0, 2]]
            v2 = np.array([x, z]) - p0[[0, 2]]
            den = v0[0] * v1[1] - v1[0] * v0[1]
            if abs(den) > 1e-10:
                uu = (v2[0] * v1[1] - v1[0] * v2[1]) / den
                ww = (v0[0] * v2[1] - v2[0] * v0[1]) / den
                if uu >= 0 and ww >= 0 and uu + ww <= 1:
                    q = p0 + uu * (p1 - p0) + ww * (p2 - p0)
                    if best2 is None or 0.0 < best2[0]:
                        best2 = (0.0, q, ti)
                    continue
            for i in range(3):
                q0, q1 = (p0, p1) if i == 0 else ((p1, p2) if i == 1 else (p2, p0))
                e = q1[[0, 2]] - q0[[0, 2]]
                l2 = e @ e
                if l2 < 1e-12:
                    continue
                s = max(0.0, min(1.0, ((np.array([x, z]) - q0[[0, 2]]) @ e) / l2))
                q = q0 + s * (q1 - q0)
                d = float(np.linalg.norm(np.array([x, z]) - q[[0, 2]]))
                if best2 is None or d < best2[0]:
                    best2 = (d, q, ti)
        if best2 is None:
            continue
        if y is not None and abs(best2[1][1] - y) > ytol:
            continue
        if best is None or best2[0] < best[0]:
            best = (best2[0], best2[1], ci, best2[2])
    return best


def describe_component(comps, nav, ci):
    comp = comps[ci]
    w = component_width(comp, nav)
    return {"id": ci, "y": round(comp["y"], 3), "length": round(w["length"], 2),
            "width": round(w["width"], 2), "center": [round(v, 3) for v in w["center"]],
            "axis": [round(v, 4) for v in w["axis"]]}


# ------------------------------------------------------------------ 命令
def cmd_probe(args):
    nav = load_nav(args.nav)
    geo = load_geo(args.geo)
    comps = nav_components(nav)
    x, z = args.x, args.z
    nav_hits = _ray_hits(nav["verts"], nav["tris"], x, z, 1.0, 30.0)
    render_hits = _ray_hits(geo["verts"], geo["tris"], x, z, 1.0, 30.0)
    nearest_nav = _nearest_component(comps, nav, x, z)
    nearest_level = None
    if args.y is not None:
        nearest_level = _nearest_component(comps, nav, x, z, args.y - NODE_CENTER_OFFSET, 0.8)
    nearest_render = _nearest_tri(geo["verts"], geo["tris"], x, z,
                                  (args.y - NODE_CENTER_OFFSET) if args.y is not None else None,
                                  2.0 if args.y is not None else 0.8)
    out = {
        "x": x, "z": z, "map": os.path.basename(os.path.dirname(args.nav)),
        "nav_hits": nav_hits, "render_hits": render_hits,
        "node_center_y": args.y,
        "node_feet_y": (args.y - NODE_CENTER_OFFSET) if args.y is not None else None,
        "nearest_nav": None, "nearest_level": None, "nearest_render": None,
    }
    if nearest_nav:
        d, q, ci, t = nearest_nav
        out["nearest_nav"] = dict(describe_component(comps, nav, ci),
                                  distance=round(d, 3), point=[round(v, 3) for v in q])
    if nearest_level:
        d, q, ci, t = nearest_level
        c = describe_component(comps, nav, ci)
        ax = np.array(c["axis"])
        perp = np.array([-ax[1], ax[0]])
        off = abs((np.array([x, z]) - np.array(c["center"])) @ perp)
        c["axis_offset"] = round(float(off), 3)
        out["nearest_level"] = dict(c, distance=round(d, 3), point=[round(v, 3) for v in q])
    if nearest_render:
        d, q, t, y = nearest_render
        out["nearest_render"] = {"distance": round(d, 3), "point": [round(v, 3) for v in q],
                                 "y": round(y, 3)}
    if args.json:
        print(json.dumps(out, ensure_ascii=False, indent=2))
        return 0

    print("坐标 x=%.3f z=%.3f" % (x, z))
    print("  可走面高度: %s" % (nav_hits if nav_hits else "无（这个 x/z 没有可走三角）"))
    print("  渲染面高度: %s" % (render_hits if render_hits else "无"))
    if args.y is not None:
        print("  节点中心 y=%.3f -> 脚下 %.3f" % (args.y, args.y - NODE_CENTER_OFFSET))
    if out["nearest_nav"]:
        n = out["nearest_nav"]
        print("  最近可走面: 连通块 #%d y=%.3f 宽=%.2fm 长=%.2fm 中心=(%.2f, %.2f) 距=%.2fm 点=(%.2f, %.2f, %.2f)"
              % (n["id"], n["y"], n["width"], n["length"], n["center"][0], n["center"][1],
                 n["distance"], n["point"][0], n["point"][1], n["point"][2]))
    else:
        print("  最近可走面: 3 m 内没有")
    if out["nearest_level"]:
        n = out["nearest_level"]
        print("  节点高度附近的可走面: 连通块 #%d y=%.3f 宽=%.2fm 长=%.2fm 距=%.2fm 离轴线=%.2fm 点=(%.2f, %.2f, %.2f)"
              % (n["id"], n["y"], n["width"], n["length"], n["distance"],
                 n["axis_offset"], n["point"][0], n["point"][1], n["point"][2]))
    if out["nearest_render"]:
        n = out["nearest_render"]
        if n["distance"] <= 0.5:
            print("  最近渲染面: 距=%.2fm 点=(%.2f, %.2f, %.2f) 高度=%.2f"
                  % (n["distance"], n["point"][0], n["point"][1], n["point"][2], n["y"]))
        else:
            print("  最近渲染面: 同高度面在 %.2fm 外（看上面的“渲染面高度”更准）" % n["distance"])
    return 0


def parse_jumps(path):
    out = []
    rx = re.compile(r"^\s*jump\s+add\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+([-\d.]+)\s+(-?\d+)")
    for i, line in enumerate(open(path, encoding="utf-8"), 1):
        m = rx.match(line)
        if m:
            v = [float(x) for x in m.groups()[:9]]
            out.append({"line": i, "a": v[0:3], "b": v[3:6], "needSpeed": v[6],
                        "accuracy": v[7], "dir": int(v[8])})
    return out


def cmd_chain(args):
    nav = load_nav(args.nav)
    comps = nav_components(nav)
    jumps = parse_jumps(args.n0)
    if not jumps:
        print("没有 jump add：%s" % args.n0)
        return 2
    print("B/A 跳链体检：%s（%d 条）" % (args.n0, len(jumps)))
    print("  口径：节点 y 是角色中心，脚下 = y-1.40；距离是 x/z 到最近可走面的距离。")
    print()
    print("| 行 | 段 | 起点脚下 | 起点最近可走面 | 落点脚下 | 落点最近可走面 | 判定 |")
    print("| --- | --- | --- | --- | --- | --- | --- |")
    bad = 0
    for j in jumps:
        cells = []
        okall = True
        for key in ("a", "b"):
            x, y, z = j[key]
            feet = y - NODE_CENTER_OFFSET
            near = _nearest_component(comps, nav, x, z, feet, 0.8, narrow=True)
            if near is None:
                near = _nearest_component(comps, nav, x, z, feet, 0.8, narrow=False)
            if near:
                d, q, ci, t = near
                c = describe_component(comps, nav, ci)
                if c["width"] < 1.6:
                    ax = np.array(c["axis"])
                    perp = np.array([-ax[1], ax[0]])
                    off = abs((np.array([x, z]) - np.array(c["center"])) @ perp)
                    centered = off <= max(0.25, 0.30 * c["width"])
                    ok = d <= 0.45 and centered
                    tag = "OK" if ok else ("贴边" if d <= 0.45 else "台外")
                    cells.append("%.2f / #%d y%.2f w%.2f 轴偏%.2f d%.2fm %s" %
                                 (feet, ci, c["y"], c["width"], off, d, tag))
                elif c["width"] < 5:
                    ok = d <= 0.45
                    cells.append("%.2f / #%d y%.2f w%.2f 宽台 d%.2fm" %
                                 (feet, ci, c["y"], c["width"], d))
                else:
                    ok = d <= 0.45
                    cells.append("%.2f / #%d y%.2f 地面 d%.2fm" %
                                 (feet, ci, c["y"], d))
                okall = okall and ok
            else:
                okall = False
                cells.append("%.2f / 3m 内无面" % feet)
        print("| %d | %s | %s | %s | %s | %s | %s |" %
              (j["line"], "→".join("%.1f,%.1f" % (j["a"][0], j["a"][2]) for _ in [0]),
               cells[0].split(" / ")[0], cells[0].split(" / ")[1],
               cells[1].split(" / ")[0], cells[1].split(" / ")[1],
               "OK" if okall else "要改"))
    print()
    print("判定标准：d≤0.45 m 是“脚踩得到”；轴偏≤0.3×宽 才算“落在踏面中间”。贴边=脚能踩到但没容错，台外=踩不到。")
    return 0


def cmd_section(args):
    nav = load_nav(args.nav)
    geo = load_geo(args.geo)
    x0, z0 = args.start
    x1, z1 = args.end
    n = max(2, int(math.hypot(x1 - x0, z1 - z0) / args.step) + 1)
    rows = []
    for i in range(n):
        t = i / (n - 1)
        x = x0 + (x1 - x0) * t
        z = z0 + (z1 - z0) * t
        nh = _ray_hits(nav["verts"], nav["tris"], x, z, 1.0, 30.0)
        rh = _ray_hits(geo["verts"], geo["tris"], x, z, 1.0, 30.0)
        rows.append((t * math.hypot(x1 - x0, z1 - z0), x, z, nh, rh))
    if args.csv:
        with open(args.csv, "w", encoding="utf-8", newline="") as f:
            f.write("s,x,z,nav_top,render_top\n")
            for s, x, z, nh, rh in rows:
                f.write("%.3f,%.3f,%.3f,%s,%s\n" %
                        (s, x, z, "" if not nh else nh[0], "" if not rh else rh[0]))
        print("CSV -> %s（%d 行）" % (args.csv, len(rows)))
    if args.out:
        _draw_section(rows, args.out, args.title)
        print("PNG -> %s" % args.out)
    if not args.csv and not args.out:
        for s, x, z, nh, rh in rows:
            print("%7.2f  x=%7.2f z=%7.2f  nav=%s  render=%s" %
                  (s, x, z, nh[:3], rh[:3]))
    return 0


def _draw_section(rows, out, title):
    from PIL import Image, ImageDraw, ImageFont
    W, H = 1600, 620
    ml, mr, mt, mb = 70, 30, 45, 50
    img = Image.new("RGB", (W, H), (16, 18, 22))
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    fs = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 14)
    smax = max(r[0] for r in rows) or 1

    def X(s):
        return ml + (W - ml - mr) * s / smax

    def Y(y):
        return H - mb - (H - mt - mb) * (y - 2) / 14

    for gy in range(2, 17, 2):
        d.line([ml, Y(gy), W - mr, Y(gy)], fill=(50, 55, 65))
        d.text((8, Y(gy) - 9), str(gy), font=fs, fill=(180, 180, 180))
    for s, x, z, nh, rh in rows:
        for y in rh:
            d.point((X(s), Y(y)), fill=(120, 125, 135))
        for y in nh:
            d.ellipse([X(s) - 1, Y(y) - 1, X(s) + 1, Y(y) + 1], fill=(0, 255, 190))
    d.text((10, 8), title or "地形剖面：灰=渲染面 青=可走面", font=font, fill=(255, 255, 255))
    img.save(out)


def _polyline_samples(points, step):
    """点列 -> [(s, x, z, y_center)]，s 是水平累计距离。"""
    out = []
    s0 = 0.0
    for (x0, y0, z0), (x1, y1, z1) in zip(points, points[1:]):
        L = math.hypot(x1 - x0, z1 - z0)
        if L < 1e-6:
            continue
        n = max(1, int(L / step))
        for i in range(n):
            t = i / n
            out.append((s0 + L * t, x0 + (x1 - x0) * t, z0 + (z1 - z0) * t,
                        y0 + (y1 - y0) * t))
        s0 += L
    out.append((s0, points[-1][0], points[-1][2], points[-1][1]))
    return out


def cmd_chain_section(args):
    nav = load_nav(args.nav)
    geo = load_geo(args.geo)
    jumps = parse_jumps(args.n0)
    if args.only == "b":
        jumps = [j for j in jumps if j["a"][0] < 0]
    elif args.only == "a":
        jumps = [j for j in jumps if j["a"][0] > 0]
    if not jumps:
        print("没有符合条件的 jump add：%s" % args.n0)
        return 2
    pts = []
    for j in jumps:
        if not pts:
            pts.append(tuple(j["a"]))
        pts.append(tuple(j["b"]))
    samples = _polyline_samples(pts, args.step)
    rows = []
    for s, x, z, yc in samples:
        nh = _ray_hits(nav["verts"], nav["tris"], x, z, 1.0, 30.0)
        rh = _ray_hits(geo["verts"], geo["tris"], x, z, 1.0, 30.0)
        rows.append((s, x, z, yc, nh, rh))
    if args.csv:
        with open(args.csv, "w", encoding="utf-8", newline="") as f:
            f.write("s,x,z,node_center_y,nav_top,render_top\n")
            for s, x, z, yc, nh, rh in rows:
                f.write("%.3f,%.3f,%.3f,%.3f,%s,%s\n" %
                        (s, x, z, yc, "" if not nh else nh[0], "" if not rh else rh[0]))
        print("CSV -> %s（%d 行）" % (args.csv, len(rows)))
    if args.out:
        _draw_chain_section(rows, jumps, args.out, args.title)
        print("PNG -> %s" % args.out)
    return 0


def _draw_chain_section(rows, jumps, out, title):
    from PIL import Image, ImageDraw, ImageFont
    W, H = 1800, 720
    ml, mr, mt, mb = 70, 30, 45, 55
    img = Image.new("RGB", (W, H), (16, 18, 22))
    d = ImageDraw.Draw(img)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    fs = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 14)
    smax = max(r[0] for r in rows) or 1

    def X(s):
        return ml + (W - ml - mr) * s / smax

    def Y(y):
        return H - mb - (H - mt - mb) * (y - 2) / 14

    for gy in range(2, 17, 2):
        d.line([ml, Y(gy), W - mr, Y(gy)], fill=(50, 55, 65))
        d.text((8, Y(gy) - 9), str(gy), font=fs, fill=(180, 180, 180))

    # 跳链中心线 / 脚下线
    s0 = 0.0
    for j in jumps:
        x0, y0, z0 = j["a"]
        x1, y1, z1 = j["b"]
        L = math.hypot(x1 - x0, z1 - z0)
        d.line([X(s0), Y(y0), X(s0 + L), Y(y1)], fill=(255, 70, 70), width=3)
        d.line([X(s0), Y(y0 - NODE_CENTER_OFFSET), X(s0 + L), Y(y1 - NODE_CENTER_OFFSET)],
               fill=(255, 150, 60), width=2)
        d.ellipse([X(s0) - 5, Y(y0) - 5, X(s0) + 5, Y(y0) + 5],
                  fill=(255, 40, 40), outline=(255, 255, 255))
        prefix = "B" if j["a"][0] < 0 else "A"
        d.text((X(s0) + 6, Y(y0) - 24), "%s%d" % (prefix, len([q for q in jumps if q["a"][0] * j["a"][0] > 0 and q["line"] <= j["line"]])),
               font=fs, fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))
        s0 += L
    x1, y1, z1 = jumps[-1]["b"]
    d.ellipse([X(s0) - 5, Y(y1) - 5, X(s0) + 5, Y(y1) + 5],
              fill=(255, 40, 40), outline=(255, 255, 255))
    prefix = "B" if jumps[-1]["a"][0] < 0 else "A"
    d.text((X(s0) + 6, Y(y1) - 24), "%s%d" % (prefix, len(jumps) + 1), font=fs,
           fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))

    for s, x, z, yc, nh, rh in rows:
        for y in rh:
            d.point((X(s), Y(y)), fill=(120, 125, 135))
        for y in nh:
            d.ellipse([X(s) - 1, Y(y) - 1, X(s) + 1, Y(y) + 1], fill=(0, 255, 190))

    d.rectangle([0, 0, 980, 34], fill=(0, 0, 0))
    d.text((10, 5), title or "跳链纵向剖面：灰=渲染面 青=可走面 红=节点中心 橙=脚下(-1.4m)",
           font=fs, fill=(255, 255, 255))
    img.save(out)


def main(argv=None):
    ap = argparse.ArgumentParser(description="飓风危城 level9 地形探针（可走面 + 渲染面）")
    ap.add_argument("--nav", default=DEFAULT_NAV, help="UCFN v2 可走面路径")
    ap.add_argument("--geo", default=DEFAULT_GEO, help="渲染网格 npz 路径")
    ap.add_argument("--n0", default=DEFAULT_N0, help="点图 n0-*.txt 路径（chain 用）")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p = sub.add_parser("probe", help="读指定 x/z 的地形")
    p.add_argument("x", type=float)
    p.add_argument("z", type=float)
    p.add_argument("--y", type=float, default=None, help="节点中心 y（可选，用来算脚下高度）")
    p.add_argument("--json", action="store_true")
    p.set_defaults(func=cmd_probe)

    p = sub.add_parser("chain", help="体检 n0 里的 jump add 端点")
    p.set_defaults(func=cmd_chain)

    p = sub.add_parser("chain-section", help="沿 jump add 折线出剖面（推荐看 B 链用这个）")
    p.add_argument("--step", type=float, default=0.05)
    p.add_argument("--only", choices=("a", "b", "all"), default="all", help="只画 A 链或 B 链")
    p.add_argument("--csv", default="")
    p.add_argument("--out", default=os.path.join(ROOT, "log", "b_chain_section.png"))
    p.add_argument("--title", default="")
    p.set_defaults(func=cmd_chain_section)

    p = sub.add_parser("section", help="沿两点连线出剖面")
    p.add_argument("start", nargs=2, type=float, metavar=("X0", "Z0"))
    p.add_argument("end", nargs=2, type=float, metavar=("X1", "Z1"))
    p.add_argument("--step", type=float, default=0.1)
    p.add_argument("--csv", default="")
    p.add_argument("--out", default="")
    p.add_argument("--title", default="")
    p.set_defaults(func=cmd_section)

    args = ap.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
