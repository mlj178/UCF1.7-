#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""fullscan_preview.py - 生成“全自动扫描”效果预览面网（只读对比，不参与生产）

视频里的做法是在游戏内扫全图/附近区域，往下打物理射线得到可站立点，再连成网。
离线跑不了游戏里的物理射线，这里用现成的整图碰撞烘焙面（Unity 按 113 个
MeshCollider 烘出的 UCFN v2）作为“碰撞真值”，生成一张独立的预览面网：

  * 只写 --out（约定 edit/bake/fullscan_preview.navmesh）
  * 绝对不碰 edit/navmesh.bin、map.json、final/
  * 同时输出统计 json 和俯视对比 png（当前面网 vs 全自动预览）

用法：
  python app/tools/geo/fullscan_preview.py ^
    --src "data/maps/10_Nano30_Storm飓风危城/edit/bake/unity_level9.navmesh" ^
    --current "data/maps/10_Nano30_Storm飓风危城/edit/navmesh.bin" ^
    --out "data/maps/10_Nano30_Storm飓风危城/edit/bake/fullscan_preview.navmesh" ^
    --png "data/maps/10_Nano30_Storm飓风危城/edit/bake/fullscan_preview_compare.png" ^
    --map "10_Nano30_Storm飓风危城"
"""
import argparse
import json
import math
import os
import struct
import time


def load_ucfn(path):
    """读 UCFN v2：返回 (meta, verts[float], idx[uint])。"""
    b = open(path, "rb").read()
    if len(b) < 20 or b[:4] != b"UCFN":
        raise SystemExit("不是 UCFN 文件：%s" % path)
    ver, jl, nv, nt = struct.unpack_from("<IIII", b, 4)
    if ver != 2:
        raise SystemExit("只认 UCFN v2，当前 ver=%d：%s" % (ver, path))
    off = 20
    try:
        meta = json.loads(b[off:off + jl].decode("utf-8", "replace"))
    except Exception:
        meta = {}
    off += jl
    if off + nv * 12 + nt * 12 > len(b):
        raise SystemExit("文件不完整：%s" % path)
    verts = list(struct.unpack_from("<%df" % (nv * 3), b, off))
    off += nv * 12
    idx = list(struct.unpack_from("<%dI" % (nt * 3), b, off))
    return meta, verts, idx


def write_ucfn(path, meta, verts, idx):
    nv, nt = len(verts) // 3, len(idx) // 3
    head = json.dumps(meta, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"UCFN")
        f.write(struct.pack("<IIII", 2, len(head), nv, nt))
        f.write(head)
        f.write(struct.pack("<%df" % len(verts), *verts))
        f.write(struct.pack("<%dI" % len(idx), *idx))
    return nv, nt


def tri_normal_area(verts, a, b, c):
    ax, ay, az = verts[a * 3], verts[a * 3 + 1], verts[a * 3 + 2]
    bx, by, bz = verts[b * 3], verts[b * 3 + 1], verts[b * 3 + 2]
    cx, cy, cz = verts[c * 3], verts[c * 3 + 1], verts[c * 3 + 2]
    ux, uy, uz = bx - ax, by - ay, bz - az
    vx, vy, vz = cx - ax, cy - ay, cz - az
    nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
    ln = math.sqrt(nx * nx + ny * ny + nz * nz)
    if ln <= 1e-9:
        return 1.0, 0.0
    area = 0.5 * ln
    ang = math.degrees(math.acos(max(-1.0, min(1.0, abs(ny) / ln))))
    return ang, area


def stats(verts, idx):
    tris = len(idx) // 3
    areas, angs, ys = [], [], []
    x0 = y0 = z0 = 1e30
    x1 = y1 = z1 = -1e30
    for t in range(tris):
        a, b, c = idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]
        ang, area = tri_normal_area(verts, a, b, c)
        angs.append(ang)
        if area > 0:
            areas.append(area)
        for k in (a, b, c):
            x, y, z = verts[k * 3], verts[k * 3 + 1], verts[k * 3 + 2]
            x0, y0, z0 = min(x0, x), min(y0, y), min(z0, z)
            x1, y1, z1 = max(x1, x), max(y1, y), max(z1, z)
            ys.append(y)
    areas.sort()
    med = areas[len(areas) // 2] if areas else 0.0
    over = sum(1 for a in angs if a > 10.0)
    comps = count_components(verts, idx)
    return {
        "tris": tris,
        "verts": len(verts) // 3,
        "area_m2": round(sum(areas), 1),
        "median_tri_m2": round(med, 3),
        "slope_over10_pct": round(over * 100.0 / max(1, tris), 1),
        "components": comps,
        "bbox": [[round(x0, 2), round(z0, 2)], [round(x1, 2), round(z1, 2)]],
        "y_range": [round(min(ys), 2), round(max(ys), 2)] if ys else [0, 0],
    }


def count_components(verts, idx):
    """按顶点位置（厘米）合并，数三角网的连通块。"""
    parent = {}

    def find(k):
        parent.setdefault(k, k)
        while parent[k] != k:
            parent[k] = parent[parent[k]]
            k = parent[k]
        return k

    def union(a, b):
        ra, rb = find(a), find(b)
        if ra != rb:
            parent[rb] = ra

    def key(i):
        return (round(verts[i * 3], 2), round(verts[i * 3 + 1], 2),
                round(verts[i * 3 + 2], 2))

    for t in range(len(idx) // 3):
        a, b, c = key(idx[t * 3]), key(idx[t * 3 + 1]), key(idx[t * 3 + 2])
        union(a, b)
        union(b, c)
    return len({find(k) for k in parent})


def bbox_of(verts):
    xs = [verts[i] for i in range(0, len(verts), 3)]
    zs = [verts[i] for i in range(2, len(verts), 3)]
    return [min(xs), min(zs), max(xs), max(zs)]


def clip_tris(verts, idx, bbox, pad=0.0):
    """只保留重心落在 bbox（外扩 pad）内的三角形，并重排顶点。"""
    x0, z0, x1, z1 = bbox
    x0 -= pad
    z0 -= pad
    x1 += pad
    z1 += pad
    keep = []
    for t in range(len(idx) // 3):
        a, b, c = idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]
        cx = (verts[a * 3] + verts[b * 3] + verts[c * 3]) / 3.0
        cz = (verts[a * 3 + 2] + verts[b * 3 + 2] + verts[c * 3 + 2]) / 3.0
        if x0 <= cx <= x1 and z0 <= cz <= z1:
            keep.extend((a, b, c))
    if not keep:
        return verts, idx
    used = sorted(set(keep))
    remap = {old: new for new, old in enumerate(used)}
    nv = []
    for old in used:
        nv.extend(verts[old * 3:old * 3 + 3])
    ni = [remap[i] for i in keep]
    return nv, ni


def _font(size):
    from PIL import ImageFont
    for p in (r"C:\Windows\Fonts\msyh.ttc", r"C:\Windows\Fonts\simhei.ttf"):
        if os.path.exists(p):
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def draw_compare(png, current, preview, title, note, source_label="",
                 preview_label="全自动预览（整图碰撞）", footer=""):
    """左右两栏俯视对比：左=当前面网，右=全自动预览。"""
    from PIL import Image, ImageDraw

    def tri_color(ang):
        if ang < 2.0:
            return (38, 170, 112)
        if ang < 10.0:
            return (150, 180, 74)
        if ang < 30.0:
            return (226, 158, 56)
        return (214, 74, 62)

    panels = [("当前面网（编辑中）", current), (preview_label, preview)]
    allx, allz = [], []
    for _, data in panels:
        if not data:
            continue
        v = data[1]
        for i in range(0, len(v), 3):
            allx.append(v[i])
            allz.append(v[i + 2])
    if not allx:
        raise SystemExit("没有可画的面网数据")
    x0, x1 = min(allx) - 2, max(allx) + 2
    z0, z1 = min(allz) - 2, max(allz) + 2
    pw = ph = 660
    gap, margin, top, bottom = 18, 24, 62, 38
    W = margin * 2 + pw * 2 + gap
    H = top + ph + bottom
    img = Image.new("RGB", (W, H), (10, 15, 21))
    dr = ImageDraw.Draw(img)
    f_title = _font(18)
    f_head = _font(15)
    f_small = _font(13)
    dr.text((margin, 16), title, font=f_title, fill=(222, 234, 247))
    dr.text((W - margin - 420, 20), note, font=f_small, fill=(122, 140, 160))

    sx = (pw - 16) / max(1e-6, x1 - x0)
    sz = (ph - 16) / max(1e-6, z1 - z0)
    s = min(sx, sz)
    ox = (pw - (x1 - x0) * s) / 2
    oz = (ph - (z1 - z0) * s) / 2

    for pi, (label, data) in enumerate(panels):
        px = margin + pi * (pw + gap)
        py = top
        dr.rectangle([px, py, px + pw, py + ph], fill=(15, 21, 29), outline=(34, 48, 65))
        if data:
            meta, verts, idx = data
            st = stats(verts, idx)
            dr.text((px + 8, py + 8), "%s · %d 三角 · 中位 %.2f m² · %.1f%% >10°" %
                    (label, st["tris"], st["median_tri_m2"], st["slope_over10_pct"]),
                    font=f_head, fill=(214, 228, 242))
            tris = []
            for t in range(len(idx) // 3):
                a, b, c = idx[t * 3], idx[t * 3 + 1], idx[t * 3 + 2]
                ang, area = tri_normal_area(verts, a, b, c)
                if area <= 0:
                    continue
                ym = (verts[a * 3 + 1] + verts[b * 3 + 1] + verts[c * 3 + 1]) / 3.0
                tris.append((ym, ang, a, b, c))
            tris.sort(key=lambda q: q[0])
            for _, ang, a, b, c in tris:
                pts = []
                for k in (a, b, c):
                    gx = px + ox + (verts[k * 3] - x0) * s
                    gy = py + oz + (verts[k * 3 + 2] - z0) * s
                    pts.append((gx, gy))
                col = tri_color(ang)
                dr.polygon(pts, fill=col)
                dr.line([pts[0], pts[1], pts[2], pts[0]],
                        fill=tuple(max(0, q - 34) for q in col), width=1)
        else:
            dr.text((px + 14, py + 14), label + "：没有数据", font=f_head,
                    fill=(180, 92, 92))

    dr.text((margin, H - 28),
            footer or ("预览用，不参与生产；源：%s（整图碰撞烘焙面）。" %
                       (source_label or "碰撞烘焙面")),
            font=f_small, fill=(110, 128, 148))
    os.makedirs(os.path.dirname(os.path.abspath(png)), exist_ok=True)
    img.save(png)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", required=True, help="整图碰撞烘焙面（UCFN v2）")
    ap.add_argument("--out", required=True, help="预览面网输出（只写这一份）")
    ap.add_argument("--current", default="", help="当前编辑中的面网，用于对比图")
    ap.add_argument("--png", default="", help="俯视对比图输出")
    ap.add_argument("--map", default="", help="地图名，写进元数据")
    ap.add_argument("--title", default="", help="对比图标题")
    ap.add_argument("--clip-pad", type=float, default=0.0,
                    help="按 --current 的包围盒裁剪，外扩这么多米（0=不裁）")
    args = ap.parse_args()

    src_meta, verts, idx = load_ucfn(args.src)
    cur = None
    if args.current and os.path.isfile(args.current):
        cur = load_ucfn(args.current)
    if args.clip_pad > 0 and cur:
        verts, idx = clip_tris(verts, idx, bbox_of(cur[1]), args.clip_pad)
    st = stats(verts, idx)
    meta = dict(src_meta)
    meta.update({
        "map": args.map or src_meta.get("map", ""),
        "source": "fullscan-preview",
        "preview": True,
        "method": "collision-bake-copy",
        "base": os.path.basename(args.src),
        "verts": st["verts"],
        "tris": st["tris"],
        "area_m2": st["area_m2"],
        "median_tri_m2": st["median_tri_m2"],
        "slope_over10_pct": st["slope_over10_pct"],
        "components": st["components"],
        "bbox": st["bbox"],
        "y_range": st["y_range"],
        "note": "preview only; not installed; does not replace edit/navmesh.bin",
        "generated": time.strftime("%Y-%m-%d %H:%M:%S"),
    })
    nv, nt = write_ucfn(args.out, meta, verts, idx)

    side = os.path.splitext(args.out)[0] + ".json"
    with open(side, "w", encoding="utf-8") as f:
        json.dump(dict(meta, output=args.out, source_file=args.src), f,
                  ensure_ascii=False, indent=2)

    if args.png:
        cur = load_ucfn(args.current) if args.current and os.path.isfile(args.current) else None
        title = args.title or ("%s · 全自动扫描面网预览（只读对比）" % (args.map or "storm"))
        draw_compare(args.png, cur, (meta, verts, idx), title,
                     "预览用 · 不替换 edit/navmesh.bin",
                     os.path.basename(args.src))
    print(json.dumps({"ok": True, "out": args.out, "json": side, "png": args.png,
                      "verts": nv, "tris": nt, **{k: st[k] for k in
                      ("area_m2", "median_tri_m2", "slope_over10_pct",
                       "components", "bbox", "y_range")}}, ensure_ascii=False))


if __name__ == "__main__":
    main()
