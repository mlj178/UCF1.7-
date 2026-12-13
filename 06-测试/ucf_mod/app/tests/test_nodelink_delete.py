#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：路点菜单「删除接面网」入口（2026-12-12）。

跑法：python app/tests/test_nodelink_delete.py

用户原话：
  「路点菜单中没有删除接面网的菜单，nodelink有的时候也需要删除，给一个删除入口」

旧行为：F2 只有「建立路径 → 接面网」，没有删除项。加错了只能手改草稿里的
nodelink add 行再重进图；现场删不掉，场景里那条绿线也还在。

新行为：
  1) 「路线 → 删除连线 / 跳链 / 接面网」多一项「接面网（点→面）」；
  2) 准星对准绿线（每 0.5 m 采样）或线的起点路点都能选；
  3) 只摘这条「点<->面」连接，同一点上的其它接面网不动；
  4) 插件建的连 UCF_NodeLink / UCF_NodeLinkEnd 一起销毁，草稿行按起点 + 目标精确删；
  5) 原生 NodeLink 打开 deleteConnection 再 Apply，本次会话断开，重进图恢复。

只读、不开窗口。查这几件事：
  1) 菜单项 / 动作号 / 按键分发；
  2) 选线：准星射线 + 绿线采样，退回路点方块；
  3) 删连接：点侧走 nav_conn_set，面网侧走游戏 GraphNode.RemoveConnection
     （nav_conn_set 的强根表只覆盖点图节点，面网节点索引可能越界）；
  4) 草稿行按起点 + 目标删，别误删同一点的另一条；
  5) 插件对象销毁、原生对象只做会话级 deleteConnection；
  6) 菜单标题 / 摘要 / 帮助 / 自检文档。
