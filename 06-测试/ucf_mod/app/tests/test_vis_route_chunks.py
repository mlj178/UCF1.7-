#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：路点 / 连线 / 箭头超过单批顶点上限时必须分块画全（2026-12-19）。

跑法：python app/tests/test_vis_route_chunks.py

背景：2026-12-19 沙漠灰205「生成并安装」后路线已重载（1481 节点 / 4906 边），但插件日志是
  vis: mesh 'vis_nodes' ... items=1481 verts=20000 tris=20000
  vis: mesh 'vis_edges' ... items=4906 verts=20000 tris=20000
顶点数正好卡在 MB_MAXV=20000：一批只能放 833 个实心块或 2500 条线，后面的顶点被 bs_v 静默丢弃。
手走新点追加在 nodes 末尾（idx>=1418），所以一条也没画出来，看着像没装上。

本用例核对：
  1) 几何尺寸：实心块 24 顶点 / 72 索引，线 8 顶点 / 24 索引，箭头 16 顶点 / 48 索引；
  2) vis_draw 的路线节点 / 连线 / 单向和双向箭头都在加几何前查 bs_room_for，满了先落一块网格；
  3) 用真实批上限和本图计数算分块：所有节点 / 边都落在某个不超限的块里，不再有尾巴被丢。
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


def read(rel):
    with open(os.path.join(ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + len(start))
    return src[i:j] if j > i else ""


def define(text, name):
    m = re.search(r"#define\s+" + re.escape(name) + r"\s+(\d+)", text)
    return int(m.group(1)) if m else -1


def pack(items, addv, addi, maxv, maxi):
    r"""按 ed_vis.c 的 bs_room_for 语义模拟分块；返回每块的 (items, 顶点, 索引)。"""
    out = []
    n = v = idx = 0
    for _ in range(items):
        if v + addv > maxv or idx + addi > maxi:
            out.append((n, v, idx))
            n = v = idx = 0
        v += addv
        idx += addi
        n += 1
    if n:
        out.append((n, v, idx))
    return out


def main():
    h = read(os.path.join("src", "ucf.h"))
    ed = read(os.path.join("src", "ed_vis.c"))
    maxv, maxi = define(h, "MB_MAXV"), define(h, "MB_MAXI")

    print("[1] 几何尺寸与批上限")
    ok(maxv == 20000 and maxi == 70000, "批上限读自 ucf.h：%d 顶点 / %d 索引" % (maxv, maxi))
    face = section(ed, "void bs_face(V3 a, V3 b, V3 c, V3 d) {", "void bs_solid(V3 c, V3 h) {")
    solid = section(ed, "void bs_solid(V3 c, V3 h) {", "void bs_line(V3 a, V3 b, float w) {")
    line = section(ed, "void bs_line(V3 a, V3 b, float w) {", "static void bs_wbox(V3 c, V3 h, float w) {")
    arrow = section(ed, "static void edge_arrow(V3 a, V3 b) {", "/* ---- 人机路径")
    ok(face.count("bs_tri(") == 4 and face.count("bs_v(") == 4, "bs_face = 4 顶点 / 4 个三角形（12 索引，双面）")
    ok(solid.count("bs_face(") == 6, "bs_solid = 6 个面 = 24 顶点 / 72 索引")
    ok(line.count("bs_face(") == 2, "bs_line = 2 个双面片 = 8 顶点 / 24 索引")
    ok(arrow.count("bs_line(") == 2, "edge_arrow = 2 条线 = 16 顶点 / 48 索引")
    ok(24 * 833 <= maxv < 24 * 834, "旧的单批：最多画 833 个实心块，第 834 个起丢弃")
    ok(8 * 2500 == maxv, "旧的单批：正好画 2500 条线，后面的丢弃")

    print("[2] vis_draw：三类路线几何都在加顶点前查容量并分块")
    vis = section(ed, "static void vis_draw(void) {", "void vis_show(int on) {")
    route = section(vis, "  if (g_visNodes) {", "  if (g_visNmlink) {")
    room = section(ed, "static int bs_room_for(int addv, int addi) {", "static int bs_v(V3 p) {")
    ok("g_bNV + addv <= MB_MAXV" in room and "g_bNI + addi <= MB_MAXI" in room,
       "bs_room_for 同时检查顶点和索引上限")
    node_part = section(route, "for (g = 0; g < 4; g++) {", "int c1 = 0, c2 = 0;")
    ok("if (!bs_room_for(24, 72))" in node_part and "vis_flush_mesh(name, slot, c);" in node_part
       and "bs_reset();" in node_part, "节点：满了先落网格、清批、再 bs_solid，最后一块也落盘")
    edge_part = section(route, "int c1 = 0, c2 = 0;", "/* 单向边箭头")
    ok(edge_part.count("if (!bs_room_for(8, 24))") == 2, "已接面网 / 普通连线两层都在 bs_line 前查容量")
    ok("vis_edges_link\", 16, c1);" in edge_part and "vis_edges\", 10, c2);" in edge_part,
       "两层分块仍用各自的层名和颜色槽")
    dir_part = section(route, "if (!g_ve[i].dir) continue;", "g_edgeBiArrowGo = 0;")
    bi_part = section(route, "g_edgeBiArrowGo = 0;", "g_edgeArrowOn = -1;")
    ok("if (!bs_room_for(16, 48))" in dir_part and "vis_flush_arrow(\"vis_edge_dir\", 7, c" in dir_part,
       "单向箭头：每条最多 16 顶点 / 48 索引，分块并记录最新的箭头对象")
    ok("if (!bs_room_for(32, 96))" in bi_part and "vis_flush_arrow(\"vis_edge_bi\", 6, c" in bi_part,
       "双向箭头：一对 32 顶点 / 96 索引，分块不丢后面的边")
    ok("verts=%d tris=%d" in section(ed, "static int flush_mesh_to(", "/* 可视化 5 层用的批"),
       "日志继续报每个实际建出的网格顶点 / 三角形数（分块后可逐块核对）")

    print("[3] 用本图实测数量模拟：每一份几何都落进某个不超限的块")
    for label, items, addv, addi, expect_chunks, expect_old_loss in (
            ("路点节点", 1481, 24, 72, 2, True),
            ("路线连线", 4906, 8, 24, 2, True),
            ("双向边箭头", 4906, 32, 96, 8, True)):
        parts = pack(items, addv, addi, maxv, maxi)
        total_v = sum(x[1] for x in parts)
        total_i = sum(x[2] for x in parts)
        total_n = sum(x[0] for x in parts)
        ok(total_n == items and total_v == items * addv and total_i == items * addi,
           "%s：%d 项全部画出（%d 顶点 / %d 索引）" % (label, items, items * addv, items * addi))
        ok(all(v <= maxv and idx <= maxi for _n, v, idx in parts), "%s：每一块都不超 %d 顶点 / %d 索引" % (label, maxv, maxi))
        ok(len(parts) == expect_chunks, "%s：实际分成 %d 块（期望 %d）" % (label, len(parts), expect_chunks))
        ok(expect_old_loss and items * addv > maxv and items * addi > maxi,
           "%s：旧的单批装不下（旧代码会截断）" % label)
        print("        " + label + " 分块：" + " + ".join("%d项/%d顶点/%d索引" % x for x in parts))

    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for x in FAIL:
            print("  - " + x)
        return 1
    print("全部通过")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
