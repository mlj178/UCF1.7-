#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""面图烘焙的墙面排除自检（2026-12-03）。

背景：跟随采样只记地面高度，墙不在数据里。1 m 格子跨在墙上时，烘出来的三角网
把墙两侧连成一条共享边；A* 的 NavMeshGraph 按「共享边」连三角形，于是规划出
一条穿墙直线，人机顶着墙走。

这条自检用一张 6 m x 6 m 的合成地面 + 一道竖直墙，跑一遍
app/tools/geo/sweep2navmesh.py --geo，检查：
  1) 撞墙的格子被丢掉（walls.drop > 0）；
  2) 成品里没有任何三角形边跨过墙面；
  3) 顶点数仍 <= 4096（A* 单 tile 上限）；
  4) --geo none 时不做排除，三角形更多（对照组）。

跑法：python app/tests/test_navmesh_walls.py
"""
import json
import os
import struct
import subprocess
import sys
import tempfile

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)

SWEEP = os.path.join(UCF_ROOT, "app", "tools", "geo", "sweep2navmesh.py")
WALL_X = 2.5
WALL_Z0 = 0.5
WALL_Z1 = 4.5


def _write_samples(path):
    lines = ["# ucf-ground-samples v1 cell=1.00 radius=8.00 up=1.20 down=6.00 tol=3.00 flat=0.96 wall=0.75"]
    for z in range(6):
        for x in range(6):
            lines.append("%.2f %.2f 0.000" % (float(x), float(z)))
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


def _write_wall(path):
    v = np.array([
        [WALL_X, 0.0, WALL_Z0], [WALL_X, 2.0, WALL_Z0],
        [WALL_X, 0.0, WALL_Z1], [WALL_X, 2.0, WALL_Z1],
    ], dtype=np.float32)
    f = np.array([[0, 1, 2], [1, 3, 2]], dtype=np.int32)
    np.savez(path, v=v, f=f)


def _read_navmesh(path):
    b = open(path, "rb").read()
    magic, ver, jl, nv, nt = struct.unpack_from("<4sIIII", b, 0)
    assert magic == b"UCFN", "不是 UCFN：%r" % magic
    assert ver == 2, "UCFN 版本不是 2：%d" % ver
    head = json.loads(b[20:20 + jl].decode("utf-8"))
    V = np.frombuffer(b, dtype="<f4", count=nv * 3, offset=20 + jl).reshape(nv, 3)
    T = np.frombuffer(b, dtype="<u4", count=nt * 3, offset=20 + jl + nv * 12).reshape(nt, 3)
    return head, V.astype(np.float64), T


def _edge_crosses_wall(V, T):
    r"""有没有三角形边跨过 x=WALL_X 那道墙（墙高 0~2 m，路缘带 0.25~1.25）。"""
    for t in T:
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            xa, ya, za = V[a]
            xb, yb, zb = V[b]
            if (xa - WALL_X) * (xb - WALL_X) >= 0:
                continue
            zlo, zhi = min(za, zb), max(za, zb)
            if zhi < WALL_Z0 or zlo > WALL_Z1:
                continue
            ylo, yhi = min(ya, yb), max(ya, yb)
            if yhi < 0.0 or ylo > 2.0:      # 墙高 0~2 m：地面边 y=0 也算跨墙
                continue
            return True
    return False


def _run(tmp, geo):
    out = os.path.join(tmp, "geom.navmesh" if geo else "none.navmesh")
    cmd = [sys.executable, SWEEP,
           "--sweep", os.path.join(tmp, "ground_samples.txt"),
           "--out", out,
           "--cell", "1.0",
           "--max-rise", "0.2"]
    if geo:
        cmd += ["--geo", os.path.join(tmp, "wall.npz")]
    else:
        cmd += ["--geo", "none"]
    cp = subprocess.run(cmd, capture_output=True, encoding="utf-8", errors="replace")
    assert cp.returncode == 0, "烘焙失败：\n%s\n%s" % (cp.stdout, cp.stderr)
    return _read_navmesh(out)


def source_check():
    r"""插件侧也要有这条规则：只改离线烘焙，下次采样又会把贴墙格写回来。"""
    ucf = open(os.path.join(UCF_ROOT, "src", "ucf.h"), encoding="utf-8", errors="replace").read()
    ed = open(os.path.join(UCF_ROOT, "src", "ed_sample.c"), encoding="utf-8", errors="replace").read()
    for name in ("GF_WALL_R", "GF_WALL_UP", "GF_WALL_NY", "GF_WALL_SKIP"):
        check("ucf.h 有 " + name, name in ucf, "")
    check("ed_sample.c 有 gf_wall_near()", "static int gf_wall_near(" in ed, "")
    check("gf_step 调用了 gf_wall_near", "gf_wall_near(cx, cz, hit.y, &p)" in ed, "")
    check("数据文件头写了 wall=", "wall=%.2f" in ed, "")


def main():
    source_check()
    tmp = tempfile.mkdtemp(prefix="ucf-walls-")
    _write_samples(os.path.join(tmp, "ground_samples.txt"))
    _write_wall(os.path.join(tmp, "wall.npz"))

    head, V, T = _run(tmp, True)
    walls = head.get("walls") or {}
    check("墙面排除有统计", bool(walls), head)
    check("撞墙的格子被丢掉", int(walls.get("drop", 0)) > 0, walls)
    check("顶点 <= 4096（A* 单 tile 上限）", len(V) <= 4096, len(V))
    check("成品没有边跨过墙", not _edge_crosses_wall(V, T), "%d 三角" % len(T))

    _, V0, T0 = _run(tmp, False)
    check("对照组（--geo none）三角形更多", len(T0) > len(T), "%d vs %d" % (len(T0), len(T)))
    check("对照组确实有边跨过墙", _edge_crosses_wall(V0, T0), "")

    print("OK: 跟随采样面图会剔除墙面/石头（撞墙格丢弃 + 共享边不跨墙）")
    return 0


def check(name, ok, detail):
    if ok:
        print("  OK   " + name)
        return
    print("  FAIL " + name + "：" + str(detail))
    raise SystemExit(1)


if __name__ == "__main__":
    sys.exit(main())