"""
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
    menu = read(os.path.join("src", "ed_menu.c"))
    nav = read(os.path.join("src", "ed_nav.c"))
    hdr = read(os.path.join("src", "ucf.h"))

    print("[1] 菜单入口")
    route = section(menu, "static const WMI ROUTE_ITEMS[] = {", "\n};")
    delroute = section(menu, "static const WMI DELROUTE_ITEMS[] = {", "\n};")
    check('"删除连线 / 跳链 / 接面网"' in route, "路线页第 5 项改名，写明接面网")
    check('"接面网（点→面）"' in delroute, "删除页有「接面网（点→面）」")
    check("OP_DEL_NODELINK" in delroute, "该行走 OP_DEL_NODELINK")
    check("OP_DEL_NODELINK" in menu, "动作号已定义")
    check(menu.count("nav_nodelink_delete_here();") >= 2, "5 / Enter 和 Delete 两个入口都接上")
    check("void nav_nodelink_delete_here(void);" in hdr, "ucf.h 有声明")
    check("case OP_DEL_NODELINK:" in section(menu, "static void menu_do(", "static void menu_activate"),
          "menu_do 分发新动作")
    check("case OP_DEL_NODELINK:" in section(menu, "static int menu_delete_selected", "\n}\n"),
          "Delete 键分发新动作")

    print("[2] 选线：绿线优先，路点兜底")
    pick = section(nav, "static int nav_pick_nodelink(V3* outP, V3* outQ, const char* who, const char* failMsg) {", "\n}\n")
    check("cam_xray(&o, &d)" in pick, "用屏幕中心射线")
    check("nav_nodelink_vis_refresh();" in pick, "先按场景里的 NodeLink 重建端点表")
    check("g_nlVisA[i]" in pick and "g_nlVisB[i]" in pick, "按绿线两端采样")
    check("steps = (int)(len / 0.5f);" in pick, "每 0.5 m 采样")
    check("nav_pick_menu(who, failMsg)" in pick, "线没压中时退回按路点方块选")
    check("两端都是路点" in pick, "点<->点连线不在这里删，提示用点图连线")
    check("这条路线上没有接面网" in pick, "整条路线都没接面网时明确提示")
    check("nav_find_any(g, &op, 0.05f) >= 0" in pick, "连的是路点就不当成面网目标")
    check("nav_route_linked_point(g, i, &rp, &rf)" in pick,
          "准星压住路线中间的点：沿连线找真正接了面网的那个点")
    check("面网那头贴着另一个路点" in pick,
          "两头都贴着路点时按连接表认出面网那头，不再一律拒绝")

    print("[3] 删连接：点侧 nav_conn_set，面网侧走游戏 API")
    dele = section(nav, "void nav_nodelink_delete_here(void) {", "\n}\n")
    check("nav_conn_set(pn, found, 0)" in dele, "点侧摘连接")
    check("nav_remove_conn_via_api(found, pn)" in dele, "面网侧走 GraphNode.RemoveConnection")
    rm = section(nav, "static int nav_remove_conn_via_api(P nd, P other) {", "\n}\n")
    check('x_class_get_method_from_name(cls, "RemoveConnection", 1)' in rm, "按名字找 RemoveConnection")
    check("x_class_get_parent" in rm, "沿继承链找（方法可能在基类）")
    check("x_runtime_invoke(m, nd, args, &exc)" in rm, "runtime_invoke 调游戏方法")
    check("nav_conn_set(found, pn, 0)" not in dele,
          "不在面网节点上用 nav_conn_set（g_connRoot 索引会越界，连接数组失去强根）")
    check("foreign == 1" in dele, "目标对不上时只在唯一外图连接时兜底")
    check("float bestd = 1.0f;" in dele and "d2 = nav_d2(&op, &q);" in dele,
          "按目标坐标取 1 m 内最近的一条，同点其它线不动")

    print("[4] 草稿行 / 已建标记")
    drop = section(nav, "static int nav_manual_line_drop_target(const V3* p, const V3* q) {", "\n}\n")
    check("g_manualTOn[i] && nav_d2(&g_manualT[i], q) <= 2.25f" in drop,
          "带目标的行按目标匹配（1.5 m 内）")
    check("drop = !g_manualTOn[i];" in drop, "没有目标列的老行按起点删")
    check("nav_manual_line_drop_target(&p, &q)" in dele, "删除时按起点 + 目标删行")
    check("if (!nav_manual_line_has(&p)) nav_manual_seen_drop(&p);" in dele,
          "同点还有别的接面网时不清「已建过」标记，避免图重扫重复建")
    sd = section(nav, "static void nav_manual_seen_drop(const V3* p) {", "\n}\n")
    check("g_nlSeenN = j;" in sd, "seen 表就地压实")

    print("[5] 插件对象 / 原生对象")
    check("typedef struct { V3 p, q; P go, end, nl; } NLGO;" in nav, "有插件 NodeLink 对象表")
    mk = section(nav, "static int make_nodelink(V3 a, V3 b) {", "\n}\n")
    check("g_nlGo[g_nlGoN].go = goA;" in mk and "g_nlGo[g_nlGoN].end = goB;" in mk,
          "建的时候记下起点 / 终点两个对象")
    check("g_nlGo[g_nlGoN].nl = nl;" in mk, "同时记下组件指针，原生扫描时跳过")
    check("R_DESTROY))(g_nlGo[i].go" in dele and "R_DESTROY))(g_nlGo[i].end" in dele,
          "删除时两个对象都销毁（否则绿线还在）")
    check("*(unsigned char*)((char*)c + 0x29) = 1;" in dele, "原生 NodeLink 打开 deleteConnection")
    check("R_NL_APPLY))(c, 0);" in dele, "原生 NodeLink 再 Apply 断边，OnPostScan 不会加回来")
    vis = section(nav, "int nav_nodelink_vis_refresh(void) {", "\n}\n")
    check("+ 0x29)) continue;" in vis, "可视化跳过已标记删除的原生线")
    check('nav_floodfill("nodelink del")' in dele, "删完重算连通块")
    check("if (lines || ngo) editor_dirty_nav();" in dele,
          "只有改了草稿才点亮未保存；原生会话级删除不写盘")
    check("g_visDirty = 1;" in dele, "删完立刻重建可视化：紫色路线当场变回蓝色")
    unlink = section(nav, "void nav_unlink_here(void) {", "\n}\n")
    check("nav_refresh(g);" in unlink, "断点图连线后也重建，拆出去的半截变回蓝色")

    print("[6] 菜单文字")
    check("删除连线 / 跳链 / 接面网 › 选类型" in menu, "删除页标题写明接面网")
    check('"%d 边 · 接面网 %d · 命中后 5 / Delete 删"' in menu, "删除页摘要显示接面网条数")
    check("接面网是点→面的绿线" in menu, "页面帮助说明绿线和起点路点都能选")

    print("[7] 文档")
    check(os.path.isfile(os.path.join(UCF_ROOT, "docs", "record", "删除接面网_2026-12-12.md")),
          "改动记录 docs/record/删除接面网_2026-12-12.md")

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
