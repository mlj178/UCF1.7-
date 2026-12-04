#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""补洞自检（2026-12-04）。

跟随采样在墙边 / 台阶边会留下 1 格空档，平面之间因此断开。sweep2navmesh.py 的
--fill 只补「四邻（有几何时三邻）同高度、且没有墙穿过」的空格，不向外扩边界。

这条自检在 6x6 合成地面上挖掉中心一格：
  1) --fill 0：中心没有三角形；
  2) --fill 1：中心被补上，三角形数 +2；
  3) 墙穿过的空格不补（另见 test_navmesh_walls.py）。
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


def _write_samples(path, skip_center=True):
    lines = ["# ucf-ground-samples v1 cell=1.00 radius=10.00 up=1.20 down=6.00 tol=3.00 flat=0.96 wall=0.60"]
    for z in range(6):
        for x in range(6):
            if skip_center and x == 2 and z == 2:
                continue
            lines.append("%.2f %.2f 0.000" % (float(x), float(z)))
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")


def _run(tmp, fill):
    out = os.path.join(tmp, "fill%d.navmesh" % fill)
    cmd = [sys.executable, SWEEP,
           "--sweep", os.path.join(tmp, "ground_samples.txt"),
           "--out", out, "--cell", "1.0", "--max-rise", "0.2",
           "--geo", "none", "--fill", str(fill)]
    cp = subprocess.run(cmd, capture_output=True, encoding="utf-8", errors="replace")
    assert cp.returncode == 0, "烘焙失败：\n%s\n%s" % (cp.stdout, cp.stderr)
    b = open(out, "rb").read()
    magic, ver, jl, nv, nt = struct.unpack_from("<4sIIII", b, 0)
    head = json.loads(b[20:20 + jl].decode("utf-8"))
    return head, nv, nt


def main():
    tmp = tempfile.mkdtemp(prefix="ucf-fill-")
    _write_samples(os.path.join(tmp, "ground_samples.txt"))
    h0, nv0, nt0 = _run(tmp, 0)
    h1, nv1, nt1 = _run(tmp, 1)
    check("--fill 0 不补中心", nt0 == 35 * 2, nt0)
    check("--fill 1 补上中心（+2 三角）", nt1 == nt0 + 2, "%d -> %d" % (nt0, nt1))
    check("header 记录补洞数", int(h1.get("fill", 0)) == 1, h1.get("fill"))
    print("OK: 空格补洞（同高度、四邻、无墙）")
    return 0


def check(name, ok, detail):
    if ok:
        print("  OK   " + name)
        return
    print("  FAIL " + name + "：" + str(detail))
    raise SystemExit(1)


if __name__ == "__main__":
    sys.exit(main())
