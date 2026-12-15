#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：「生成并安装（本段）」按钮拿对路径，安装回执说的是人话（2026-12-14）。

跑法：python app/tests/test_walk_make_select.py

背景：段下拉框里显示的是文件名（seg_时间.txt），代码却把「显示出来的文件名」
直接当路径去 os.path.isfile，于是永远判成「没选段」，点按钮只在状态行留一句
提示，文件不装、apply 不发。这个用例走 walk_make 的入口（不是线程），确认：
  1) 默认选最新一段，交给线程的是完整路径；
  2) 手动选中旧的一段，交给线程的也是那一段的完整路径；
  3) 没有提前 return 留下的报错文案；
  4) 回执：游戏没开 / 只收到命令 / 已套完 / 指纹不符 / 用户身份，五种文案都对。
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


class Var(object):
    def __init__(self, v=""):
        self.v = v

    def get(self):
        return self.v

    def set(self, v):
        self.v = v


class Widget(object):
    def __init__(self):
        self.text = ""
        self.values = []
        self.state = "normal"

    def configure(self, **kw):
        if "text" in kw:
            self.text = kw["text"]
        if "values" in kw:
            self.values = list(kw["values"])
        if "state" in kw:
            self.state = kw["state"]


class Tab(wt.WalkTab):
    """只搭 walk_make 用得到的那几个部件。"""

    def __init__(self, folder, fp):
        self.wk_state = "idle"
        self.wk_stat = Widget()
        self.wk_seg_stat = Widget()
        self.wk_seg = Widget()
        self.wk_seg_var = Var()
        self.wk_btn_make = Widget()
        self._walk_seg_map = {}
        self._folder = folder
        self._fp = fp

    def current_folder(self):
        return self._folder

    def current_map(self):
        return (self._folder, "label", self._fp)


def autoselect_cases():
    r"""段下拉框：出现新段就自动选中它，手动选了旧段不被顶掉。"""
    print("[1] 段自动选中")
    root = tempfile.mkdtemp(prefix="walk_auto_")
    edir = os.path.join(root, "edit")
    walkdir = os.path.join(edir, "walk_graph")
    os.makedirs(walkdir)
    t = Tab("mapA", "n0-test")

    def put(name, text):
        with open(os.path.join(walkdir, name), "w", encoding="utf-8", newline="\n") as f:
            f.write(text)

    put("seg_20260101-000001.txt", "# ucf-walk-graph v1\nN 0 1.000 0.000 1.000\n")
    t._walk_refresh_segments(walkdir)
    ok(t.wk_seg_var.get() == "seg_20260101-000001.txt", "第一次刷新选中最新一段")

    put("seg_20260101-000002.txt", "# ucf-walk-graph v1\nN 0 2.000 0.000 2.000\n")
    t._walk_refresh_segments(walkdir)
    ok(t.wk_seg_var.get() == "seg_20260101-000002.txt",
       "走完新的一段后自动切到新段（不然装的是上一段）")

    t.wk_seg_var.set("seg_20260101-000001.txt")
    t._walk_refresh_segments(walkdir)
    ok(t.wk_seg_var.get() == "seg_20260101-000001.txt",
       "手动选了旧段，普通刷新不会把它顶掉")


