#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""draw_follow.py - 把跟随采样的地面格画成俯视热力图（排查用）

输入  <图>\edit\ground_samples.txt   插件「跟随式采样」量出来的地面
输出  <图>\edit\bake\follow_map.png   按高度上色（1 m 格，颜色随 y 渐变）

用法：
  python app/tools/geo/draw_follow.py ^
    --sweep "data/maps/10_Nano30_Storm飓风危城/edit/ground_samples.txt" ^
    --out   "data/maps/10_Nano30_Storm飓风危城/edit/bake/follow_map.png"
"""
import argparse

import numpy as np
from PIL import Image


def load(p):
    out = []
    for ln in open(p, encoding='utf-8', errors='replace'):
        s = ln.strip()
        if not s or s.startswith('#'):
            continue
        a = s.split()
        if len(a) < 3:
            continue
        out.append((float(a[0]), float(a[1]), float(a[2])))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sweep", required=True, help="ground_samples.txt（跟随采样）")
    ap.add_argument("--out", required=True, help="输出 png，一般放 <图>/edit/bake/")
    args = ap.parse_args()

    pts = load(args.sweep)
    if not pts:
        raise SystemExit("没有可用数据: %s" % args.sweep)

    xs = [q[0] for q in pts]
    zs = [q[1] for q in pts]
    x0, x1 = min(xs) - 2, max(xs) + 2
    z0, z1 = min(zs) - 2, max(zs) + 2
    S = 6.0
    W = int((x1 - x0) * S); H = int((z1 - z0) * S)
    img = np.zeros((H, W, 3), dtype=np.uint8)

    def col(y):
        t = max(0.0, min(1.0, (y + 1.0) / 16.0))
        r = max(0.0, min(1.0, 1.6 - abs(4 * t - 2.0)))
        g = max(0.0, min(1.0, 1.6 - abs(4 * t - 1.0)))
        b = max(0.0, min(1.0, 1.6 - abs(4 * t - 3.0)))
        return (int(r * 255), int(g * 255), int(b * 255))

    h = max(2, int(S * 1.0))
    for x, z, y in pts:
        px = int((x - x0) * S); pz = int((z - z0) * S)
        img[pz:pz + h, px:px + h] = col(y)
    Image.fromarray(img).save(args.out)
    print('saved', args.out, img.shape)


if __name__ == '__main__':
    main()
