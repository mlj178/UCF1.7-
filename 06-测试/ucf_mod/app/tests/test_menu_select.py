#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：F2 路点菜单 A 方案（2026-12-10）。

查这几件事：
  1) 页面表：6 个主页 + 3 个子页，主菜单 6 项 + 0 关闭；
  2) 点图 / 路线分开，编辑只剩撤销 / 恢复 / 保存；
  3) F2 里没有视图 / 显示图层，图层开关只在控制台「可视化」；
  4) 数字只选，小键盘 5 / Enter 执行；Delete 只在删除页生效；
  5) 右列 g_menuHint 已建、两列都 UpperLeft；
  6) 守卫区预览用 PG_GUARD，不再用 sub 3 / 10 魔数。

跑法：python app/tests/test_menu_select.py
"""
import os
import re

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
    return src[i:j] if j > i else ""


def items(src, name):
    i = src.find("static const WMI %s[] = {" % name)
    if i < 0:
        return ""
    j = src.find("\n};", i)
    return src[i:j] if j > i else ""


def count_items(block):
    return len(re.findall(r"^\s*\{ \"", block, re.M))


def main():
    ed = read(os.path.join("src", "ed_menu.c"))
    hud = read(os.path.join("src", "ed_hud.c"))
    ucf = read(os.path.join("src", "ucf.h"))
    ghost = read(os.path.join("src", "ed_ghost.c"))
    nav = read(os.path.join("src", "ed_nav.c"))
    consts = read(os.path.join("app", "ui", "consts.py"))

    print("[1] 页面 ID")
    for name in ("PG_MAIN", "PG_POINT", "PG_ROUTE", "PG_MARKS", "PG_GUARD",
                 "PG_NAV", "PG_EDIT", "PG_CROUCHDIR", "PG_DELROUTE",
                 "PG_DELMARK", "PG_COUNT"):
        check(name in ucf, "ucf.h 有 " + name)
    check("PG_COUNT\n};" in ucf or "PG_COUNT" in ucf, "PG_COUNT 在枚举里")

    print("[2] 页面表 / 主菜单")
    check("static const WMP PAGES[PG_COUNT]" in ed, "PAGES 页面表存在")
    check("static const WMI MAIN_ITEMS[]" in ed, "MAIN_ITEMS 存在")
    check(count_items(items(ed, "MAIN_ITEMS")) == 7, "主菜单 7 项（6 + 关闭）")
    for label in ("点图", "路线", "标记", "守卫区", "可走面", "编辑", "关闭菜单"):
        check(('"%s"' % label) in items(ed, "MAIN_ITEMS"), "主菜单有「%s」" % label)
    check(count_items(items(ed, "POINT_ITEMS")) == 5, "点图 5 项（4 + 返回）")
    check(count_items(items(ed, "ROUTE_ITEMS")) == 6, "路线 6 项（5 + 返回）")
    check(count_items(items(ed, "MARKS_ITEMS")) == 12, "标记 12 项（11 + 返回，含中立蹲守点）")
    check(count_items(items(ed, "GUARD_ITEMS")) == 10, "守卫区 10 项（9 + 返回）")
    check(count_items(items(ed, "NAV_ITEMS")) == 6, "可走面 6 项（5 + 返回）")
    check(count_items(items(ed, "EDIT_ITEMS")) == 5, "编辑 5 项（4 + 返回）")
    check(count_items(items(ed, "DIR_ITEMS")) == 6, "蹲守朝向 6 项（5 + 返回）")
    check(count_items(items(ed, "DELROUTE_ITEMS")) == 4, "删除连线 / 跳链 / 接面网 4 项")
    check(count_items(items(ed, "DELMARK_ITEMS")) == 9, "删除标记 9 项")
    check('"移动点位"' in items(ed, "POINT_ITEMS") and '"贴地"' in items(ed, "POINT_ITEMS"),
          "点图有移动 / 贴地")
    check('"双向连线 A↔B"' in items(ed, "ROUTE_ITEMS") and '"跳跃链"' in items(ed, "ROUTE_ITEMS"),
          "路线有双向 / 跳跃链")

    print("[3] 视图 / 显示移出 F2")
    check("WP_LAYERS" not in ed, "菜单里没有旧 WP_LAYERS")
    check("vis_toggle_nodes" not in ed, "菜单里不直接调 vis_toggle_nodes")
    check("g_wpMenuSub == 5" not in ed, "菜单里没有旧 sub 5（显示页）")
    check("PG_VIEW" not in ucf and "PG_VIEW" not in ed, "没有 PG_VIEW 页面")
    check('"显示图层"' not in items(ed, "MAIN_ITEMS"), "主菜单没有「显示图层」")
    check("显示图层只在控制台" in consts, "控制台帮助写明显示只在可视化")

    print("[4] 两列 Text")
    check("UCF_HUD_MenuHint" in hud, "ed_hud 建了 UCF_HUD_MenuHint")
    check("g_menuHint" in hud and "g_menuHint" in ed, "g_menuHint 已建且被菜单使用")
    check("R_TEXT_ALIGN))(g_menu, 0, 0)" in hud, "左列 UpperLeft")
    check("R_TEXT_ALIGN))(g_menuHint, 0, 0)" in hud, "右列 UpperLeft")
    check("g_menuHint, x_string_new(s2)" in ed, "menu_refresh 写右列 s2")
    check("add_pair(s, s2" in ed, "左右列逐行成对追加")

    print("[5] 按键")
    keys = section(ed, "int editor_menu_key(unsigned vk, int ext) {", "void editor_on_key_plain")
    check("if (vk >= '0' && vk <= '9')" in keys, "数字分支存在")
    digit = section(keys, "if (vk >= '0' && vk <= '9')", "if (vk == 'W'")
    check("menu_select(i)" in digit, "数字键只选中")
    check("menu_activate" not in digit, "数字键不执行 menu_activate")
    check("VK_NUMPAD5" in keys and "VK_RETURN" in keys, "小键盘 5 / Enter 执行")
    check("VK_DELETE" in keys and "menu_delete_selected" in keys, "Delete 走删除页判断")
    check('toast_bad("Delete 只在删除页生效")' in keys, "非删除页 Delete 给提示")

    print("[6] 守卫区预览 / 删除")
    check("PG_GUARD" in ghost, "ed_ghost 用 PG_GUARD")
    check("g_wpMenuSubSel == 7" in ghost, "整体移动按新下标 7 预览")
    check("g_wpMenuSub == 10" not in ghost, "不再引用旧守卫点 sub 10")
    check("nav_cut_here" in nav and "nav_cut_through" in ucf, "挖面接口在（nav_cut_here）")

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
