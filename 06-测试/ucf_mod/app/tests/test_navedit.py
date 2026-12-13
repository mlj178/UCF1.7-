#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：可走面补块 navedit.txt（2026-12-13）

跑法：python app/tests/test_navedit.py

查四件事：
  1) 文件格式能解析、能原样写回（add + h + cut）
  2) 几何：补块贴着底座边画，焊接 + 劈边之后必须共享边；离得远就是孤立
  3) C 侧实现没被改坏：焊接容差、4095 上限、菜单项、进图调用点
  4) 发布链路把 navedit.txt 一起带进成品、删成品时一起删
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

FAIL = []

def ok(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)

def read(path):
    with open(os.path.join(ROOT, path), "r", encoding="utf-8", errors="replace") as f:
        return f.read()

# ---------- 1) 格式 ----------
def parse(text):
    rects, cuts, cur = [], [], None
    for line in text.splitlines():
        s = line.strip()
        if not s or s.startswith("#"):
            continue
        if s.startswith("add "):
            a = s.split()
            cur = {
                "id": int(a[1]), "a": (float(a[2]), float(a[3]), float(a[4])),
                "yaw": float(a[5]), "w": float(a[6]), "d": float(a[7]),
                "cell": float(a[8]), "nx": int(a[9]), "nz": int(a[10]),
                "h": {},
            }
            rects.append(cur)
        elif s.startswith("h "):
            a = s.split()
            cur["h"][int(a[2])] = [float(x) for x in a[3:]]
        elif s.startswith("cut "):
            a = s.split()
            # 第 5 列 dy 可省：1.5 = 普通挖面，999 = 挖穿（不限高度）
            dy = float(a[5]) if len(a) > 5 else 1.5
            cuts.append((float(a[1]), float(a[2]), float(a[3]), float(a[4]), dy))
    for r in rects:
        assert len(r["h"]) == r["nz"] + 1
        for row in r["h"].values():
            assert len(row) == r["nx"] + 1
    return rects, cuts

def fmt(rects, cuts):
    out = ["# ucf navedit v1  add=%d cut=%d" % (len(rects), len(cuts))]
    for r in rects:
        out.append("add %d %.3f %.3f %.3f %.1f %.3f %.3f %.2f %d %d" % (
            r["id"], r["a"][0], r["a"][1], r["a"][2], r["yaw"], r["w"], r["d"],
            r["cell"], r["nx"], r["nz"]))
        for j in range(r["nz"] + 1):
            out.append("h %d %d %s" % (r["id"], j, " ".join("%.3f" % v for v in r["h"][j])))
    for c in cuts:
        if len(c) > 4 and c[4] > 1.51:
            out.append("cut %.3f %.3f %.3f %.2f %.1f" % c)
        else:
            out.append("cut %.3f %.3f %.3f %.2f" % c[:4])
    return "\n".join(out) + "\n"

SAMPLE = """# ucf navedit v1  add=1 cut=1
add 1 12.500 8.400 -3.250 37.5 4.000 3.000 1.25 3 2
h 1 0 8.410 8.430 8.455 8.480
h 1 1 8.440 8.462 8.487 8.512
h 1 2 8.470 8.492 8.517 8.542
cut 20.194 12.640 12.127 4.00
"""
rs, cs = parse(SAMPLE)
ok(len(rs) == 1 and rs[0]["id"] == 1, "add 行解析")
ok(rs[0]["nx"] == 3 and rs[0]["nz"] == 2, "格数")
ok(rs[0]["h"][2][3] == 8.542, "高度表行优先")
ok(cs and abs(cs[0][3] - 4.0) < 1e-6, "cut 行解析")
rs2, cs2 = parse(fmt(rs, cs))
ok(rs2[0]["a"] == rs[0]["a"] and rs2[0]["h"] == rs[0]["h"], "写回再读一致")
ok(len(cs2) == 1 and abs(cs2[0][2] - 12.127) < 1e-6, "cut 写回一致")
rs3, cs3 = parse("cut 1 2 3 4.00 999\n")
ok(cs3[0][4] > 900.0, "挖穿那行 dy=999 能读回来")
rs4, cs4 = parse(fmt([], cs3))
ok(cs4[0][4] > 900.0, "挖穿写回再读还是 999")

# ---------- 2) 几何：焊接 + T 型接点 ----------
WELD, TOL = 0.02, 0.025
def basis(yaw):
    import math
    r = math.radians(yaw)
    return (math.sin(r), 0.0, math.cos(r)), (math.cos(r), 0.0, -math.sin(r))
