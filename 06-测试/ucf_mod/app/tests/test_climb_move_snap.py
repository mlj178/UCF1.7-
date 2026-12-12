#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：移动梯子时的磁吸 + 整列一起走（2026-12-12）。

跑法：python app/tests/test_climb_move_snap.py

用户原话：
  「路点菜单中，梯子，在新建的时候，上下之间，会比较贴合，上下之间配合的很好，
    会磁吸，但是到我移动的时候，移动梯子，上下之间可能会错开，会有间距，
    没有磁吸了，修正一下」

旧行为：新建梯子走 climb_stack_target，底面会吸在下面那根顶面；移动梯子直接
c->p = 准星落点，既不吸附，也不管上面叠着的几根。于是原来贴合的一列，移动后
上下错开 / 中间留缝。

新行为：
  1) 移动确认也走同一套磁吸窗口：水平 1 m、下面那根顶面 -1.0 m ~ +0.6 m，
     吸附后 x/z / 朝向 / 底面高度都对齐；
  2) 选中一根时把它上面叠着的一列（顶面 1 m / x/z 0.75 m / 朝向 10°内）记下来，
     确认时从低到高重新贴成一条竖线，原来错开的也合上；
  3) 整列移动算一步撤销（同一 step），撤销 / 重做把整列一起还原；
  4) 移动的虚线框也走同一个吸附规则，预览看到哪、按 5 就落在哪。

只读、不开窗口。查这几件事：
  1) 磁吸函数：self / 整列成员不参与，窗口和新建一致；
  2) 整列收集：窗口、从低到高排序、确认时按 stackTop 重贴；
  3) C_MOVE / 虚线预览 / 取消复位都接上；
  4) 数学样例：吸附 / 太远 / 太高 / 自己 / 整列重贴。
