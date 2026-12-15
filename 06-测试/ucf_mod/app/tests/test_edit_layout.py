#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：edit\ 三层 output / input / _backup（2026-12-15）。

    edit\output\   游戏运行时读 = 发布源
    edit\input\    来源（走图采样）
    edit\_backup\  备份（_ 开头不进安装包）

1) ucf_paths 的常量与 helpers；
2) 静态：C 插件 / 控制台 / 打包 / 工作台都按新布局找路径；
3) 功能：临时目录里跑 pack_dir / pack_manifest / navdata.find_pack / copy_tree / use_edit_as_final。

跑法：python app/tests/test_edit_layout.py
"""
import importlib.util
import os
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
APP = os.path.join(ROOT, "app")
sys.path.insert(0, APP)

FAIL = []


def ok(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def static_checks():
    print("[1] 静态：路径常量与调用点")
    p = read("app/core/ucf_paths.py")
    for token in ('OUT_SUB = "output"', 'INPUT_SUB = "input"', 'BACKUP_SUB = "_backup"',
                  "def output_dir", "def input_dir", "def backup_dir",
                  "def edit_root_of", "def runtime_dir"):
        ok(token in p, "ucf_paths.py 有 %s" % token)
    core = read("src/ed_core.c")
    ok("segs >= 3" in core, "插件 pack_ok_id 放宽到 3 段（图\\edit\\output）")
    mk = read("src/ed_markers.c")
    ok('"\\\\edit\\\\output"' in mk, "ed_markers 成品退回读 edit\\output\\markers.txt")
    nm = read("src/ed_nmrect.c")
    ok("_backup" in nm, "ed_nmrect 备份写进 _backup")
    sm = read("src/ed_sample.c")
    ok('%s\\\\input\\\\walk_graph' in sm, "ed_sample 走图采样写 input\\walk_graph")
    con = read("app/控制台.pyw")
    ok("P.OUT_SUB" in con and "UCF_PACK" in con, "控制台启动编辑中 UCF_PACK 指到 edit\\output")
    st = read("app/packaging/stage_console.py")
    ok("skip_underscore" in st, "打包跳过 _ 开头目录（_backup 不进包）")
    ok("edit_root, \"output\"" in st or '"output"' in st, "打包 LATEST_EDIT_AS_FINAL 读 edit\\output")
    nv = read("app/workbench/navserver.py")
    ok("P.OUT_SUB" in nv and "_markers_path" in nv, "工作台读 edit\\output 的路线 / markers")
    wp = read("app/tabs/waypoint.py")
    ok("output" in wp and "input" in wp and "_backup" in wp, "人机路点页文案写了 output / input / _backup")
    wk = read("app/tabs/walk/tab.py")
    ok("P.INPUT_SUB" in wk and "P.BACKUP_SUB" in wk, "走图页：采样进 input，备份进 _backup")


def functional_checks():
    print("[2] 功能：临时目录")
    from core import ucf_paths as P
    tmp = tempfile.mkdtemp(prefix="edit_layout_")
    name = "M"
    ed = os.path.join(tmp, name, P.EDIT_SUB)
    od = os.path.join(ed, P.OUT_SUB)
    os.makedirs(os.path.join(ed, P.INPUT_SUB, "walk_graph"))
    os.makedirs(os.path.join(ed, P.BACKUP_SUB, "edit"))
    os.makedirs(od)
    fp = "n0-0000000000000000"
    with open(os.path.join(ed, "manifest.json"), "w", encoding="utf-8") as f:
        f.write('{"fp": "%s", "level": "level9"}' % fp)
    for fn in (fp + ".txt", "markers.txt", "navmesh.bin", "nogen.txt"):
        with open(os.path.join(od, fn), "w", encoding="utf-8") as f:
            f.write("x\n")

    ok(P.edit_dir(name, tmp) == ed, "edit_dir 指向 <图>\\edit")
    ok(P.output_dir(name, tmp) == od, "output_dir 指向 edit\\output")
    ok(P.input_dir(name, tmp) == os.path.join(ed, P.INPUT_SUB), "input_dir 指向 edit\\input")
    ok(P.backup_dir(name, tmp) == os.path.join(ed, P.BACKUP_SUB), "backup_dir 指向 edit\\_backup")
    ok(P.edit_root_of(od) == ed, "edit_root_of(output) = edit")
    ok(P.runtime_dir(ed) == od, "runtime_dir 新布局 = output")

    ed2 = os.path.join(tmp, "M2", P.EDIT_SUB)
    os.makedirs(ed2)
    with open(os.path.join(ed2, fp + ".txt"), "w", encoding="utf-8") as f:
        f.write("x\n")
    ok(P.runtime_dir(ed2) == ed2, "runtime_dir 老布局（edit 根下有 txt）退回 edit")

    from ui import packs
    old_packs = packs.PACKS
    try:
        packs.PACKS = tmp
        ok(packs.pack_dir(name) == od, "packs.pack_dir 返回 output")
        ok(packs.pack_manifest(name).get("fp") == fp, "packs.pack_manifest 从 edit 根读")
        ok(packs.pack_txt(name, fp) == os.path.join(od, fp + ".txt"), "packs.pack_txt 在 output 找路线")
        ok(packs._is_pack_dir(ed), "_is_pack_dir(edit) 认 output 里的路线")
        packs.PACKS = tmp
        packs.pack_dir_legacy = None
        ok(packs.pack_dir("M2") == ed2, "packs.pack_dir 老布局退回 edit")
    finally:
        packs.PACKS = old_packs

    import navdata as ND
    old_root = ND.packs_root
    try:
        ND.packs_root = lambda: tmp
        pdir, man, got = ND.find_pack(name)
        ok(pdir == od and got == fp and man.get("level") == "level9",
           "navdata.find_pack 返回 output 且 manifest 从 edit 根读")
    finally:
        ND.packs_root = old_root

    # 打包：_backup 不进包，LATEST 从 output 覆盖 final
    spec = importlib.util.spec_from_file_location(
        "stage_console", os.path.join(APP, "packaging", "stage_console.py"))
    sc = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(sc)
    src = os.path.join(tmp, "src_tree")
    os.makedirs(os.path.join(src, P._RUNTIME_FIXED[0] if False else "output"))
    os.makedirs(os.path.join(src, "_backup", "edit"))
    os.makedirs(os.path.join(src, "导出"))
    for rel in ("output/a.txt", "_backup/edit/b.bak", "导出/c.txt"):
        with open(os.path.join(src, rel), "w", encoding="utf-8") as f:
            f.write("x")
    dst = os.path.join(tmp, "dst_tree")
    n = sc.copy_tree(src, dst, skip={"导出"}, skip_underscore=True)
    ok(n == 1 and os.path.isfile(os.path.join(dst, "output", "a.txt")),
       "copy_tree 带上 output，跳过 _backup 和 导出")
    ok(not os.path.isdir(os.path.join(dst, "_backup")), "_backup 没进 stage")

    sc.MAPS = os.path.join(tmp, "packmaps")
    sc.STAGE = os.path.join(tmp, "stage")
    m = os.path.join(sc.MAPS, name, P.EDIT_SUB)
    os.makedirs(os.path.join(m, P.OUT_SUB))
    for fn in (fp + ".txt", "navmesh.bin", "markers.txt"):
        with open(os.path.join(m, P.OUT_SUB, fn), "w", encoding="utf-8") as f:
            f.write("out-" + fn)
    with open(os.path.join(m, P.OUT_SUB, "nogen.txt"), "w", encoding="utf-8") as f:
        f.write("")
    n_final = sc.use_edit_as_final(name, fp + ".txt")
    fin = os.path.join(sc.STAGE, "data", "maps", name, "final")
    ok(n_final == 3, "use_edit_as_final 从 edit\\output 取到 3 个文件")
    ok(open(os.path.join(fin, fp + ".txt"), encoding="utf-8").read() == "out-" + fp + ".txt",
       "final 路线内容来自 output")
    ok(os.path.isfile(os.path.join(fin, "nogen.txt")), "final 补了 nogen.txt")


def main():
    static_checks()
    functional_checks()
    print("")
    if FAIL:
        print("失败 %d 项：" % len(FAIL))
        for x in FAIL:
            print("  - " + x)
        return 1
    print("全部通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