def vadd(a, b): return (a[0]+b[0], a[1]+b[1], a[2]+b[2])
def vsub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def vmul(a, s): return (a[0]*s, a[1]*s, a[2]*s)
def dot(a, b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]

def merge(baseV, baseT, rect):
    V, T = list(baseV), list(baseT)
    baseNT = len(T)
    def addv(p):
        for i, v in enumerate(V):
            d = vsub(v, p)
            if dot(d, d) <= WELD*WELD:
                return i
        V.append(p)
        return len(V)-1
    a, yaw, w, d, nx, nz, hs = rect
    u, v = basis(yaw)
    idx = {}
    for j in range(nz+1):
        for i in range(nx+1):
            p = vadd(a, vadd(vmul(u, i*w/nx), vmul(v, j*d/nz)))
            idx[(i, j)] = addv((p[0], hs[j][i], p[2]))
    for j in range(nz):
        for i in range(nx):
            q = [V[idx[(i, j)]], V[idx[(i, j+1)]], V[idx[(i+1, j+1)]], V[idx[(i+1, j)]]]
            d1 = dot(vsub(q[0], q[2]), vsub(q[0], q[2]))
            d2 = dot(vsub(q[1], q[3]), vsub(q[1], q[3]))
            if d1 <= d2:
                T += [(idx[(i, j)], idx[(i, j+1)], idx[(i+1, j+1)]),
                      (idx[(i, j)], idx[(i+1, j+1)], idx[(i+1, j)])]
            else:
                T += [(idx[(i, j)], idx[(i, j+1)], idx[(i+1, j)]),
                      (idx[(i+1, j)], idx[(i, j+1)], idx[(i+1, j+1)])]
    def on_seg(p, a, b):
        dd = vsub(b, a)
        L = dot(dd, dd)
        if L < 1e-12:
            return None
        t = dot(vsub(p, a), dd)/L
        if t <= 0.002 or t >= 0.998:
            return None
        c = vadd(a, vmul(dd, t))
        return t if dot(vsub(p, c), vsub(p, c)) <= TOL*TOL else None
    V2, T2 = list(V), []
    for (ia, ib, ic) in T:
        def ep(i0, i1):
            pts = []
            for k in range(len(V2)):
                if k in (i0, i1):
                    continue
                t = on_seg(V2[k], V2[i0], V2[i1])
                if t is not None:
                    pts.append((t, k))
            pts.sort()
            return [k for _, k in pts]
        bd = [ia] + ep(ia, ib) + [ib] + ep(ib, ic) + [ic] + ep(ic, ia)
        if len(bd) == 3:
            T2.append((ia, ib, ic))
        else:
            ci = len(V2)
            V2.append(tuple((V2[ia][k]+V2[ib][k]+V2[ic][k])/3.0 for k in range(3)))
            T2 += [(ci, bd[k], bd[k+1]) for k in range(len(bd)-1)]
    shared = 0
    for i in range(baseNT, len(T2)):
        for e in range(3):
            x, y = T2[i][e], T2[i][(e+1) % 3]
            if any(T2[j][f] == y and T2[j][(f+1) % 3] == x
                   for j in range(baseNT) for f in range(3)):
                shared += 1
    return len(V2), len(T2), shared

BV = [(0, 0, 0), (5, 0, 0), (5, 0, 5), (0, 0, 5)]
BT = [(0, 1, 2), (0, 2, 3)]
hs = [[0.0]*3 for _ in range(3)]
nv, nt, sh = merge(BV, BT, ((1.5, 0, -2), 0.0, 2.0, 2.0, 2, 2, hs))
ok(sh == 2, "贴边补块共享 2 条边（拿到 %d）" % sh)
nv, nt, sh = merge(BV, BT, ((20, 0, -2), 0.0, 2.0, 2.0, 2, 2, hs))
ok(sh == 0, "远处补块共享 0 条边（孤立）")

# ---------- 3) C 侧 ----------
c = read("src/ed_nmrect.c")
ok("# ucf navedit v1" in c, "C 写文件头")
ok("#define NMR_WELD   0.02f" in c, "焊接容差 0.02 m")
ok("#define NMR_VMAX   4095" in c, "A* 顶点上限 4095")
ok(re.search(r"#define NMR_MAX\s+500", c) is not None,
   "补块 / 挖洞上限 500（2026-12-13 从 64 提上来）")
