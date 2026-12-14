#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：走图「一段一文件」+ 撤销上次安装（2026-12-14）。

跑法：python app/tests/test_walk_session.py

查三件事：
  1) 插件：每点一次「开始走图」新开 seg_时间.txt，清空内存、不读上一段；换图直接结束本段；
  2) 控制台：列出 seg_*.txt，生成只装选中的那一段；
  3) 撤销：装前写 .last_install.json，撤销按它还原现役 / 成品。
"""
import os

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


c = read(os.path.join("src", "ed_sample.c"))
tab = read(os.path.join("app", "tabs", "walk", "tab.py"))

print("[1] 插件：一段一文件")
ok("seg_%04d%02d%02d-%02d%02d%02d.txt" in c, "开场新建 seg_时间.txt")
ok("static void wg_reset(void)" in c, "开走时清空内存")
ok("wg_load" not in c, "不再读回上一段的点")
ok("wg_stop(\"map change\")" in c, "换图直接结束本段，不并到新图")
ok("新的一段，0 点起" in c, "开走提示写明是新的一段")

print("[2] 控制台：按段生成")
ok("refresh_walk_segments" in tab and "seg_" in tab, "列出 seg_*.txt")
ok("wk_seg_var" in tab and "wk_seg" in tab, "下拉框选段")
ok("生成并安装（本段）" in tab or "本段" in tab, "按钮写明只装本段")
ok("生成时只装这一段，和别的段无关" in tab, "段信息写明互不影响")
ok("walk_make_all" not in tab, "没有「全部重新生成」了")

print("[3] 撤销上次安装")
ok("def walk_undo(" in tab, "撤销入口")
ok(".last_install.json" in tab and "live_existed" in tab, "装前记录现役包状态")
ok("shutil.copy2(lb, live)" in tab, "有备份就还原现役包")
ok("安装前本来没有现役包" in tab, "原来没有包时删掉这次装的")
ok("write_nav_cmd(\"apply\"" in tab, "撤销后发重载命令")

print("")
if FAIL:
    print("失败 %d 项：" % len(FAIL))
    for f in FAIL:
        print("  - " + f)
    raise SystemExit(1)
print("全部通过")