"""
import math
import os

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


def main():
    marks = read(os.path.join("src", "ed_markers.c"))
    ghost = read(os.path.join("src", "ed_ghost.c"))
    hdr = read(os.path.join("src", "ucf.h"))

    print("[1] 磁吸函数：和新建同一个窗口")
    snap = section(marks, "int climb_move_snap(const CLIMB* self, V3* p, float* yaw) {", "\n}\n")
    check("b == self" in snap, "跳过自己")
    check("climb_move_is_carried(i)" in snap, "跳过这次跟着整列一起走的成员")
    check("hd > 1.0f" in snap, "水平 1 m 内才吸")
    check("dy < -1.0f || dy > 0.6f" in snap, "顶面 -1.0 m ~ +0.6 m，和 climb_stack_target 一致")
    check("p->y = bestTop;" in snap, "底面对到下面那根的顶面")
    check("*yaw = g_climb[best].yaw;" in snap, "朝向跟着下面那根")
    check("return g_climb[best].id;" in snap, "返回吸附到的梯子 id")
    check("int  climb_move_snap(const CLIMB* self, V3* p, float* yaw);" in hdr,
          "ucf.h 有声明，虚线预览也能调")

    print("[2] 整列收集：从低到高重贴")
    col = section(marks, "static void climb_move_collect(int slot) {", "\n}\n")
    check("fabsf(u->p.y - top) > 1.0f" in col, "顶面 1 m 内的上层梯子收进来")
    check("dx * dx + dz * dz > 0.5625f" in col, "x/z 0.75 m 内（错开一点也算同一列）")
    check("fabsf(yaw_norm(u->yaw - base->yaw)) > 10.0f" in col, "朝向差 10° 内")
    check("queue[qn++] = i;" in col, "一层一层往上找（BFS）")
    check("g_climbMoveFrom[g_climbMoveN] = u->p;" in col,
          "记下原位，后面按 y 排序用")
    check("while (j2 > 0 && f.y < g_climbMoveFrom[j2 - 1].y)" in col,
          "从低到高排序")
    move = section(marks, "if (act == C_MOVE) {", "  if (act == C_LINK) {")
    check("climb_move_collect(climb_slot_of(c));" in move, "选中时收集上面一列")
    check("上面连着的梯子会一起移动" in move, "提示会整列一起走")
    check("climb_move_snap(c, &p, &ny)" in move, "确认时先磁吸")
    check("float stackTop = p.y + c->h;" in move, "整列从选中那根的顶面开始重贴")
    check("u->p.y = stackTop;" in move and "stackTop += u->h;" in move,
          "每根底面接上一根顶面")
    check("climb_ed_note(CED_CHG, g_climbMoveSlot[i], &bu);" in move,
          "整列每根都记撤销（同一个 step）")
    check("climb_rebuild_all();" in move, "整列按低到高重算节点链")

    print("[3] 虚线预览 / 取消 / 换图")
    check("if (cmode == 2 && c) climb_move_snap(c, &p, &yaw);" in ghost,
          "移动的虚线框也先吸附，预览不会骗人")
    cancel = section(marks, "void climb_cancel_modes(void) {", "\n}\n")
    check("g_climbMoveN = 0;" in cancel, "取消移动时清掉整列记录")
    reset = section(marks, "void climb_reset(void) {", "\n}\n")
    check("g_climbMoveN = 0;" in reset, "换图时清掉整列记录")

    print("[4] 数学样例：磁吸窗口")
    def snap_one(ladders, self_i, p, carried=()):
        best, best_score, best_top = None, 1.0e9, 0.0
        for i, b in enumerate(ladders):
            if i == self_i or i in carried:
                continue
            dx, dz = p[0] - b["p"][0], p[2] - b["p"][2]
            hd = math.hypot(dx, dz)
            if hd > 1.0:
                continue
            top = b["p"][1] + b["h"]
            dy = p[1] - top
            if dy < -1.0 or dy > 0.6:
                continue
            score = hd + abs(dy) * 0.5
            if score < best_score:
                best, best_score, best_top = i, score, top
        if best is None:
            return p, None
        b = ladders[best]
        return (b["p"][0], best_top, b["p"][2]), b["yaw"]

    base = {"p": (0.0, 0.0, 0.0), "h": 6.0, "yaw": 0.0}
    self_lat = {"p": (0.0, 6.0, 0.0), "h": 6.0, "yaw": 0.0}
    p, yw = snap_one([base, self_lat], 1, (0.4, 6.3, 0.2))
    check(p == (0.0, 6.0, 0.0) and yw == 0.0, "靠近顶面：吸到 (0,6,0)，朝向跟下面")
    p, yw = snap_one([base, self_lat], 1, (2.0, 6.0, 0.0))
    check(p == (2.0, 6.0, 0.0) and yw is None, "水平偏开 2 m：不吸，保持准星落点")
    p, yw = snap_one([base, self_lat], 1, (0.0, 6.7, 0.0))
    check(p == (0.0, 6.7, 0.0), "抬到顶面上方 0.7 m：超过 0.6 m，不吸")
    p, yw = snap_one([base, self_lat], 1, (0.0, 5.9, 0.0))
    check(p == (0.0, 6.0, 0.0), "压到顶面下方 0.1 m：吸回顶面")
    p, yw = snap_one([self_lat], 0, (0.1, 6.1, 0.0))
    check(yw is None, "只有自己：不吸自己")
    p, yw = snap_one([base, {"p": (0.0, 12.0, 0.0), "h": 6.0, "yaw": 0.0}], 0,
                     (0.0, 12.0, 0.0), carried=(1,))
    check(yw is None, "整列成员不当作吸附目标")

    print("[5] 数学样例：整列重贴")
    upper_a = {"p": (10.4, 6.3, 0.0), "h": 5.0}
    upper_b = {"p": (10.2, 12.5, 0.0), "h": 4.0}
    selected = {"p": (10.0, 0.0, 0.0), "h": 6.0}
    ups = [upper_a, upper_b]
    ups.sort(key=lambda u: u["p"][1])
    top = selected["p"][1] + selected["h"]
    ys = []
    for u in ups:
        ys.append(top)
        top += u["h"]
    check(ys == [6.0, 11.0], "下面那根 6 m：两根上层分别落在 6.0 / 11.0")
    check(ys[0] == selected["p"][1] + selected["h"], "第一根底面对齐选中那根顶面")
    check(ys[1] == ys[0] + upper_a["h"], "第二根底面对齐第一根顶面")

    print("[6] 文档")
    check(os.path.isfile(os.path.join(UCF_ROOT, "docs", "record", "移动梯子磁吸_2026-12-12.md")),
          "改动记录 docs/record/移动梯子磁吸_2026-12-12.md")

    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for f in FAIL:
            print("  - " + f)
        return 1
    print("全部通过")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