def receipt_cases():
    r"""回执：控制台状态行写的是不是人话（游戏没开 / 收到 / 套完 / 被跳过）。"""
    print("[2] 安装回执")
    d = tempfile.mkdtemp(prefix="walk_receipt_")
    logp = os.path.join(d, "ucf_mod.log")
    wt.find_log = lambda name: logp
    t = object.__new__(wt.WalkTab)

    def say(text):
        with open(logp, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(text) + "\n")

    wt.game_running = lambda *a, **k: False
    say([])
    ok("游戏没开" in t._walk_wait_apply(11, timeout=0.2), "游戏没开时说明「进图自动套用」")

    wt.game_running = lambda *a, **k: True
    say(["2026-12-14 12:50:00 [edit] navcmd: seq=11 cmd=apply pack=m fp=f"])
    ok("正在重载" in t._walk_wait_apply(11, timeout=0.3), "只收到命令时写「正在重载」")

    say(["2026-12-14 12:50:00 [edit] navcmd: seq=11 cmd=apply pack=m fp=f",
         "2026-12-14 12:50:00 [edit] naved: applied 5/5 edits on f (nodes 0 -> 5)"])
    ok("已重载完" in t._walk_wait_apply(11, timeout=0.3), "套用后写「已重载完」")

    say(["2026-12-14 12:50:00 [edit] navcmd: seq=11 cmd=apply pack=m fp=f",
         "2026-12-14 12:50:00 [edit] pack: skip m (want fp x, current y)"])
    ok("指纹对不上" in t._walk_wait_apply(11, timeout=0.3), "指纹不符时说清被跳过")

    say(["2026-12-14 12:50:00 [edit] navcmd: seq=11 cmd=apply pack=m fp=f",
         "2026-12-14 12:50:00 [edit] navcmd: ignored in user role (apply)"])
    ok("用户身份" in t._walk_wait_apply(11, timeout=0.3), "用户身份时提示换开发档")

    say([])
    off = os.path.getsize(logp)
    say(["2026-12-14 12:50:00 [edit] navcmd: seq=11 cmd=apply pack=m fp=f"]
        + ["2026-12-14 12:50:00 [edit] naved: edge add 是重复行 %03d" % i for i in range(200)]
        + ["2026-12-14 12:50:01 [edit] naved: applied 5/5 edits on f (nodes 0 -> 5)"])
    ok("已重载完" in t._walk_wait_apply(11, off, timeout=0.5),
       "命令行后面灌了 200 行日志，回执仍找得到（从写命令前的位置扫）")


def main():
    root = tempfile.mkdtemp(prefix="walk_make_")
    folder = "mapA"
    fp = "n0-test"
    edit = os.path.join(root, "maps", folder, "edit")
    walkdir = os.path.join(edit, "input", "walk_graph")
    os.makedirs(walkdir)
    os.makedirs(os.path.join(edit, "output"), exist_ok=True)
    live = os.path.join(edit, "output", fp + ".txt")
    with open(live, "w", encoding="utf-8", newline="\n") as f:
        f.write("# ucf-navedit v1 fp=%s\ngrow\n" % fp)
    old = os.path.join(walkdir, "seg_20260101-000000.txt")
    new = os.path.join(walkdir, "seg_20260102-000000.txt")
    for p, n in ((old, "N 0 1.000 0.000 1.000\n"), (new, "N 0 2.000 0.000 2.000\n")):
        with open(p, "w", encoding="utf-8", newline="\n") as f:
            f.write("# ucf-walk-graph v1\n" + n)

    started = []

    class ThreadStub(object):
        def __init__(self, target=None, args=(), daemon=None):
            self.target, self.args, self.daemon = target, args, daemon

        def start(self):
            started.append(self.args)

    wt.PACKS = os.path.join(root, "maps")
    wt.threading.Thread = ThreadStub
    wt.game_running = lambda *a, **k: True
    wt._read_status = lambda p: {}

    t = Tab(folder, fp)
    t.walk_make()
    ok(len(started) == 1, "点一次按钮就起一个安装线程")
    if started:
        ok(started[0][2] == new, "默认装最新一段（拿到的是完整路径）")
    ok("先在上面选一段" not in t.wk_stat.text, "没有误判成「没选段」")

    started[:] = []
    t2 = Tab(folder, fp)
    t2._walk_refresh_segments(walkdir)
    t2.wk_seg_var.set(os.path.basename(old))
    t2.walk_make()
    ok(len(started) == 1, "选中旧段也能起线程")
    if started:
        ok(started[0][2] == old, "装的是选中的那一段（旧段）")

    autoselect_cases()
    receipt_cases()

    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for x in FAIL:
            print("  - " + x)
        raise SystemExit(1)
    print("全部通过")


if __name__ == "__main__":
    main()
