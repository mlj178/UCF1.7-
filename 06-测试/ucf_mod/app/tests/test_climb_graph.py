#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：梯子的竖直节点链真的连进点图了吗（2026-12-11）。

跑法：python app/tests/test_climb_graph.py

现象回顾：Storm 上叠了 4 个 6 m 梯子，F8 从地面测到梯子顶端报
「Couldn't find a node close to the end point」，人机也爬不上去。
查这两件事：
  1) 加点返回的下标对不对 —— blank(grow) 图里 AddNode 回来的是 PointNode.nodeIndex
     （全图计数器，实测 1497），拿它当数组下标会取到空，链边和接地点全落空；
  2) 加完点、连完边有没有重算分量表（HierarchicalGraph.RecalculateAll）——
     A* 的终点约束按 GraphNode.Area 只认起点所在分量，不重算就永远「没连通」。
另外检查工具 app/tools/data/check_climbs.py 的两个判据（好梯子放行 / 差 0.9 m 报错）。
"""
import os
import subprocess
import sys
import tempfile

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
    nav = read(os.path.join("src", "ed_nav.c"))

    print("[1] 加点返回的是数组下标")
    live = section(nav, "int nav_add_live(P g, const V3* p) {", "\n/* ---- 梯子节点链")
    check("return *(int*)((char*)nd + 0x8);" not in live,
          "不再把 PointNode.nodeIndex(+0x8) 当数组下标返回")
    check("idx = nav_count(g) - 1;" in live, "取 nodes 数组末尾（AddNode 是追加）")
    check("nav_node(g, idx) != nd" in live, "按指针核对一次，对不上就全表找一遍")
    check("for (k = 0; k < nn; k++)" in live and "nav_node(g, k) == nd" in live,
          "兜底：遍历 nodes 找那个指针")

    print("[2] 梯子建完要重算分量表")
    build = section(nav, "int climb_build_nodes(CLIMB* c) {", "\nstatic int nav_apply_core")
    check('nav_floodfill("climb");' in build, "climb_build_nodes 结尾调 nav_floodfill")
    check(build.find("nav_floodfill") > build.find("nav_refresh(g);"),
          "顺序：先连边 + refresh，再重算分量")
    check("idx=%d..%d" in build, "日志打出节点下标范围（下次一眼能看出链建在哪）")

    print("[3] 手动改图也要重算分量")
    add_here = section(nav, "void nav_add_here(void) {", "void nav_del_here(void) {")
    check('nav_floodfill("node add");' in add_here, "加点之后重算")
    del_here = section(nav, "void nav_del_here(void) {", "void nav_unlink_here(void) {")
    check('nav_floodfill("node del");' in del_here, "删点之后重算")
    link_one = section(nav, "void nav_link_one(void) {", "void nav_set_tag(P nd, int tag)")
    check('nav_floodfill("link");' in link_one, "手动连边之后重算")
    check('nav_floodfill("manual");' in nav, "接面网之后本来就会重算（没被改坏）")

    print("[4] 接地点仍然排除自己的节点")
    anchor = section(nav, "static int climb_find_anchor(P g, CLIMB* c", "\nvoid climb_drop_nodes")
    check("climb_is_our_node(c, i)" in anchor, "扫锚点跳过本梯子自己的节点")
    check("2.5f * 2.5f" in anchor and "1.5f * 1.5f" in anchor,
          "2.5 m 内接点，挡住时退到 1.5 m")

    print("[5] 连铺的梯子要接在同一根竖线上")
    marks = read(os.path.join("src", "ed_markers.c"))
    stack = section(marks, "CLIMB* climb_stack_target(const V3* hit", "\n}\n")
    check("hit->y < top - 1.0f || hit->y > top + 0.6f" in stack,
          "命中窗口：顶端下方 1.0 m ~ 上方 0.6 m")
    check("bd = 1.0f * 1.0f" in stack, "水平 1.0 m 内才认")
    check("outP->x = best->p.x;" in stack and "outP->y = best->p.y + best->h;" in stack,
          "接上去的底面 = 下面那根的顶端（x/z 沿用它）")
    check("outYaw) *outYaw = best->yaw" in stack, "朝向沿用下面那根，不按相机重算")
    new = section(marks, "if (act == C_NEW) {", "\n  if (act == C_YAW)")
    check("climb_stack_target(&p, &sp, &yaw)" in new, "按 5 新建时先试连铺")
    check("step = base->step; flags = base->flags;" in new, "宽高厚 / 步长 / 影响对象都跟下面那根")
    ghost = read(os.path.join("src", "ed_ghost.c"))
    check("climb_stack_target(&p, &sp, &yaw)" in ghost, "虚线预置用同一套规则，框不会和结果差")
    menu = read(os.path.join("src", "ed_menu.c"))
    check("接在梯子 #%d 顶端" in menu, "菜单摘要写明接在哪根上面")

    print("[6] 贴墙：按墙面法线摆，人站歪也和墙平行")
    unity = read(os.path.join("src", "ucf_unity.c"))
    cpn = section(unity, "static int cam_point_core(V3* out, V3* ro, V3* rd, V3* nrm) {", "\nint cam_point_ray")
    check("*(V3*)(hit + 0x0C)" in cpn, "法线取 RaycastHit.normal（+0x0C，和 ed_spawn 读 +0x10 同一布局）")
    check("int cam_point_normal(V3* out, V3* nrm)" in unity, "cam_point_normal 对外可用")
    fit = section(marks, "int climb_wall_fit(const V3* nrm, V3* p, float depth, float* yaw) {", "\n}\n")
    check("fabsf(nrm->y) > 0.6f" in fit, "地面 / 屋顶（法线偏竖直）不贴，仍按相机朝向")
    check("*yaw = yaw_of_dir(&h)" in fit, "朝向 = 墙面水平法线（也就是朝玩家）")
    check("p->x += h.x * (depth * 0.5f)" in fit and "p->z += h.z * (depth * 0.5f)" in fit,
          "底面从墙面往外让半个厚度：背面贴墙，不半埋进墙里")
    check("if (depth > 0.0f)" in fit, "depth=0 时只改朝向不动位置")
    check("wall = climb_wall_fit(&nrm, &p, d, &yaw);" in new, "按 5 新建时走贴墙")
    check("cam_point_normal(&p, &nrm)" in new, "新建时拿到命中面法线")
    check("climb_wall_fit(&nrm, &p, d, &yaw)" in ghost, "虚线预置同一份贴墙规则")
    yawitem = section(marks, "if (act == C_YAW) {", "\n  if (act == C_MOVE)")
    check("climb_wall_fit(&nrm, &hp, 0.0f, &ny)" in yawitem, "「朝向」项：准星对着墙时把已有梯子贴回去")
    check("贴墙对齐" in yawitem and "相机 +180°" in yawitem, "toast 说明这次是按墙还是按相机")

    print("[7] 叠起来的梯子当一列：爬到顶把攀爬状态交给上面那根")
    proc = section(marks, "static void climb_process_one(P pl, P botObj, int bot) {", "\nvoid climb_tick")
    check("player_feet_any(pl, out)" in marks, "体积判定用脚底坐标")
    check("#define CLIMB_CENTER_UP 1.35f" in marks,
          "角色 Transform 比地面/路点系高 1.35 m，跨平台按这个高差补")
    check("int player_feet_any(P pl, V3* out);" in read(os.path.join("src", "ucf.h")),
          "player_feet_any 在 ucf.h 声明")
    body = section(marks, "static int climb_inside(const CLIMB* c, const V3* pos) {", "\n}\n")
    check("float my = 0.35f;" in body and "1.0f" not in body,
          "竖直余量从 1 m 收到 0.35 m（脚底判定不需要再放宽）")
    check("pos.y > top + 1.0f" in proc, "中心已高过顶面 1 m 的那根不再挂状态")
    check("if (!ours && gnd && pos.y > top - 0.15f) continue;" in proc,
          "站在顶面 / 平台上的不挂攀爬（玩家在人机平台上走过去不会被抓）")
    check("top > (cur->p.y + cur->h)" in proc, "同列取顶最高的那根，一路交接到最上面")
    check("if (cs && !ours) return;" in proc, "原生的 climbStair 优先，不抢")
    check("climb: #%d -> #%d handoff" in proc, "交接时写一行日志（能看出爬到哪根）")
    check("climb_bot_path_wants" in proc,
          "人机只在 A* 路径真要上下楼（2.4 m 外的梯子节点）时才挂 climb")

    print("[8] 到顶要能跨上平台")
    land = section(marks, "static int climb_top_landing(P pl, CLIMB* c, const V3* pos, int bot) {", "\n}\n")
    check("if (c->anchorTop < 0) return 0;" in land, "顶上没有接地点就不硬推")
    check("if (dy < -0.50f || dy > 0.85f) return 0;" in land, "只在顶端附近动手")
    check("if (vy > 2.2f || vy < -2.2f) return 0;" in land, "还在往上冲 / 正在掉的时候先不插手")
    check("rise = (c->anchorTopP.y + CLIMB_CENTER_UP) - pos->y;" in land,
          "按到平台站立中心（接地点地面 y + 1.35）的高差算竖直初速")
    check("climb_push(pl, dx, dz, hspd, vup);" in land, "朝接地点跳一把（水平 + 抛物线抬升）")
    check("climb_grace_set(pl, top);" in land, "推完给一段宽限，别马上又挂回体积里")
    check("climb_grace_on(pl)" in proc, "宽限期内不再挂攀爬状态")
    check("climb_grace_clear(pl)" in proc and "pos.y < gtop - 0.45f" in proc,
          "没跨上平台、掉回梯口时取消宽限，允许重新挂（不再一摔到底）")
    push = section(marks, "static void climb_push(P pl, float dx, float dz, float speed, float up) {", "\n}\n")
    check("PL_VELDATA" in push and "PV_VELOCITY" in push, "推力写在 PlayerVelocity.velocity 上")
    check("top exit" in land, "日志写明是从顶上送出去的")

    print("[9] 离线体检脚本")
    tool = os.path.join(UCF_ROOT, "app", "tools", "data", "check_climbs.py")
    check(os.path.isfile(tool), "app/tools/data/check_climbs.py 存在")
    if os.path.isfile(tool):
        tmp = tempfile.mkdtemp(prefix="ucf_climb_")
        edit = os.path.join(tmp, "edit")
        os.makedirs(edit)
        with open(os.path.join(edit, "n0-0000000000000000.txt"), "w", encoding="utf-8") as f:
            f.write("# ucf-navedit v1 fp=n0-0000000000000000\ngrow\n")
            f.write("node add 0.000 0.000 0.000\n")
            f.write("node add 0.000 6.000 0.000\n")
        env = dict(os.environ)
        env["PYTHONIOENCODING"] = "utf-8"

        def run(climb_line):
            with open(os.path.join(edit, "markers.txt"), "w", encoding="utf-8") as f:
                f.write("# ucf_mod markers v1  climb=1\n%s\n" % climb_line)
            p = subprocess.run([sys.executable, tool, tmp], capture_output=True, text=True,
                               encoding="utf-8", errors="replace", env=env)
            return p.returncode, (p.stdout or "") + (p.stderr or "")

        rc, out = run("climb 0.000 0.000 0.000 0.0 1.5 6.0 0.6 2.0 7")
        check(rc == 0, "好梯子（底 0 顶 6，平台点正好在 6）放行")
        rc2, out2 = run("climb 0.000 0.000 0.000 0.0 1.5 4.5 0.6 2.0 7")
        check(rc2 == 1 and "跨不上去" in out2, "顶端差 1.5 m 时明确报「跨不上去」")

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
