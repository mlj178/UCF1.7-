#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：控制台「合并补块并归档」（定稿，2026-12-14）。

跑法：python app/tests/test_finalize.py

查四件事：
  1) 离线合并模块的几何和插件一致（焊接 / 跳格 / T 型接点，贴边块共享 2 条边）；
  2) UCFN 读写往返、顶点上限；
  3) 控制台方法在：finalize_navmesh / finalize_navmesh_btn，归档进 navmesh_trash、备份叫 navmesh.bak-final-*；
  4) 卡片按钮和计数行接上；发布时成品里的旧 navedit 会被删。
"""
import os
import struct
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
sys.path.insert(0, os.path.join(ROOT, "app"))

FAIL = []


def ok(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


from core import navmesh_merge as NM

print("[1] 离线合并几何")
BV = [(0, 0, 0), (5, 0, 0), (5, 0, 5), (0, 0, 5)]
BT = [(0, 1, 2), (0, 2, 3)]
rect = {"a": (1.5, 0, -2.0), "yaw": 0.0, "w": 2.0, "d": 2.0, "nx": 2, "nz": 2,
        "rows": [[0.0] * 3 for _ in range(3)], "id": 1}
V, T, st = NM.merge(BV, BT, [rect])


def shared(V, T, base_n):
    s = 0
    for i in range(base_n, len(T)):
        for e in range(3):
            a, b = T[i][e], T[i][(e + 1) % 3]
            hit = False
            for j in range(base_n):
                for f in range(3):
                    c, d = T[j][f], T[j][(f + 1) % 3]
                    if c == b and d == a:
                        hit = True
                        break
                if hit:
                    break
            if hit:
                s += 1
    return s


ok(shared(V, T, len(BT)) == 2, "贴边补块和底座共享 2 条边（T 型接点劈开了）")
V2, T2, st2 = NM.merge(BV, BT, [{"a": (20.0, 0, -2.0), "yaw": 0.0, "w": 2.0, "d": 2.0,
                                  "nx": 2, "nz": 2, "rows": [[0.0] * 3 for _ in range(3)], "id": 2}])
ok(shared(V2, T2, len(BT)) == 0, "远处的补块是孤立块")

print("[2] UCFN 读写")
tmp = tempfile.mkdtemp(prefix="ucf_fin_")
bp = os.path.join(tmp, "navmesh.bin")
NM.write_ucfn(bp, V, T, {"source": "test"})
v3, t3, meta = NM.read_ucfn(bp)
ok(len(v3) == len(V) and len(t3) == len(T), "写进去读出来数量一致")
ok(meta.get("source") == "test", "JSON 头能读回来")
raw = open(bp, "rb").read()
ok(raw[:4] == b"UCFN" and struct.unpack_from("<I", raw, 4)[0] == 2, "UCFN v2 头")
try:
    NM.write_ucfn(bp, [(0, 0, 0)] * (NM.VMAX + 1), [(0, 0, 1)])
    ok(False, "超过 4095 顶点要拒绝")
except ValueError:
    ok(True, "超过 4095 顶点要拒绝")

print("[3] navedit 解析")
np_ = os.path.join(tmp, "navedit.txt")
open(np_, "w", encoding="utf-8", newline="\n").write(
    "# ucf navedit v1  add=1\n"
    "add 1 1.5 0 -2.0 0.0 2.0 2.0 1.25 2 2\n"
    "h 1 0 0 0 0\nh 1 1 0 0 0\nh 1 2 0 0 0\n"
    "cut 1 2 3 4.0\n")
rects, cuts = NM.parse_navedit(np_)
ok(len(rects) == 1 and cuts == 1, "add 读出来，cut 只记账")
v4, t4, stats = NM.merge_files(bp, np_)
ok(stats["rects"] == 1 and stats["verts"] >= len(V), "merge_files 把补块焊进去了")

print("[4] 控制台入口")
packs = read(os.path.join("app", "ui", "packs.py"))
way = read(os.path.join("app", "tabs", "waypoint.py"))
nav = read(os.path.join("app", "core", "navdata.py"))
ok("def finalize_navmesh(" in packs, "packs.py 有 finalize_navmesh")
ok("def finalize_navmesh_btn(" in packs, "有按钮回调")
ok("navmesh.bak-final-" in packs, "合并前备份旧 bin")
ok("navmesh_trash" in packs and "shutil.move(nv" in packs, "navedit 挪进回收站")
ok("from core import navmesh_merge as NM" in packs, "走离线合并模块")
ok("btn_finalize_navmesh" in way, "卡片加了「合并补块并归档」按钮")
ok("待合并 %d 块补块" in way, "计数行跟着补块数")
ok("os.remove(nvdst)" in nav, "发布时源里没有 navedit 就删成品里的旧文件")

print("")
if FAIL:
    print("失败 %d 项：" % len(FAIL))
    for f in FAIL:
        print("  - " + f)
    raise SystemExit(1)
print("全部通过")