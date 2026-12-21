#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：走图生成失败必须留下日志并如实回到界面，不能红一下就消失（2026-12-19）。

跑法：python app/tests/test_walk_install_fail.py

2026-12-19 21:12 沙漠灰第二段累计 8214 条编辑 > 旧上限 8192，walkgraph.py 拒绝导出；
之后 walk_install.log 没有任何记录，用户只能再次找人排查。这里锁定：
  1) _walk_fail 把失败原因写 walk_install.log，同时回调界面显示失败；
  2) walkgraph 子进程非零退出 + 留下旧临时包时，仍判失败、先清旧临时包，不误装旧内容、不发 apply；
  3) 当前导出不再写死旧 --cap 8192，上限由 walkgraph.EDIT_CAP 与插件 NAV_ED_MAX 对齐。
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


class RealStub(wt.WalkTab):
    def __init__(self):
        self.msgs = []
        self.wk_stat = FakeStat()
        self.wk_btn_make = FakeStat()

    def after(self, _ms, fn):
        fn()

    def refresh_walk_segments(self):
        pass

    def _walk_log_size(self):
        return 0

    def _walk_make_done(self, ok_, msg):
        self.msgs.append((ok_, msg))


def main():
    tmp = tempfile.mkdtemp(prefix="walk_fail_")
    logdir = os.path.join(tmp, "log")
    os.makedirs(logdir)
    old_logdir = wt.LOG_DIR
    wt.LOG_DIR = logdir
    try:
        print("[1] 失败回执落盘 + 回到界面")
        t = RealStub()
        wt.WalkTab._walk_fail(t, "生成失败（exit 2）\n输出包 8214 条编辑，超过上限 8192")
        logp = os.path.join(logdir, "walk_install.log")
        logtxt = open(logp, encoding="utf-8").read() if os.path.isfile(logp) else ""
        ok("失败：" in logtxt and "8214" in logtxt and "8192" in logtxt, "失败原因写进 walk_install.log")
        ok(t.msgs and t.msgs[-1][0] is False and "8214" in t.msgs[-1][1], "界面收到失败状态和原始原因")

        print("[2] 导出子进程报错：先清旧临时包，不误装、不发 apply")
        folder = "mapA"; fp = "n0-fail"
        edit = os.path.join(tmp, "maps", folder, "edit")
        walkdir = os.path.join(edit, "input", "walk_graph")
        os.makedirs(walkdir); os.makedirs(os.path.join(edit, "output"), exist_ok=True)
        live = os.path.join(edit, "output", fp + ".txt")
        open(live, "w", encoding="utf-8").write("# old live\ngrow\nnode add 1.000 1.000 1.000\n")
        seg = os.path.join(walkdir, "seg_test.txt")
        open(seg, "w", encoding="utf-8").write("# ucf-walk-graph v1\nN 0 1.000 0.000 1.000\n")
        stale = os.path.join(walkdir, "walk_graph_%s.tmp.txt" % fp)
        open(stale, "w", encoding="utf-8").write("# STALE PACK MUST NOT BE INSTALLED\ngrow\n")
        fake = os.path.join(tmp, "fake_walkgraph.py")
        open(fake, "w", encoding="utf-8").write(
            "import sys\nprint('!! 输出包 90000 条编辑，超过上限 65536：测试用失败')\nsys.exit(2)\n")
        old_tool = wt.WALK_TOOL
        old_packer = wt.PACKS
        wt.WALK_TOOL = fake
        wt.PACKS = os.path.join(tmp, "maps")
        calls = []
        wt.write_nav_cmd = lambda *a, **k: (calls.append(a) or 42)
        t2 = RealStub()
        wt.WalkTab._walk_make_worker_inner(t2, folder, fp, seg, live, "")
        wt.WALK_TOOL = old_tool
        wt.PACKS = old_packer
        ok(t2.msgs and t2.msgs[-1][0] is False and "90000" in t2.msgs[-1][1], "子进程失败如实回到界面")
        ok("失败：" in open(logp, encoding="utf-8").read(), "子进程失败也落安装日志")
        ok(not os.path.exists(stale), "遗留临时包已清理，不会被当成成功结果")
        ok(open(live, encoding="utf-8").read() == "# old live\ngrow\nnode add 1.000 1.000 1.000\n", "现役包完全没动")
        ok(not calls, "失败时不发 apply")
        ok(not os.path.isfile(os.path.join(walkdir, ".last_install.json")), "失败不写撤销记录")

        print("[3] 上限只有一个真相源")
        import re
        tab = open(os.path.join(ROOT, "app", "tabs", "walk", "tab.py"), encoding="utf-8").read()
        wg = open(os.path.join(ROOT, "app", "tools", "geo", "walkgraph.py"), encoding="utf-8").read()
        h = open(os.path.join(ROOT, "src", "ucf.h"), encoding="utf-8", errors="replace").read()
        mh = re.search(r"#define\s+NAV_ED_MAX\s+(\d+)", h)
        mw = re.search(r"^EDIT_CAP\s*=\s*(\d+)", wg, re.M)
        ok(bool(mh) and bool(mw) and mh.group(1) == mw.group(1) == "65536", "插件 NAV_ED_MAX 与导出器 EDIT_CAP 都是 65536")
        ok('"--cap"' not in tab and "'--cap'" not in tab, "控制台不再写死旧 --cap 8192")
        ok('self._walk_fail(msg)' in tab and "失败：" in tab, "安装失败统一走 _walk_fail（落盘 + 界面）")
    finally:
        wt.LOG_DIR = old_logdir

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
