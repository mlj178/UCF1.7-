#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：梯子进撤销栈 + 宽/高/移动/删除都跟准星走（2026-12-12）。

跑法：python app/tests/test_climb_undo_pick.py

用户原话：
  「路点菜单中，编辑中，撤销，撤销的是路点相关的操作，梯子的相关操作不在编辑中，
    不在撤销的范围，其次是梯子的长度，宽度，等等，移动，删除，这些，好像都不是
    针对准星对准的梯子对象，修正一下。」

旧行为：
  1) 梯子新建 / 删除 / 调尺寸 / 移动只 editor_dirty_mk()，没有撤销记录。按「撤销
     一步」撤的是更早的点图 / 标记动作，梯子本身不动。
  2) climb_pick_nearest 拿准星落点的水平距离比底部 / 顶部中心，5 m 内取最近；
     找不到就退回上一次选中的那根。梯子没有碰撞体，落点常是后面的墙 / 地面，
     旁边一根更近就选错，没找到就一直操作旧梯子。

新行为：
  1) 每次改 g_climb 记一条 CED，和 NAVED / MKE 共用 g_edStep；撤销 / 重做按快照
     重建 refGo / refTr / 节点链。
  2) 准星射线和梯子体积（OBB）求交，射线真正穿过谁就选谁；压不住就拒绝操作，
     不再退回旧选中。悬停高亮（g_climbSel）每 3 帧跟一次准星。

只读、不开窗口。查这几件事：
  1) 类型 / 栈 / 历史清零；
  2) 六个会改梯子的入口都压撤销记录；
  3) 撤销 / 重做按步号在三套栈里取最近；
  4) 选对象走准星射线 + 体积求交，旧判据已删；
  5) 悬停高亮跟准星，移动/删除等确认时锁定；
  6) 菜单显示梯子撤销条数；
  7) 数学样例：正视 / 偏开 / 转 90° / 墙后 / 终点在顶端。
