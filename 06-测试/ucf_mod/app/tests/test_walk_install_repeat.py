#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：走图「生成并安装」重复点击不丢原备份，回执按真实内容说话（2026-12-19）。

跑法：python app/tests/test_walk_install_repeat.py

背景：2026-12-19 沙漠灰205 点「生成并安装」后游戏里看不到新点。路线本身已写进现役包并重载，
但控制台第二次点击时只比 .last_install.json 的段路径，就报「现役包内容没变」；同时把第一次
安装前的备份和撤销记录覆盖成刚装完的自己。这里锁定：
  1) 生成结果与现役包字节不同 -> 正常备份 / 覆盖 / 写撤销记录；
  2) 再点一次、生成结果逐字节相同 -> 不重写现役、不再造备份、不改撤销记录，但仍发 apply 让游戏重载；
  3) 改过走图段、生成结果真的变了 -> 再正常备份安装一次。
"""
import importlib.util
import json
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
        self.closed = False

    def after(self, _ms, fn):
        if self.closed:
            return
        fn()

    def refresh_walk_segments(self):
        pass

    def _walk_make_done(self, ok_, msg):
        self.msgs.append((ok_, msg))

    def _walk_wait_apply(self, seq, log_off=0, timeout=2.5):
        return "命令 #%d 已重载完（测试桩），路线已重载" % seq

    def _walk_log_size(self):
        return 0

    def _walk_note_install(self, *a):
        pass


def slurp(path):
    with open(path, "rb") as f:
        return f.read()


def main():
    d = tempfile.mkdtemp(prefix="walk_repeat_")
    edit = os.path.join(d, "edit")
    walkdir = os.path.join(edit, "input", "walk_graph")
    bakdir = os.path.join(edit, "_backup", "walk_graph")
    os.makedirs(walkdir)
    fp = "n0-repeat"
    made = os.path.join(edit, "input", "walk_graph_%s.txt" % fp)
    live = os.path.join(edit, "output", "%s.txt" % fp)
    os.makedirs(os.path.dirname(live))
    baseline = ("# ucf-navedit v1 fp=n0-repeat\ngrow\nnode add 0.000 1.480 0.000\n").encode("utf-8")
    with open(live, "wb") as f:
        f.write(baseline)
    seg = os.path.join(walkdir, "seg_test.txt")
    with open(seg, "w", encoding="utf-8", newline="\n") as f:
        f.write("# ucf-walk-graph v1 gap=2.00 slopegap=0.80 dup=0.35 link=6.00 rise=0.60"
                " ny=0.70 flat=0.96 sect=8\n"
                "N 0 2.000 0.000 2.000\nN 1 4.000 0.000 4.000\nE 0 1 walk\n")

    calls = []
    wt.write_nav_cmd = lambda *a, **k: (calls.append(a) or 42)
    s = Stub()
    recf = os.path.join(walkdir, ".last_install.json")

    print("[1] 第一次安装：内容变了，写盘并记撤销")
    wt.WalkTab._walk_make_worker_inner(s, "folder", fp, seg, live, "")
    first_live = slurp(live)
    ok(s.msgs and s.msgs[0][0], "第一次安装正常完成")
    ok(first_live != baseline and first_live.count(b"node add ") == 3, "现役包真的从 1 点变成 3 点")
    ok(os.path.isfile(recf), "第一次安装写了 .last_install.json")
    rec1 = json.load(open(recf, encoding="utf-8"))
    ok(rec1.get("live_backup") and slurp(rec1["live_backup"]) == baseline,
       "撤销记录指向安装前的原始现役包")
    ok("备份：" in s.msgs[-1][1] and "逐字节相同" not in s.msgs[-1][1], "首次回执报真实备份，不提示重复")
    ok(calls and calls[-1][0] == "apply", "第一次安装发了 apply")
    baks1 = sorted(os.listdir(bakdir)) if os.path.isdir(bakdir) else []
    rec_bytes1 = slurp(recf)

    print("[2] 内容没变时再点一次：不覆盖现役、备份、撤销记录")
    s2 = Stub()
    wt.WalkTab._walk_make_worker_inner(s2, "folder", fp, seg, live, "")
    ok(s2.msgs and s2.msgs[0][0], "重复安装正常完成")
    ok("逐字节相同" in s2.msgs[-1][1] and "没有重写现役包" in s2.msgs[-1][1],
       "回执按真实字节说明这次没有重写现役包")
    ok("游戏里看不出变化是正常的" not in s2.msgs[-1][1], "不再按段路径武断说「看不出变化正常」")
    ok(slurp(live) == first_live, "现役包字节不变")
    ok(slurp(recf) == rec_bytes1, "撤销记录没被第二次点击覆盖")
    baks2 = sorted(os.listdir(bakdir)) if os.path.isdir(bakdir) else []
    ok(baks2 == baks1, "备份目录没有为重复内容再造一份")
    ok(slurp(rec1["live_backup"]) == baseline, "原来的撤销备份仍然可还原到基线")
    ok(calls[-1][0] == "apply" and len(calls) == 2, "重复点击仍发 apply，让游戏重载并重画现有路线")
    ok(os.path.isfile(made) and slurp(made) == first_live, "成品与现役一致")

    print("[3] 段里真的多了新点：再按正常安装更新")
    with open(seg, "a", encoding="utf-8", newline="\n") as f:
        f.write("N 2 6.000 0.000 6.000\nE 1 2 walk\n")
    s3 = Stub()
    wt.WalkTab._walk_make_worker_inner(s3, "folder", fp, seg, live, "")
    third_live = slurp(live)
    ok(s3.msgs and s3.msgs[0][0], "改过段后安装正常完成")
    ok(third_live != first_live and third_live.count(b"node add ") == 4, "现役包从 3 点更新到 4 点")
    ok(slurp(recf) != rec_bytes1, "内容真的变了，撤销记录跟着更新")
    rec3 = json.load(open(recf, encoding="utf-8"))
    ok(rec3.get("live_backup") and slurp(rec3["live_backup"]) == first_live,
       "这次撤销备份保存的是上一份现役包")
    ok("逐字节相同" not in s3.msgs[-1][1] and "备份：" in s3.msgs[-1][1], "回执报真实安装")

    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for x in FAIL:
            print("  - " + x)
        return 1
    print("全部通过")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
