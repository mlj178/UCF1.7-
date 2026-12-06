#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：录制不再给跳跃点前留小路点 + Ctrl+V 悬停指标（2026-12-06）。

跑法：python app/tests/test_wpinfo.py

用户原话：「似乎总是在跳跃点之前会做一个小的路点……我希望你别做这个路点……
可以跳跃点，你别做限制……在跳跃点，起始点和终点都要有跳跃点的显示，跳跃点还要显示
方向，速度限制，等等指标限制，指标翻译成中文，通过 ctrl+V 显示，不需要打开路点菜单才显示，
通过把鼠标移动到那个点位就可以显示了，普通路点可以显示这个点位有没有设置下蹲，跳跃点也是，
显示有没有设置跳蹲。」

查这几件事：
  1) 录制算法：跳距上限常量删了；接缝合并不再看合并后的长度；起跳前的近点会并到起跳点；
  2) 插件：跳跃点起点 / 终点分开画，起终点形状不同；包里没建成的 jump add 画灰框；
  3) 悬停：Ctrl+V 开着就拾取，不看 g_wpMenuOpen；中文指标齐全；普通点显示下蹲、跳点显示跳蹲；
  4) 接线：10 ms 定时器 + 4 Hz 心跳都调 wpinfo_tick，换图 / HUD 重建都 reset。
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)
for _p in (HERE, os.path.join(UCF_ROOT, "app", "core"), os.path.join(UCF_ROOT, "app"),
           os.path.join(UCF_ROOT, "app", "tabs", "record")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import ucf_rec  # noqa: E402  （录制算法：常量直接读模块，别靠 grep 拼字符串）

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
    vis = read(os.path.join("src", "ed_vis.c"))
    hud = read(os.path.join("src", "ed_hud.c"))
    core = read(os.path.join("src", "ed_core.c"))
    navfix = read(os.path.join("src", "navfix.c"))
    head = read(os.path.join("src", "ucf.h"))

    print("[1] 录制：不再给跳跃点前留小路点、不按跳距限制")
    check(not hasattr(ucf_rec, "JUMP_LEN_MAX"), "JUMP_LEN_MAX 已删（不再拿 3.0 m 当合并闸门）")
    check(not hasattr(ucf_rec, "JUMP_LEN_MIN"), "JUMP_LEN_MIN 已删")
    check(abs(ucf_rec.SEAM_H - 2.5) < 1e-6 and abs(ucf_rec.SEAM_V - 0.5) < 1e-6,
          "接缝阈值 2.5 m / 0.5 m")
    rec = read(os.path.join("app", "tabs", "record", "ucf_rec.py"))
    merge = section(rec, "def _merge_jump_seams(out):", "\ndef analyse(")
    check("new_l3" not in merge, "接缝合并不再算「合并后下一跳多长」")
    check("dist2(a, b) > SEAM_H" in merge and "abs(a[1] - b[1]) > SEAM_V" in merge,
          "只看水平 / 高差")
    check("def _prune_jump_stubs(" in rec, "有 _prune_jump_stubs()")
    check("chain, stubs = _prune_jump_stubs(" in rec, "analyse 里真的调了 _prune_jump_stubs")
    check("跳链上限" not in section(rec, "def analyse(", "def summary("),
          "复盘不再提「跳链上限」")

    print("[2] 跳跃点：起点 / 终点分开画，两端都有显示")
    jumpdraw = section(vis, "if (g_visJump) {", "if (g_visBot) {")
    check("bs_solid(g_jA[i], h);" in jumpdraw, "起点画实心块")
    check("top.y += 0.72f" in jumpdraw, "起点带竖杆（和落点分得开）")
    check("bs_wbox(g_jB[i], h, 0.05f);" in jumpdraw, "落点画空心框")
    check("edge_arrow(g_jA[i], g_jB[i]);" in jumpdraw, "跳线中间画方向箭头")
    check("vis_jump_pending" in jumpdraw, "未建成的 jump add 有单独的图层")
    check("bs_wbox(e->a, h, 0.04f);" in jumpdraw and "bs_wbox(e->b, h, 0.04f);" in jumpdraw,
          "未建成的两端都画")

    print("[3] Ctrl+V 悬停：不看 F2 菜单，中文指标齐全")
    tip = section(vis, "void wpinfo_tick(void) {", "\n}\n")
    check(tip != "", "wpinfo_tick() 存在")
    check("g_wpMenuOpen" not in tip, "不依赖 F2 菜单（不用打开菜单才显示）")
    check("g_visOn" in tip, "受 Ctrl+V 总开关控制")
    check("g_sceneAge < VIS_SCENE_WAIT" in tip, "换图后和可视化同一道场景闸")
    check("wpi_place()" in tip, "每一拍都跟着世界点贴位置")
    check("now - g_wpPickAt >= 100" in tip, "拾取节流 10 Hz")
    for word in ("跳跃点 · 起点", "跳跃点 · 落点", "方向", "速度限制", "精度",
                 "跳距", "高差", "跳法", "跳蹲", "下蹲", "普通路点"):
        check(word in vis, "中文指标：%s" % word)
    check("沿起终点连线" in vis and "正上方" in vis and "前上方" in vis, "方向翻译：连线 / 正上 / 前上")
    check("不用助跑" in vis and "要助跑" in vis, "速度限制翻译")
    check("不能背对落点" in vis and "不限方向" in vis, "精度翻译")
    check("原地小跳" in vis and "跳上高台" in vis and "跳下" in vis and "跨缺口" in vis,
          "跳法翻译")
    check("起跳时已经蹲着" in vis and "起蹲" in vis, "跳蹲翻译")
    check("录制时蹲着走" in vis, "普通路点的下蹲翻译")

    print("[4] 数据来源：jump add 优先，现场组件兜底")
    rj = section(vis, "static void read_jump(void) {", "static void read_tags(void) {")
    check("g_jSpeed[g_jN] = *(float*)((char*)links + 0x18 + j * 28);" in rj,
          "现场跳链读 needSpeed（Link 28 B，逐条偏移）")
    check("g_jAcc[g_jN] = *(float*)((char*)links + 0x1C + j * 28);" in rj, "现场跳链读 accuracy")
    check("g_jDirV[g_jN].x = *(float*)((char*)links + 0x20 + j * 28);" in rj, "现场跳链读 direction")
    pick = section(vis, "static void wpi_pick(void) {", "static int wpi_ensure(void) {")
    check("e->kind != JADD" in pick, "先扫包里的 jump add")
    check("g_jSpeed[g_wpLive]" in vis, "再扫现场跳链")
    check("0.9f" in pick, "同一处跳链优先于路点")
    check("g_visJump" in pick and "g_visNodes" in pick, "没画的层不参与拾取")
    check("cam_xray(&o, &d)" in pick, "用准星射线拾取")
    check("0.50f + 0.02f * t" in vis, "容差和菜单同一套（0.5 m + 2%）")

    print("[5] 接线：定时器 / 心跳 / 换图 / HUD 重建")
    check("void wpinfo_tick(void);" in head and "void wpinfo_reset(void);" in head,
          "ucf.h 有 wpinfo_tick / wpinfo_reset 原型")
    check("wpinfo_tick();" in navfix, "10 ms 定时器调 wpinfo_tick")
    check("wpinfo_tick();" in core, "4 Hz 心跳兜底调 wpinfo_tick")
    check("wpinfo_reset();" in hud, "overlay_reset 里清浮字指针")
    check("wpinfo_reset();" in vis, "vis_scene_reset 里清浮字指针")

    if FAIL:
        print("\nFAIL: %d 项没过" % len(FAIL))
        return 1
    print("\nOK: 跳点前不留小点 + Ctrl+V 悬停指标自检通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
