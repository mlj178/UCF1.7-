#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""自检：3D 相机位置回投俯视图、坐标标记日志、侧栏汉堡折叠。

静态检查前端/服务端的接线，再用临时目录跑一遍标记的增 / 删 / 编号递增。
不碰真实的 log/waypoint-marks，也不需要游戏或浏览器。
跑法：python tests/test_workbench_marks.py
"""
import importlib.util
import os
import shutil
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)
PROJ = UCF_ROOT


def read(rel):
    with open(os.path.join(PROJ, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def load_server():
    path = os.path.join(PROJ, "app", "workbench", "navserver.py")
    spec = importlib.util.spec_from_file_location("ucf_navserver_marks_test", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def main():
    html = read(os.path.join("app", "workbench", "web", "nav-studio.html"))
    js = read(os.path.join("app", "workbench", "web", "nav-studio-app.js"))
    css = read(os.path.join("app", "workbench", "web", "nav-studio.css"))
    server = read(os.path.join("app", "workbench", "navserver.py"))
    navview = read(os.path.join("app", "workbench", "web", "navview.html"))

    # ---- 俯视图：3D 相机透明层 + 开关 + 标记数 ----
    for key in ('id="cvCam"', 'id="markChip"', 'data-toggle="cam3"'):
        assert key in html, "nav-studio.html 丢了 " + key
    for key in ("function drawCamOverlay", "function drawLiveCam2D", "function drawSavedMarks2D",
                "ucf === 'cam'", "ucf === 'marks'", "&map=' + encodeURIComponent"):
        assert key in js, "nav-studio-app.js 丢了 " + key
    assert "ctxOf(cv)" in js and "viewOf(main)" in js, "俯视相机层没有复用同一套画布变换"
    assert "drawCamOverlay();" in js, "drawAll 没有重画相机层"

    # ---- 侧栏汉堡折叠 ----
    for key in ('id="btnSide"', 'class="nl"'):
        assert key in html, "nav-studio.html 丢了 " + key
    for key in ("function setSideCollapsed", "STORAGE_SIDE", "side-collapsed"):
        assert key in js, "nav-studio-app.js 丢了 " + key
    assert "body.side-collapsed .side" in css, "nav-studio.css 没有折叠样式"

    # ---- 服务端：唯一写入口 /api/marks ----
    for key in ('MARK_DIR = os.path.join(LOG_DIR, "waypoint-marks")',
                "def mark_key", "def read_marks", "def add_mark", "def delete_mark",
                'if path == "/api/marks"', 'if u.path != "/api/marks"', 'action == "add"'):
        assert key in server, "navserver.py 丢了 " + key
    assert "只提供坐标标记写入" in server, "navserver.py 的写接口边界说明丢了"

    # ---- 3D 侧栏：标记按钮 / 面板 / 相机回传 ----
    for key in ('id="markPanel"', 'id="b3-mark"', 'id="b3-marks"', 'id="markList"',
                "function addMark", "function deleteMark", "function loadMarks",
                "function drawMarks3", "function postCamToParent", 'ucf: "cam"', 'ucf: "marks"'):
        assert key in navview, "navview.html 丢了 " + key
    assert 'if (k === "m")' in navview, "3D 里没有 M 键标记"
    assert "log/waypoint-marks/" in navview, "3D 面板没写日志路径"

    # ---- 临时目录跑一遍真实读写，别碰工程 log ----
    mod = load_server()
    tmp = tempfile.mkdtemp(prefix="ucf-marks-test-")
    old_dir = mod.MARK_DIR
    mod.MARK_DIR = tmp
    try:
        assert mod.mark_key("新寂静村") == "新寂静村"
        assert mod.mark_key("../evil") == ""
        assert mod.mark_key("CON") == ""
        assert mod.mark_key("a/b") == ""

        r1 = mod.add_mark({"map": "新寂静村", "x": 1.2345, "y": 2.5, "z": -3.5,
                           "yaw": 0.5, "pitch": -0.1, "level": "level10", "fp": "n180-test"})
        assert r1["ok"] and r1["mark"]["id"] == 1, "第一个标记编号不是 1"
        assert r1["nextId"] == 2
        p = os.path.join(tmp, "新寂静村.log")
        assert os.path.isfile(p), "没有生成 log/waypoint-marks/新寂静村.log"
        text = open(p, "r", encoding="utf-8").read()
        assert "# map\t新寂静村" in text and "# level\tlevel10" in text, "日志头没写地图/关卡"
        assert "1\t" in text and "1.234" in text, "日志行没有序号/坐标"

        r2 = mod.add_mark({"map": "新寂静村", "x": 4, "y": 5, "z": 6})
        assert r2["mark"]["id"] == 2, "第二个标记编号不是 2"

        r3 = mod.delete_mark({"map": "新寂静村", "id": 1})
        assert [m["id"] for m in r3["marks"]] == [2], "删除 #1 后剩下的编号不对"

        r4 = mod.add_mark({"map": "新寂静村", "x": 7, "y": 8, "z": 9})
        assert r4["mark"]["id"] == 3, "删空后编号不应复用（期望 3，实际 %s）" % r4["mark"]["id"]
        assert r4["nextId"] == 4
        try:
            mod.delete_mark({"map": "新寂静村", "id": 99})
            raise AssertionError("删除不存在的编号没有报错")
        except ValueError:
            pass
    finally:
        mod.MARK_DIR = old_dir
        shutil.rmtree(tmp, ignore_errors=True)

    print("OK: 3D 相机回投俯视图 + 坐标标记日志（增/删/编号递增）+ 侧栏汉堡折叠")


if __name__ == "__main__":
    main()
