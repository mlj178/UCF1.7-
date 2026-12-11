#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：路点菜单「梯子」页的「新建梯子 / 移动梯子」要有虚线预置（2026-12-11）。

跑法：python app/tests/test_climb_preview.py

用户原话：新建梯子应该是虚线，预设展示一下如果点击会放在什么位置，
而不是一下子就放上去。以前是菜单停在「新建梯子」上什么也不画，按 5 当场建。
只读、不开窗口。查这几件事：
  1) 预览只由梯子页的选中行触发（新建=第 1 项，移动=第 6 项且已选中），
     不靠 g_wpArm，进页就画；
  2) 框 = 按 5 真会建出来的体积：1.5×6.0×0.6、底面贴落点、朝向 = 相机+180°；
  3) 落点规则和按 5 建梯子是同一个函数（climb_place_point），不各写一套；
  4) 预览只画框，不创建、不上屏数据、不进撤销栈；按 5 仍然立刻建；
  5) 移动梯子时框用那个梯子自己的长宽高和朝向（transform 缩放，不重建网格）；
  6) 标题 / 摘要 / 帮助里写清了虚线框是什么，准星打空时说明原因；
  7) 切走 / 换图时框收起，姿态缓存复位（不然会带着上一手的角度和拉伸）。
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)      # 项目根：靠 .ucfroot 标记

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
    ghost = read(os.path.join("src", "ed_ghost.c"))
    marks = read(os.path.join("src", "ed_markers.c"))
    menu = read(os.path.join("src", "ed_menu.c"))
    hdr = read(os.path.join("src", "ucf.h"))

    print("[1] 预览的触发条件")
    pv = section(ghost, "int wp_climb_preview(void) {", "\n}\n")
    check("g_wpMenuSub != PG_CLIMB" in pv, "只在梯子页（PG_CLIMB）生效")
    check("g_wpMenuSubSel == 0" in pv, "第 1 项「新建梯子」就预览，不用先按 5")
    check("g_wpMenuSubSel == 5 && climb_move_armed()" in pv, "第 6 项已选中时才预览移动落点")
    check("g_wpArm" not in pv, "预览不靠笔刷开关（g_wpArm），进页就画")
    tick = section(ghost, "void ghost_tick(void) {", "\n/* 跳跃链接")
    check("!wp_climb_preview()" in tick, "ghost_tick 的开关里带上梯子预览")
    check("!g_wpMenuOpen" in tick, "菜单关掉就不画")

    print("[2] 画的就是按 5 会建出来的那个体积")
    mesh = section(ghost, "static P climb_ghost_mesh(void) {", "\n}\n")
    check("1.5f * 0.5f" in mesh, "宽 1.5 m（make_climb 的默认宽）")
    check("6.0f * 0.5f" in mesh, "高 6.0 m（默认高）")
    check("0.6f * 0.5f" in mesh, "厚 0.6 m（默认厚）")
    check("c.y = h.y" in mesh, "底面在本地 y=0（摆放时直接放底部中心）")
    check("bs_dash_box(" in mesh, "用虚线框画，不是实心块")
    branch = section(ghost, "2026-12-11 用户要求：梯子页选中「新建梯子」时先给虚线预置", "\n  /* 没开笔刷却走到这里")
    check("yaw_norm(cam_dir_yaw() + 180.0f)" in branch, "朝向 = 相机 + 180°（和按 5 建的一致）")
    check("180.0f - yaw" in branch, "euler Y = 180 - yaw（项目 yaw 约定换算）")
    upd = section(marks, "static void climb_update_ref(CLIMB* c) {", "\n}\n")
    check("180.0f - c->yaw" in upd, "climb_update_ref 用的是同一个换算，框和实体不会差 90°")

    print("[3] 预览落点 = 按 5 的落点（同一份代码）")
    place = section(marks, "void climb_place_point(V3* p) {", "\n}\n")
    check("editor_player_feet" in place and "p->y = feet.y" in place,
          "climb_place_point 把近墙的眼睛高度压到脚底")
    new = section(marks, "if (act == C_NEW) {", "\n  }\n")
    check("climb_place_point(&p);" in new, "按 5 建梯子走 climb_place_point")
    check("if (make_climb(p, yaw, w, h, d, step, flags) < 0) return 0;" in new,
          "按 5 仍然立刻建（尺寸取默认，或沿用它下面那根）")
    check("if (cmode == 1) {" in branch and "climb_place_point(&p);" in branch,
          "预览走和按 5 同一个 climb_place_point（新建才压脚底，移动维持原样）")
    check("climb_stack_target(&p, &sp, &yaw)" in branch,
          "预览也走 climb_stack_target：连铺时框直接画在上一根的顶端")
    check("void climb_place_point(V3* p);" in hdr and "int  climb_move_armed(void);" in hdr,
          "两个新接口都在 ucf.h 声明（跨文件调用不各写一套）")

    print("[4] 预览不创建、不进撤销栈")
    for bad in ("make_climb(", "editor_dirty_mk(", "mke_note_add(", "add_mk("):
        check(bad not in branch, "梯子预览分支里不调用 " + bad)
    check("climb_menu_action(it->arg);" in menu, "菜单按 5 仍走 climb_menu_action")
    check("int wp_climb_preview(void);" in hdr, "预览函数在 ucf.h 有声明")

    print("[5] 移动梯子：框按那个梯子的实际长宽高")
    check("climb_sel_get()" in branch, "取当前选中的梯子")
    check("w / 1.5f" in branch and "h / 6.0f" in branch and "d / 0.6f" in branch,
          "用 transform 缩放拉到实际尺寸，不重建网格")
    pose = section(ghost, "static void ghost_pose(P go, V3 pos, float yaw, const V3* scl) {", "\n}\n")
    check("R_SET_EULER" in pose, "转 yaw 只调 set_euler")
    check("R_SET_SCALE" in pose, "缩放只在尺寸变了才调 set_scale")

    print("[6] 菜单文字")
    title = section(menu, "static void menu_title(char* out, int cap) {", "static void menu_status")
    check("虚线框 = 落点" in title, "标题写清「虚线框 = 落点」")
    check("虚线框 = 新位置" in title, "移动时标题写「虚线框 = 新位置」")
    summ = section(menu, 'case PG_CLIMB: {', "    default:")
    check("预置 (%.2f %.2f %.2f)" in summ, "摘要显示预置坐标")
    check("青色虚线框 = 梯子体积" in summ, "摘要说明青色框就是梯子体积")
    check("朝向取相机+180°" in summ, "摘要说明朝向怎么来的")
    check("虚线框不显示" in summ, "准星打不到地面/墙面时说明框为什么不显示")
    check("青色虚线框，框里就是按 5 会建出来的体积" in menu, "页面帮助里先讲清预览")
    check("已选中 · 再按 5 确认" in menu, "移动项已选中时右列提示再按一次 5")

    print("[7] 收起 / 复位")
    reset = section(ghost, "void ghost_reset(void) {", "static void ghost_hide(void) {")
    check("g_climbGhostMesh = 0;" in reset, "换图 ghost_reset 丢掉梯子框网格")
    check("g_ghostPoseGo = 0;" in reset, "换图同时作废姿态缓存")
    check("g_ghostPoseGo = 0;" in tick, "梯子框对象被销毁时也作废姿态缓存")
    check('ghost_pose(g_ghostGo, q, 0.0f, &one);' in tick,
          "点位 / 守卫区预览把姿态复位成 0°/1 倍（切走不留角度）")
    check("ghost_hide();" in branch, "画不出来时收起旧框，不留残影")

    print("[8] 日志")
    check('elog("ghost: climb mesh' in ghost, "建网格时写一行日志（便于对日志核验）")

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
