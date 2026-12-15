#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""控制台 0.2 安装包数据分拣：把用户 + 开发者运行需要的文件放进 stage。

用法：
    python app\packaging\stage_console.py

输出：
    build_console\stage\
        data\maps\...       地图 / 编辑中草稿 / 成品
        run\payload\...     加载器 + 插件
        run\gamepatch\...   所有启用补丁（跳过 _archive）
        .ucfroot

0.2 起开发者身份可直接在 exe 里编辑 / 发布，所以 edit\ 整个目录都带，
但 edit\ 下以 _ 开头的目录（_backup\ 等）一律不带 —— 备份不发给用户。
（导出证据、_inbox、_archive、native、workbench-data、tests、tools 仍不带）。
"""
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

APP = os.path.join(ROOT, "app")
if APP not in sys.path:
    sys.path.insert(0, APP)
from ui.consts import APP_VERSION  # noqa: E402

STAGE = os.path.join(ROOT, "build_console", "stage")
MAPS = os.path.join(ROOT, "data", "maps")
RUN = os.path.join(ROOT, "run")

#: 用户包要带「当前编辑中」而不是旧成品的图。
#: 2026-12-05：storm 的旧 final 是 268 点 / 496 边，用户当前编辑中是 12 点 / 15 边；
#: 打包时用 edit\output\<路由>.txt + edit\output\navmesh.bin + markers.txt 覆盖 stage 里的 final 副本。
LATEST_EDIT_AS_FINAL = {
    "10_Nano30_Storm飓风危城": "n0-0000000000000000.txt",
}


def copy_file(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copy2(src, dst)


def remove_stage():
    r"""删 stage 前先去掉只读位：final\*.txt 从工程复制过来时是 444。"""
    if not os.path.isdir(STAGE):
        return
    for base, _dirs, files in os.walk(STAGE):
        for fn in files:
            try:
                os.chmod(os.path.join(base, fn), 0o666)
            except OSError:
                pass
    shutil.rmtree(STAGE)


def use_edit_as_final(name, route_name):
    r"""把当前编辑中的路线和可走面覆盖到 stage 的 final 副本。

    只改 stage，不动工程里的 final。目标文件从项目 final 复制过来时带只读位，
    覆盖前先去掉只读，否则 Windows 上 copy2 会失败。
    """
    edit_root = os.path.join(MAPS, name, "edit")
    edit_dir = os.path.join(edit_root, "output")
    if not os.path.isdir(edit_dir):
        edit_dir = edit_root                 # 旧布局：运行时文件还在 edit 根下
    final_dir = os.path.join(STAGE, "data", "maps", name, "final")
    os.makedirs(final_dir, exist_ok=True)
    n = 0
    for fn in (route_name, "navmesh.bin", "markers.txt"):
        src = os.path.join(edit_dir, fn)
        if not os.path.isfile(src):
            continue
        dst = os.path.join(final_dir, fn)
        if os.path.exists(dst):
            try:
                os.chmod(dst, 0o666)
            except OSError:
                pass
        copy_file(src, dst)
        n += 1
    ng = os.path.join(final_dir, "nogen.txt")
    if not os.path.isfile(ng):
        with open(ng, "w", encoding="utf-8", newline="\n") as f:
            f.write("")
    return n


def copy_tree(src, dst, skip=(), skip_underscore=False):
    if not os.path.isdir(src):
        return 0
    n = 0
    for base, dirs, files in os.walk(src):
        dirs[:] = [d for d in dirs if d not in skip and not d.startswith("__pycache__")
                   and not (skip_underscore and d.startswith("_"))]
        rel = os.path.relpath(base, src)
        out = dst if rel == "." else os.path.join(dst, rel)
        os.makedirs(out, exist_ok=True)
        for fn in files:
            if fn.endswith((".pyc", ".pyo")):
                continue
            shutil.copy2(os.path.join(base, fn), os.path.join(out, fn))
            n += 1
    return n


def main():
    remove_stage()
    os.makedirs(STAGE, exist_ok=True)

    # 工程根标记：源码运行和冻结运行的兜底。
    ucfroot = os.path.join(ROOT, ".ucfroot")
    if os.path.isfile(ucfroot):
        copy_file(ucfroot, os.path.join(STAGE, ".ucfroot"))

    # 地图：00_公共 全带；每张图只带 edit 的 map/navmesh/markers + final 全带。
    maps_stage = os.path.join(STAGE, "data", "maps")
    common = os.path.join(MAPS, "00_公共")
    n_common = copy_tree(common, os.path.join(maps_stage, "00_公共"))
    n_maps = 0
    n_final = 0
    n_override = 0
    for name in sorted(os.listdir(MAPS)):
        if name.startswith("_") or name == "00_公共":
            continue
        src = os.path.join(MAPS, name)
        if not os.path.isdir(src):
            continue
        # 开发者身份要能直接改草稿 / 发布，edit\ 整目录都带；导出证据不带。
        # 2026-12-15：edit\ 下以 _ 开头的目录（_backup\）不带 —— 备份不进安装包。
        n_maps += copy_tree(os.path.join(src, "edit"), os.path.join(maps_stage, name, "edit"),
                            skip={"导出"}, skip_underscore=True)
        final = os.path.join(src, "final")
        if os.path.isdir(final):
            n_final += copy_tree(final, os.path.join(maps_stage, name, "final"))
        route_name = LATEST_EDIT_AS_FINAL.get(name)
        if route_name:
            n_override += use_edit_as_final(name, route_name)

    # 部署弹药：payload 全带（_rescue 是旧回滚，不带）；gamepatch 只跳过 _archive。
    n_payload = copy_tree(os.path.join(RUN, "payload"), os.path.join(STAGE, "run", "payload"),
                          skip={"_rescue"})
    n_patch = copy_tree(os.path.join(RUN, "gamepatch"), os.path.join(STAGE, "run", "gamepatch"),
                        skip={"_archive"})

    print("控制台 %s 数据分拣完成：%s" % (APP_VERSION, STAGE))
    print("  公共文件 %d / 编辑中文件 %d / 成品文件 %d / 编辑中覆盖成品 %d / payload %d / gamepatch %d"
          % (n_common, n_maps, n_final, n_override, n_payload, n_patch))
    print("  地图目录：%s" % maps_stage)
    print("  部署目录：%s" % os.path.join(STAGE, "run"))
    return 0


if __name__ == "__main__":
    sys.exit(main())
