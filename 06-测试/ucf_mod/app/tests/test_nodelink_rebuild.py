#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：接面网重进图断开 + 旧 nodelink 行挡着不让重加（2026-12-06）。

跑法：python app/tests/test_nodelink_rebuild.py

现场（风暴，20:52 日志）：
  20:50:45 点 y 自动吸到面 3382，接面网成功；
  20:52:05 重进图后 nmlink-manual: 点 y=3381 mm / 面 y=3382 mm，高差 1 mm（要求 0），
           接面网没重建，可视化是蓝线（没接上）；
  再按 F2 接面网：这个点已经有一条接面网（删 nodelink 行后重进图才能重加）。

根因：float -> Int3（毫米）用 (int) 截断。x87 下 3.382f * 1000 = 3381.99997，
      截成 3381；面网节点是 3382，0 误差规则拒绝。当天现场吸点时写的是
      (float)3382 * 0.001f = 3.3820002，截断正好 3382，所以当场能连；重进图从
      "3.382" 重新解析成 3.3819999，就低 1 mm。

查这几件事：
  1) 数值样例：两种 float 位型截断会得到 3381/3382，四舍五入都是 3382；
  2) nav_put_pos / nav_grow_node 用 lroundf，不再 (int) 截断；
  3) 旧行只在真没连上（无跨图边）时允许重接；接成功后替掉旧行，取消不动；
  4) 真的连着（紫线）时仍然拒绝，避免重复接。
"""
import math
import os
import struct
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)

FAIL = []


def check(cond, what):
    if cond:
        print("  OK   " + what)
    else:
        print("  !!   " + what)
        FAIL.append(what)


def read(rel):
    with open(os.path.join(UCF_ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + 1)
    return src[i:j] if j > i else src[i:]


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def mm_trunc(y):
    r"""x87 扩展精度乘积 -> (int)：Python double 等价于 80 位里那份小数。"""
    return int(y * 1000.0)


def mm_round(y):
    r"""lroundf：四舍五入到最近的毫米。"""
    return int(math.floor(y * 1000.0 + 0.5))


def main():
    print("[1] 数值：3.382 的两种 float 位型")
    parsed = f32(3.382)                                  # sscanf("3.382", "%f")
    from_mm = f32(f32(3382.0) * f32(0.001))              # nav_pos(): (float)mm * 0.001f
    print("    parsed=%.9f  0x%08X" % (parsed, struct.unpack("<I", struct.pack("<f", parsed))[0]))
    print("    from_mm=%.9f  0x%08X" % (from_mm, struct.unpack("<I", struct.pack("<f", from_mm))[0]))
    check(parsed != from_mm, "两种来路的 float 差 1 ULP（重进图解析 vs 现场吸附）")
    check(mm_trunc(parsed) == 3381, "截断：draft 的 3.382 -> 3381（比面网低 1 mm）")
    check(mm_trunc(from_mm) == 3382, "截断：现场吸附写的 3.3820002 -> 3382（所以当场能连）")
    check(mm_round(parsed) == 3382 and mm_round(from_mm) == 3382,
          "四舍五入：两种来路都到 3382")

    ed = read(os.path.join("src", "ed_nav.c"))

    print("[2] 插件：float -> Int3 改成四舍五入")
    put = section(ed, "void nav_put_pos(P nd, const V3* p) {", "\n}\n")
    check("lroundf(p->x * 1000.0f)" in put and "lroundf(p->y * 1000.0f)" in put
          and "lroundf(p->z * 1000.0f)" in put, "nav_put_pos 三个轴都 lroundf")
    check("(int)(p->y * 1000.0f)" not in ed, "源码里不再有 (int)(...*1000) 截断")
    grow = section(ed, "static P nav_grow_node(P g, const V3* p) {", "\n}\n")
    check("lroundf(p->y * 1000.0f)" in grow, "nav_grow_node 也 lroundf（AddNode 和以后读回一致）")

    print("[3] 旧 nodelink 行：没连上就允许重接")
    link = section(ed, "void nav_link_manual(void) {", "int nav_link_cancel(void) {")
    check("nav_point_has_foreign_link(pn)" in link, "第一步先看图上真连没连（跨图边）")
    check("already linked to navmesh" in link, "真连上（紫线）才拒绝，并写清原因")
    check("g_nlReplace = 1;" in link and "g_nlReplaceP = p;" in link,
          "旧行没连上：记下要替掉的旧行坐标")
    check("nav_manual_line_drop(&g_nlReplaceP);" in link,
          "接成功后按旧行坐标替掉（第二歩吸附改过 y 也不会漏）")
    check("nav_manual_line_drop" in section(ed, "static int nav_manual_line_drop(const V3* p) {", "\n}\n"),
          "drop 内部就地压实 g_manual / g_manualT / g_manualTOn")
    check("删 nodelink 行后重进图才能重加" not in ed, "不再要求「删行重进图」（死路已拆）")
    cancel = section(ed, "int nav_link_cancel(void) {", "\n}\n")
    check("g_nlReplace = 0;" in cancel, "取消（Esc）时不清旧行，只清替换标记")

    print("[4] 拒绝条件只认「真的连着」")
    check("static int nav_point_has_foreign_link(P pn) {" in ed, "有跨图连接检测")
    check("*(P*)o != pc" in ed, "按节点类指针判跨图（面网节点类不同）")
    check("nav_conn_get(pn, &cons)" in section(ed, "static int nav_point_has_foreign_link(P pn) {", "\n}\n"),
          "走 GraphNode.connections，不依赖可视化重建")

    if FAIL:
        print("\nFAIL: %d 项没过" % len(FAIL))
        return 1
    print("\nOK: 接面网重进图 1 mm 断开 + 旧行挡路 自检通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