"""
import math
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
    hdr = read(os.path.join("src", "ucf.h"))
    state = read(os.path.join("src", "ed_state.c"))
    marks = read(os.path.join("src", "ed_markers.c"))
    undo = read(os.path.join("src", "ed_undo.c"))
    menu = read(os.path.join("src", "ed_menu.c"))

    print("[1] 类型 / 栈 / 历史清零")
    check("#define CED_ADD 1" in hdr and "#define CED_DEL 2" in hdr and "#define CED_CHG 3" in hdr,
          "CED_ADD / CED_DEL / CED_CHG 三种记录")
    check("typedef struct {" in section(hdr, "typedef struct {", "} CLIMB_SNAP;") and
          "} CLIMB_SNAP;" in hdr, "有 CLIMB_SNAP（只存落盘字段）")
    check("CLIMB_SNAP a, b;" in hdr and "int slot;" in hdr and "int step;" in hdr,
          "CED 存 步号 / 槽位 / 改前 / 改后")
    check("extern CED g_climbEd[CLIMB_ED_MAX];" in hdr and
          "extern int g_climbEdN;" in hdr, "ucf.h 暴露梯子撤销栈")
    check("CED g_climbEd[CLIMB_ED_MAX];" in state and "CED g_climbRedo[CLIMB_ED_MAX];" in state,
          "ed_state.c 有撤销 / 重做两个栈")
    check("g_climbEdN = 0;" in section(undo, "void ed_history_reset(void) {", "\n}\n") and
          "g_climbRedoN = 0;" in section(undo, "void ed_history_reset(void) {", "\n}\n"),
          "换图 ed_history_reset 清梯子历史")

    print("[2] 六个改梯子的入口都压撤销记录")
    new = section(marks, "if (act == C_NEW) {", "  if (act == C_YAW) {")
    check("ed_step();" in new and "climb_ed_note(CED_ADD" in new, "新建：ed_step + CED_ADD")
    yaw = section(marks, "if (act == C_YAW) {", "  if (act == C_MOVE) {")
    check("climb_snap(&before, c);" in yaw and "climb_ed_note(CED_CHG" in yaw, "朝向：改前快照 + CED_CHG")
    move = section(marks, "if (act == C_MOVE) {", "  if (act == C_LINK) {")
    check("ed_step();" in move and "climb_ed_note(CED_CHG" in move, "移动：ed_step + CED_CHG")
    who = section(marks, "if (act == C_WHO) {", "  if (act == C_DEL) {")
    check("ed_step();" in who and "climb_ed_note(CED_CHG" in who, "影响对象：ed_step + CED_CHG")
    dele = section(marks, "if (act == C_DEL) {", "  toast_bad(\"宽度/高度/厚度")
    check("ed_step();" in dele and "climb_ed_note(CED_DEL" in dele, "删除：ed_step + CED_DEL")
    check("climb_remove_slot(slot);" in dele, "删除走 climb_remove_slot（节点链一起收）")
    adj = section(marks, "void climb_adjust(int what, float delta) {", "\n}\n")
    check("climb_snap(&before, c);" in adj and "climb_ed_note(CED_CHG" in adj,
          "调宽/高/厚：改前快照 + CED_CHG")
    check("climb_ed_refresh(slot);" in adj, "连续按 ←/→ 并进同一步，不刷爆撤销栈")
    check("climb_destroy_one" not in marks, "旧的 climb_destroy_one 已删（统一走 climb_remove_slot）")

    print("[3] 撤销 / 重做按步号在三套栈里取最近")
    cu = section(undo, "static int climb_undo_one(CED* e) {", "static int climb_redo_one(CED* e) {")
    check("case CED_ADD:" in cu and "climb_remove_slot(slot)" in cu, "撤销「加梯子」= 删掉")
    check("case CED_DEL:" in cu and "climb_restore_snap(&e->a" in cu, "撤销「删梯子」= 按快照重建")
    check("case CED_CHG:" in cu and "climb_apply_snap(c, &e->a)" in cu, "撤销「改梯子」= 套回改前快照")
    cr = section(undo, "static int climb_redo_one(CED* e) {", "/* 撤销一组梯子动作")
    check("climb_restore_snap(&e->b" in cr and "climb_apply_snap(c, &e->b)" in cr,
          "重做用改后快照（加/删/改三个方向）")
    eu = section(undo, "void ed_undo(void) {", "void ed_redo(void) {")
    check("g_climbEd[g_climbEdN - 1].step" in eu and "cc >= cm && cc >= cn" in eu,
          "撤销：梯子 / 标记 / 点图取步号最大的")
    er = section(undo, "void ed_redo(void) {", "/* 删掉自己加的点")
    check("g_climbRedoN" in er and "c < a && c < b" in er, "重做：取步号最小的")
    check(undo.count("g_climbRedoN = 0;") >= 3, "新动作 / 换图都作废梯子重做栈")
    check("climb_rebuild_all();" in undo and "void climb_rebuild_all(void)" in marks,
          "增删 / 移动 / 改高后重算所有梯子的节点链（叠着的重新接）")
    check(undo.count("climb_cancel_modes();") >= 2, "撤销 / 重做先退出移动 / 删除的二次确认")

    print("[4] 选对象 = 准星射线 + 梯子体积求交")
    pick = section(marks, "int climb_pick_crosshair(void) {", "void climb_hover_tick(void) {")
    check("cam_xray(&o, &d)" in pick, "用屏幕中心射线（ScreenPointToRay）")
    check("climb_ray_box(c, &o, &d, &t)" in pick, "逐根做射线 / 体积求交")
    check("cam_point_ray(&wallP, 0, 0)" in pick and "wallT + 1.0f" in pick,
          "被墙挡在后面的不选（命中距离 + 1 m 容差）")
    check("perp2 <= 0.25f" in pick,
          "打空时的竖直兜底落点不当墙（梯子后面是天空也能选）")
    check("cam_point(&" not in pick, "不再拿准星落点猜")
    check("c->p.y > g_climb[best].p.y" in pick, "连铺接缝上两根同距：取上面那根")
    check("static int climb_pick_nearest" not in marks and "bestd = 25.0f" not in marks,
          "旧的「5 m 内最近中心」判据已删（正文注释里可以提旧名）")
    ens = section(marks, "static CLIMB* climb_ensure_sel(void) {", "\n}\n")
    check("int i = climb_pick_crosshair();" in ens and "return &g_climb[i];" in ens,
          "操作对象只认准星压住的那根")
    check("climb_sel_get();" not in ens, "压不住时不再退回上一次选中（那正是选错对象的来源）")
    rb = section(marks, "static int climb_ray_box(const CLIMB* c", "int climb_pick_crosshair(void) {")
    check("vx * co + vz * s" in rb and "vx * s - vz * co" in rb,
          "局部轴和 draw_climb_vis 的 right / fwd 同一套")
    check("tmax < 0.05f" in rb, "相机背后 / 贴脸不选")

    print("[5] 悬停高亮跟准星；两步操作锁定")
    hover = section(marks, "void climb_hover_tick(void) {", "static CLIMB* climb_ensure_sel(void) {")
    check("g_wpMenuSub != PG_CLIMB" in hover, "只在梯子页生效")
    check("g_climbMoveArmed || g_climbDelArm" in hover, "移动 / 删除等第二次 5 时锁定对象")
    check("g_visDirty = 1;" in hover, "选中变化让金色高亮重建")
    tick = section(menu, "void menu_tick(void) {", "\n}\n")
    check("climb_hover_tick();" in tick, "menu_tick 每 3 帧先跟准星再刷菜单")
    check(tick.find("climb_hover_tick();") < tick.find("menu_refresh();"),
          "先切选中对象，右列尺寸才对得上")

    print("[6] 菜单显示梯子撤销条数")
    check('"点图 %d · 标记 %d · 梯子 %d"' in menu, "编辑页「撤销一步」右列有梯子条数")
    check("g_redoN + g_mkeRedoN + g_climbRedoN" in menu, "可恢复步数把梯子算进去")
    check("g_nedN + g_mkeN + g_climbEdN" in menu, "主菜单撤销步数把梯子算进去")
    check('"撤销栈 点图 %d · 标记 %d · 梯子 %d · 可恢复 %d"' in menu, "编辑页摘要写清三套栈")

    print("[7] 数学样例：射线 / OBB 求交")
    def ray_box(p, yaw, w, h, d, o, rd):
        rad = math.radians(yaw)
        s, co = math.sin(rad), math.cos(rad)
        vx, vy, vz = o[0] - p[0], o[1] - p[1], o[2] - p[2]
        ox = vx * co + vz * s
        oz = vx * s - vz * co
        dx = rd[0] * co + rd[2] * s
        dz = rd[0] * s - rd[2] * co
        dy = rd[1]
        tmin, tmax = -1.0e9, 1.0e9

        def slab(oo, dd, lo, hi):
            nonlocal tmin, tmax
            if abs(dd) < 1.0e-6:
                return lo <= oo <= hi
            a, b = (lo - oo) / dd, (hi - oo) / dd
            if a > b:
                a, b = b, a
            tmin = max(tmin, a)
            tmax = min(tmax, b)
            return tmin <= tmax

        if not slab(ox, dx, -w * 0.5, w * 0.5):
            return None
        if not slab(vy, dy, 0.0, h):
            return None
        if not slab(oz, dz, -d * 0.5, d * 0.5):
            return None
        if tmax < 0.05:
            return None
        return max(tmin, 0.05)

    def picked(ladders, o, rd, wall=None):
        best, best_t = None, 1.0e9
        for name, p, yaw, w, h, d in ladders:
            t = ray_box(p, yaw, w, h, d, o, rd)
            if t is None or t > 80.0:
                continue
            if wall is not None and t > wall + 1.0:
                continue
            if t < best_t:
                best, best_t = name, t
        return best, best_t

    lat = ("A", (0.0, 0.0, 0.0), 0.0, 1.5, 6.0, 0.6)
    t = ray_box(lat[1], lat[2], lat[3], lat[4], lat[5], (0.0, 1.6, 4.0), (0.0, 0.0, -1.0))
    check(t is not None and abs(t - 3.7) < 0.01, "正视：3.7 m 处进入体积")
    t = ray_box(lat[1], lat[2], lat[3], lat[4], lat[5], (2.0, 1.6, 4.0), (0.0, 0.0, -1.0))
    check(t is None, "偏开 2 m：不选（旧判据在 5 m 内会误抓）")
    t = ray_box(lat[1], 90.0, lat[3], lat[4], lat[5], (0.0, 1.6, 4.0), (0.0, 0.0, -1.0))
    check(t is not None and abs(t - 3.25) < 0.01, "转 90°：宽沿 Z，3.25 m 处进入")
    wall = 4.0
    behind = ("B", (0.0, 0.0, -2.0), 0.0, 1.5, 6.0, 0.6)
    name, _ = picked([behind], (0.0, 1.6, 4.0), (0.0, 0.0, -1.0), wall)
    check(name is None, "墙后 2 m：不选（交点在墙后 > 1 m）")
    front = ("C", (0.0, 0.0, 0.0), 0.0, 1.5, 6.0, 0.6)
    name, _ = picked([front], (0.0, 1.6, 4.0), (0.0, 0.0, -1.0), wall)
    check(name == "C", "贴墙：背面在墙面上，正常瞄准照选")
    near = ("N", (0.0, 0.0, 0.0), 0.0, 1.5, 6.0, 0.6)
    far = ("F", (0.0, 0.0, -3.0), 0.0, 1.5, 6.0, 0.6)
    name, _ = picked([far, near], (0.0, 1.6, 4.0), (0.0, 0.0, -1.0))
    check(name == "N", "两根叠在同一条射线上：取最近那根")
    o = (0.0, 5.0, 4.0)
    rd = (0.0, -0.6, -0.8)
    t = ray_box(lat[1], lat[2], lat[3], lat[4], lat[5], o, rd)
    check(t is not None and 4.0 < t < 7.0, "斜着瞄梯子中上部：体积内命中")

    print("[8] 文档")
    check(os.path.isfile(os.path.join(UCF_ROOT, "docs", "record", "梯子撤销与准星选对象_2026-12-12.md")),
          "改动记录 docs/record/梯子撤销与准星选对象_2026-12-12.md")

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
