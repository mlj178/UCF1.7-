#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：走图「生成并安装」线程真的会写文件、发 apply（2026-12-14）。

跑法：python app/tests/test_walk_install.py

背景：12-14 中午控制台安装线程里残留了一个已删除的变量，点「生成并安装」时线程直接
抛 NameError 死掉：文件没写、apply 也没发，表现就是「点了没反应、没显示、没生效」。
这个用例用桩替掉界面，真跑一遍 _walk_make_worker_inner，确认：
  1) 现役点图被更新（旧点 + 这一段的新点）；
  2) 成品 walk_graph_<指纹>.txt 生成；
  3) .last_install.json 写了；
  4) write_nav_cmd("apply", folder, fp) 被调用。
"""
import importlib.util
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
sys.path.insert(0, os.path.join(ROOT, "app"))
sys.path.insert(0, os.path.join(ROOT, "app", "tools", "geo"))

FAIL = []


def ok(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


spec = importlib.util.spec_from_file_location(
    "walk_tab", os.path.join(ROOT, "app", "tabs", "walk", "tab.py"))
wt = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wt)


class FakeStat(object):
    def configure(self, **kw):
        pass


class Stub(object):
    def __init__(self):
        self.msgs = []
        self.wk_stat = FakeStat()

    def after(self, _ms, fn):
        fn()

    def refresh_walk_segments(self):
        pass

    def _walk_make_done(self, ok_, msg):
        self.msgs.append((ok_, msg))

    def _walk_wait_apply(self, seq, log_off=0, timeout=2.5):
        return "命令 #%d（测试桩：不等回执）" % seq

    def _walk_log_size(self):
        return 0

    def _walk_note_install(self, *a):
        pass


def main():
    d = tempfile.mkdtemp(prefix="walk_worker_")
    edit = os.path.join(d, "edit")
    walkdir = os.path.join(edit, "walk_graph")
    os.makedirs(walkdir)
    fp = "n0-test"
    live = os.path.join(edit, fp + ".txt")
    with open(live, "w", encoding="utf-8", newline="\n") as f:
        f.write("# ucf-navedit v1 fp=n0-test\ngrow\nnode add 0.000 1.480 0.000\n")
    seg = os.path.join(walkdir, "seg_test.txt")
    with open(seg, "w", encoding="utf-8", newline="\n") as f:
        f.write("# ucf-walk-graph v1 gap=2.00 slopegap=0.80 dup=0.35 link=6.00 rise=0.60"
                " ny=0.70 flat=0.96 sect=8\n"
                "N 0 2.000 0.000 2.000\nN 1 4.000 0.000 4.000\nE 0 1 walk\n")

    s = Stub()
    calls = []
    wt.write_nav_cmd = lambda *a, **k: (calls.append(a) or 42)
    wt.WalkTab._walk_make_worker_inner(s, "folder", fp, seg, live, "")

    text = open(live, encoding="utf-8", errors="replace").read()
    ok(s.msgs and s.msgs[0][0], "线程正常结束（没有抛异常）")
    ok(text.count("node add ") == 3, "现役点图 = 旧 1 点 + 本段 2 点")
    ok(os.path.isfile(os.path.join(edit, "walk_graph_%s.txt" % fp)), "成品包生成")
    ok(os.path.isfile(os.path.join(walkdir, ".last_install.json")), "撤销记录写了")
    ok(calls and calls[0][0] == "apply" and calls[0][1] == "folder" and calls[0][2] == fp,
       "发了 apply（游戏里 0.5 s 内重载）")

    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for f in FAIL:
            print("  - " + f)
        raise SystemExit(1)
    print("全部通过")


if __name__ == "__main__":
    main()