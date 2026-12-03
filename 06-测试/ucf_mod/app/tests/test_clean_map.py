#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：「清理这张图…」五个维度各删各的（2026-12-03）。

用户「删除本图草稿只删路点，维度太少」。这里锁住五件事：

    路点草稿   <图>\edit\<指纹>.txt（含 .bak-rec- / .bak-jump-）
    草稿元数据 manifest.json / nogen.txt
    本图标记   edit\markers.txt + 成品目录 final\markers.txt（成品档优先读后者）
    可走面     edit\navmesh.bin（删完把 native\navmesh.bin 复制回来）
    跟随采样   edit\ground_samples.txt

静态部分读源码；功能部分在临时目录里真跑一遍，确认：
清掉的是该清的，map.json / bake\ / 成品 <指纹>.txt 一件不动，回收站按类别分目录。

跑法：python app/tests/test_clean_map.py
"""
import importlib.util
import os
import shutil
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

APP = os.path.join(ROOT, "app")


def read(*parts):
    with open(os.path.join(ROOT, *parts), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def static_checks():
    packs = read("app", "ui", "packs.py")
    way = read("app", "tabs", "waypoint.py")

    # ---- 五个维度都在，顺序固定 ----
    for key, title in (("draft", "路点草稿"), ("meta", "草稿元数据"), ("markers", "本图标记"),
                       ("navmesh", "可走面"), ("samples", "跟随采样")):
        assert '"%s"' % key in packs, "packs.py 缺维度键：%s" % key
        assert title in packs, "packs.py 缺维度名：%s" % title
    assert "def clean_state" in packs, "缺 clean_state（五个维度的现状）"
    assert "def clean_map" in packs, "缺 clean_map（总入口）"
    assert "def ask_clean_map" in packs, "缺 ask_clean_map（勾选弹窗）"
    assert "def do_clean_map" in packs, "缺 do_clean_map（按勾选执行）"
    assert "def clean_navmesh" in packs, "缺 clean_navmesh"
    assert "def clean_samples" in packs, "缺 clean_samples"
    # 卡片上四个单项按钮各有一个处理函数
    assert "def clean_draft" in packs, "缺单项：清理路点草稿（clean_draft）"
    assert "def clean_meta" in packs, "缺单项：清理草稿元数据（clean_meta）"
    assert "def clean_navmesh_btn" in packs, "缺单项：清理可走面（clean_navmesh_btn）"
    meta_body = packs[packs.index("def clean_meta"):packs.index("def clean_navmesh_btn")]
    assert "nogen.txt 没了" in meta_body, "只删元数据的确认框没写 nogen 的后果"
    assert "仍算「有草稿」" in meta_body, "只删元数据的确认框没写「图仍算有草稿」"
    assert "def navmesh_path" in packs and "def native_navmesh_path" in packs, "可走面路径不全"
    assert "def samples_path" in packs, "缺跟随采样路径"

    # ---- 每类进自己的回收站，不真删 ----
    for sub in ("markers_trash", "navmesh_trash", "samples_trash"):
        assert sub in packs, "回收站少了 %s" % sub
    assert "pack_trash" in read("app", "core", "navdata.py"), "草稿回收到 pack_trash 丢了"
    rm = packs[packs.index("def clean_navmesh"):packs.index("def clean_samples")]
    assert "shutil.copy2(nat, p)" in rm, "删可走面没把 native\\navmesh.bin 退回"
    sp = packs[packs.index("def clean_samples"):packs.index("def clean_map")]
    assert "shutil.move(" in sp and "os.remove(" not in sp, "删采样不是挪走"

    # ---- 标记：edit 和 final 两份都要清 ----
    mk = packs[packs.index("def clear_markers"):packs.index("def navmesh_path")]
    assert "final_markers_path()" in mk, "clear_markers 没处理成品目录那份 markers.txt"
    assert 'markers.final.txt' in mk, "成品那份没进 markers_trash"
    assert "ed_markers.c" in mk or "成品档优先读" in mk, "没写清为什么连 final 一起清"

    # ---- 弹窗：五行 + 说明 ----
    dlg = packs[packs.index("def ask_clean_map"):packs.index("def do_clean_map")]
    for title in ("路点草稿", "草稿元数据", "本图标记", "可走面", "跟随采样"):
        assert title in dlg, "弹窗里没有 %s 这一行" % title
    assert "路点、边、跳链" in dlg, "路点草稿那行没写清里面是什么"
    assert "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点" in dlg, "标记那行没写清有哪几类"
    assert "NavMesh" in dlg, "可走面那行没说是什么"
    assert "烘焙面图的原料" in dlg, "跟随采样那行没说用途"
    assert "manifest.json 记建法" in dlg, "元数据那行没解释它是什么"
    assert "trace_add" in dlg, "路点草稿和元数据没有联动（勾草稿要自动带元数据）"

    # ---- 界面入口：四个单项按钮 + 一个弹窗总入口 ----
    assert "btn_clean_map" in way, "waypoint.py 缺「清理这张图…」按钮"
    assert 'text="清理这张图…"' in way, "按钮文案不是「清理这张图…」"
    assert "command=self.clean_map" in way, "按钮没接到 clean_map"
    for text in ("清理路点草稿", "清理草稿元数据", "清理本图标记", "清理可走面"):
        assert '"%s"' % text in way, "卡片缺单项清理按钮：%s" % text
    assert "self.clean_draft" in way and "self.clean_meta" in way and "self.clean_navmesh_btn" in way, \
        "四个按钮没接到各自的处理函数"
    # 每个按钮下一行要写清里面是什么
    assert "点 / 边 / 跳链的改动" in way, "路点草稿按钮下面没写包含什么"
    assert "manifest.json（建法 / 指纹 / 创建时间）+ nogen.txt" in way, \
        "元数据按钮下面没写包含什么"
    assert "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点" in way, "标记按钮下面没写包含什么"
    assert "native" in way and "退回原生" in way, "可走面按钮下面没写退回原生"
    assert "ground_samples.txt" in way, "弹窗入口没写跟随采样文件"
    # 旧名字还在（截图脚本 / 其他自检），但已经是同一个按钮
    assert "self.btn_delete_draft = self.btn_clean_map" in way, "缺旧按钮名的兼容别名"


def load_packs():
    if APP not in sys.path:
        sys.path.insert(0, APP)
    import ui.packs as p
    return p


def _write(path, text=""):
    d = os.path.dirname(path)
    if d:
        os.makedirs(d, exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def functional_check():
    r"""临时图目录里真跑五个维度：只动该动的，回收站按类别分开。"""
    packs = load_packs()
    tmp = tempfile.mkdtemp(prefix="ucf_clean_")
    root = os.path.join(tmp, "maps")
    archive = os.path.join(tmp, "archive")
    folder = "01_TransportShip运输船"
    fp = "n786-57a46e3465c847cb"
    base = os.path.join(root, folder)
    edit = os.path.join(base, "edit")
    try:
        _write(os.path.join(edit, "map.json"), '{"map": {"level": "level1"}}')
        _write(os.path.join(base, "native", "map.json"), '{"map": {"level": "level1"}}')
        _write(os.path.join(base, "native", "navmesh.bin"), "NATIVE-NM")
        _write(os.path.join(base, "final", fp + ".txt"), "# final 不动\n")
        _write(os.path.join(base, "final", "markers.txt"), "nanopos 1 2 3 4 5 3\n")
        _write(os.path.join(base, "edit", "bake", "navmesh.bak-x.bin"), "BAKE-不动")
        _write(os.path.join(edit, "manifest.json"), '{"fp": "%s", "grow": true}' % fp)
        _write(os.path.join(edit, "nogen.txt"), "")
        _write(os.path.join(edit, fp + ".txt"), "# ucf-navedit v1 fp=%s\ngrow\n" % fp)
        _write(os.path.join(edit, fp + ".txt.bak-rec-20261203-150538"), "# bak\n")
        _write(os.path.join(edit, "markers.txt"),
               "# ucf_mod markers v1\narea 30 1 2 3 0\nnanopos 0 1 2 3 3\nentrance 0 1 2 3\n")
        _write(os.path.join(edit, "navmesh.bin"), "EDIT-NM")
        _write(os.path.join(edit, "ground_samples.txt"), "1 2 3\n4 5 6\n")

        packs.PACKS = root
        packs.MARKERS = root
        packs.P.ARCHIVE = archive

        class _Fake(packs.PackMixin):
            def __init__(self):
                self.opt_map = object()
                self.maps = [("level1", "运输船", fp)]
                self.status = ""

            def current_map(self):
                return ("level1", "运输船", fp)

            def current_folder(self):
                return folder

            def draft_counts(self):
                return 12, 34

            def set_status(self, msg):
                self.status = msg

            def refresh_draft_panel(self):
                pass

        o = _Fake()
        st = o.clean_state()
        assert st["draft"]["node"] == 12 and st["draft"]["edge"] == 34, "草稿点数没读到"
        assert len(st["draft"]["files"]) == 2 and st["draft"]["backups"] == 1, \
            "草稿文件 / 备份数不对：%s" % st["draft"]["files"]
        assert len(st["meta"]["files"]) == 2, "元数据两件没认全"
        assert st["markers"]["kinds"].get("area") == 1 and st["markers"]["final_bytes"] > 0, \
            "标记 / 成品那份没统计到"
        assert st["navmesh"]["bytes"] > 0 and st["navmesh"]["native_bytes"] > 0, "可走面状态不全"
        assert st["samples"]["lines"] == 2, "跟随采样行数不对"

        # 1) 可走面：归档 + 退回原生
        ok, msg = o.clean_navmesh()
        assert ok and "退回" in msg, "删可走面没退回原生：%s" % msg
        with open(os.path.join(edit, "navmesh.bin"), "r", encoding="utf-8") as f:
            assert f.read() == "NATIVE-NM", "edit\\navmesh.bin 没换成 native 的那份"
        assert os.path.isdir(os.path.join(archive, "navmesh_trash")), "可走面没进 navmesh_trash"

        # 2) 跟随采样：归档，烘焙工作区不动
        ok, _msg = o.clean_samples()
        assert ok and not os.path.isfile(os.path.join(edit, "ground_samples.txt")), "采样没删"
        assert os.path.isfile(os.path.join(edit, "bake", "navmesh.bak-x.bin")), \
            "删采样把 bake\\ 也动了（那是另一套）"

        # 3) 标记：edit 和 final 两份都进 markers_trash
        assert o.clear_markers(ask=False), "清标记没执行"
        assert not os.path.isfile(os.path.join(edit, "markers.txt")), "edit 标记还在"
        assert not os.path.isfile(os.path.join(base, "final", "markers.txt")), \
            "成品目录的 markers.txt 没清（成品档读它，清了才算干净）"
        mt = os.path.join(archive, "markers_trash")
        got = []
        for dirpath, _dirs, files in os.walk(mt):
            got += files
        assert "markers.txt" in got and "markers.final.txt" in got, "两份标记没都进回收站：%s" % got

        # 4) 清其他维度不许碰草稿 / 点图 / 成品 / 原生
        assert os.path.isfile(os.path.join(edit, fp + ".txt")), \
            "清标记 / 可走面 / 采样时把草稿也动了（草稿只归 navdata pack rm）"
        assert os.path.isfile(os.path.join(edit, "map.json")), "map.json 被误删"
        assert os.path.isfile(os.path.join(base, "final", fp + ".txt")), "成品被误删"
        assert os.path.isfile(os.path.join(base, "native", "navmesh.bin")), "native 被误删"
        print("功能：五个维度各删各的（可走面退回原生 / 标记含 final / 采样归档 / map.json·bake 不动）")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    static_checks()
    functional_check()
    print("OK: 清理这张图 = 路点草稿 / 草稿元数据 / 本图标记 / 可走面 / 跟随采样")
    return 0


if __name__ == "__main__":
    sys.exit(main())