ok(re.search(r"#define NMR_MAX\s+500", read("src/ucf.h")) is not None,
   "上限在 ucf.h 里统一登记")
ok("删除区已满" in read("src/ed_nav.c") and "补块已满" in c,
   "满了以后的提示照旧，数字跟着上限走")
nav = read("src/ed_nav.c")
ok("nav_cut_refresh" in nav, "删除区改动走 nav_cut_refresh 当场重套")
ok(c.count("nav_cut_refresh()") >= 2, "挖洞撤销 / 重做都调 nav_cut_refresh")
ok("恢复了 %d 个面网节点" in nav, "撤销只放开自己关掉的节点")
ok("NAVCUT_DY_ANY" in read("src/ucf.h") and "nav_cut_through" in nav,
   "挖穿：不限高度（地底 / 夹层的面）")
ok("nav_cut_anchor" in nav and "锚到最近节点" in nav,
   "准星打不到面网时锚到最近的节点")
ok("nav_cut_visit" in nav and "0xD0" in nav,
   "数节点按 tile 走（不读 PointGraph 那个 0xEC）")
ok("这块已经在删除区里" in nav and "nav_cut_total_at" in nav,
   "已挖过和本来没面分开说")
ok("这里没有可走的面" in nav, "挖不到时明说，不悄悄什么都不做")
gh = read("src/ed_ghost.c")
ok("nmrect_pending_tick" in gh and "UCF_NmPend" in gh,
   "落块后当场画「待生效」补块层（青色实线）")
ok("nmrect_pending_get" in gh and "nr_pend_p" in gh,
   "待生效层按补块自己的高度表画，不重新采样")
ok("nmrect_pending_tick();" in read("src/ed_core.c"), "每帧都刷，不用开菜单")
ok("重进图才生效" in c, "落块提示写明要重进图")
ok("待生效 %d" in read("src/ed_menu.c"), "可走面页摘要显示待生效块数")
ok("nmrect_pending_clear" in read("src/ed_vis.c"), "当场生效成功后才收起待生效层")
ok("挖穿（地底 / 夹层）" in read("src/ed_menu.c"), "挖面页有挖穿开关")
ok("nr_tsplit" in c and "rb_addv(out" in c and "重心" in c, "T 型接点用重心劈开")
ok("nmbin_read" in c and "nmbin_write" in c, "bin 读写")
ok("nmrect_live_apply" in read("src/ed_vis.c"), "当场生效（ReplaceTile）")
ok("没有 navmesh.bin，用" in read("src/ed_vis.c"), "没有底座时按补块从零建面")
ok("nmrect_count" in c, "补块计数接口")
ok("nmrect_cut_match" in c, "挖洞记录")
ok("nr_pick_yaw" in c and "nr_magnet_rect" in c, "朝向按邻居对齐 + 整边磁吸")
ok("nr_mark_components" in c, "连通性按共享边判")
ok("nmrect_undo" in c and "nmrect_redo" in c, "补块撤销 / 重做")
ok("已经全在可走面上" in c, "整块压在面上时明确拒绝")
ok("cam_point_strict" in read("src/ucf_unity.c"), "严格准星（不打垂直兜底）")
ok("g_navSearch" in c and "成品档只读" in c, "成品档只读")

v = read("src/ed_vis.c")
ok("nav_map_dir(" in v and "nmrect_apply(" in v and "nm_build_mesh(" in v,
   "进图：目录 -> 合并补块 -> 建 Mesh")
ok("nav_cut_apply" in read("src/ed_nav.c"), "挖洞仍按节点禁用")

m = read("src/ed_menu.c")
for label in ("画补块", "移动补块", "删除补块", "重新贴地", "挖面（删除区）"):
    ok(label in m, "菜单项：" + label)
ok("吸附" not in m, "吸附项已从菜单去掉（内部固定 0.35 m）")
ok("合并可走面到 bin" in m, "编辑页合并项")
ok("nmrect_undo_step" in read("src/ed_undo.c"), "补块撤销接入统一撤销")

# ---------- 4) 发布 ----------
n = read("app/core/navdata.py")
ok('"navedit.txt"' in n, "发布 / 删除带 navedit.txt")
ok(n.count('"navedit.txt"') >= 2, "发布和删成品两处都有")

print()
if FAIL:
    print("FAIL: %d 项" % len(FAIL))
    raise SystemExit(1)
print("PASS")
