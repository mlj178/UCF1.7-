#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：「清理这张图…」各维度各删各的（2026-12-03，2026-12-13 加补块与残留）。

用户「删除本图草稿只删路点，维度太少」。这里锁住五档：

    路点草稿   <图>\edit\<指纹>.txt（含 .bak-rec- / .bak-jump-）
    草稿元数据 manifest.json / nogen.txt
    本图标记   edit\markers.txt + 成品目录 final\markers.txt（成品档优先读后者）
    可走面     edit\navmesh.bin + edit\navedit.txt 补块（含 navcut / 备份）；
               删完把 native\navmesh.bin 复制回来
    其他残留   edit\bake\、走图采样、markers 备份

用户自己复制的 edit - 副本\ 不算残留：页面不扫、不清，这里也要锁住。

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

    # ---- 五档都在，顺序固定 ----
    for key, title in (("draft", "路点草稿"), ("meta", "草稿元数据"), ("markers", "本图标记"),
                       ("navmesh", "可走面"), ("misc", "其他编辑残留")):
        assert '"%s"' % key in packs, "packs.py 缺维度键：%s" % key
        assert title in packs, "packs.py 缺维度名：%s" % title
    assert "def clean_state" in packs, "缺 clean_state（各维度现状）"
    assert "def clean_map" in packs, "缺 clean_map（总入口）"
    assert "def ask_clean_map" in packs, "缺 ask_clean_map（勾选弹窗）"
    assert "def do_clean_map" in packs, "缺 do_clean_map（按勾选执行）"
    assert "def clean_navmesh" in packs, "缺 clean_navmesh"
    # 卡片上四个单项按钮各有一个处理函数
    assert "def clean_draft" in packs, "缺单项：清理路点草稿（clean_draft）"
    assert "def clean_meta" in packs, "缺单项：清理草稿元数据（clean_meta）"
    assert "def clean_navmesh_btn" in packs, "缺单项：清理可走面（clean_navmesh_btn）"
    assert "def clean_misc" in packs, "缺单项：清理其他残留（clean_misc）"
    meta_body = packs[packs.index("def clean_meta"):packs.index("def clean_navmesh_btn")]
    assert "nogen.txt 没了" in meta_body, "只删元数据的确认框没写 nogen 的后果"
    assert "仍算「有草稿」" in meta_body, "只删元数据的确认框没写「图仍算有草稿」"
    assert "def navmesh_path" in packs and "def native_navmesh_path" in packs, "可走面路径不全"
    assert "navedit.txt" in packs, "packs.py 没认补块文件 navedit.txt"
    assert "_read_navedit_counts" in packs, "没数 navedit 里的补块 / 挖洞"

    # ---- 每类进自己的回收站，不真删 ----
    for sub in ("markers_trash", "navmesh_trash", "misc_trash"):
        assert sub in packs, "回收站少了 %s" % sub
    assert "pack_trash" in read("app", "core", "navdata.py"), "草稿回收到 pack_trash 丢了"
    rm = packs[packs.index("def clean_navmesh"):packs.index("def clean_map")]
    assert "shutil.copy2(nat, p)" in rm, "删可走面没把 native\\navmesh.bin 退回"
    assert '"navedit.txt"' in rm or "pt[\"path\"]" in rm, "删可走面没带上 navedit.txt（补块会复活）"
    assert "navcut" in rm, "删可走面没带上老 navcut.txt"

    # ---- 标记：edit 和 final 两份都要清 ----
    mk = packs[packs.index("def clear_markers"):packs.index("def navmesh_path")]
    assert "final_markers_path()" in mk, "clear_markers 没处理成品目录那份 markers.txt"
    assert 'markers.final.txt' in mk, "成品那份没进 markers_trash"
    assert "ed_markers.c" in mk or "成品档优先读" in mk, "没写清为什么连 final 一起清"

    # ---- 弹窗：五行 + 说明 ----
    dlg = packs[packs.index("def ask_clean_map"):packs.index("def do_clean_map")]
    for title in ("路点草稿", "草稿元数据", "本图标记", "可走面", "其他编辑残留"):
        assert title in dlg, "弹窗里没有 %s 这一行" % title
    assert "路点、边、跳链" in dlg, "路点草稿那行没写清里面是什么"
    assert "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点" in dlg, "标记那行没写清有哪几类"
    assert "NavMesh" in dlg, "可走面那行没说是什么"
    assert "navedit" in dlg, "可走面那行没写补块从哪来"
    assert "walk_graph" in dlg, "其他残留那行没写走图采样"
    assert "manifest.json 记建法" in dlg, "元数据那行没解释它是什么"
    assert "trace_add" in dlg, "路点草稿和元数据没有联动（勾草稿要自动带元数据）"

    # ---- 界面入口：五个单项按钮 + 一个弹窗总入口 ----
    assert "btn_clean_map" in way, "waypoint.py 缺「清理这张图…」按钮"
    assert 'text="清理这张图…"' in way, "按钮文案不是「清理这张图…」"
    assert "command=self.clean_map" in way, "按钮没接到 clean_map"
    for text in ("清理路点草稿", "清理草稿元数据", "清理本图标记", "清理可走面",
                 "清理其他残留"):
        assert '"%s"' % text in way, "卡片缺单项清理按钮：%s" % text
    assert "self.clean_draft" in way and "self.clean_meta" in way and "self.clean_navmesh_btn" in way, \
        "按钮没接到各自的处理函数"
    assert "self.clean_misc_btn" in way, "「清理其他残留」没接到 clean_misc_btn"
    # 每个按钮下一行要写清里面是什么
    assert "点 / 边 / 跳链的改动" in way, "路点草稿按钮下面没写包含什么"
    assert "manifest.json（建法 / 指纹 / 创建时间）+ nogen.txt" in way, \
        "元数据按钮下面没写包含什么"
    assert "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点" in way, "标记按钮下面没写包含什么"
    assert "native" in way and "退回原生" in way, "可走面按钮下面没写退回原生"
    assert "navedit" in way, "可走面按钮下面没写补块也要清"
    assert "bake" in way and "walk_graph" in way, "其他残留按钮下面没写包含什么"
    assert "不扫也不清" in way, "卡片没写「edit - 副本 一类不清理」"
    assert "stray" not in packs, "packs.py 又出现了 stray（用户副本不该进清理规则）"
    dlg = packs[packs.index("def ask_clean_map"):packs.index("def do_clean_map")]
    assert "edit - 副本" not in dlg, "弹窗又把 edit - 副本 列进清理项了"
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
    r"""临时图目录里真跑五档：只动该动的，回收站按类别分开。"""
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
        _write(os.path.join(base, "edit", "bake", "navmesh.bak-x.bin"), "BAKE-归档")
        _write(os.path.join(edit, "navedit.txt"),
               "# ucf navedit v1  add=2 cut=1\n"
               "add 1 0 0 0 0 1.0 1.0 1.25 1 1\nh 1 0 0 0\nh 1 1 0 0\n"
               "add 2 2 0 0 0 1.0 1.0 1.25 1 1\nh 2 0 0 0\nh 2 1 0 0\n"
               "cut 1 2 3 4.00\n")
        _write(os.path.join(edit, "navedit.txt.bak-20261213-120001"), "OLD1")
        _write(os.path.join(edit, "navedit.txt.bak-20261213-120002"), "OLD2")
        _write(os.path.join(edit, "navcut.txt"), "cut 1 2 3 4.00\n")
        _write(os.path.join(edit, "markers.txt.bak-climb-20261203-150000"), "# bak\n")
        _write(os.path.join(edit, "walk_graph", "walk_graph.txt"), "node 1 2 3\n")
        _write(os.path.join(edit, "walk_graph_%s.txt" % fp), "# walk\n")
        _write(os.path.join(base, "edit - 副本", "navedit.txt"), "old copy\n")
        _write(os.path.join(edit, "manifest.json"), '{"fp": "%s", "grow": true}' % fp)
        _write(os.path.join(edit, "nogen.txt"), "")
        _write(os.path.join(edit, fp + ".txt"), "# ucf-navedit v1 fp=%s\ngrow\n" % fp)
        _write(os.path.join(edit, fp + ".txt.bak-rec-20261203-150538"), "# bak\n")
        _write(os.path.join(edit, "markers.txt"),
               "# ucf_mod markers v1\narea 30 1 2 3 0\nnanopos 0 1 2 3 3\nentrance 0 1 2 3\n")
        _write(os.path.join(edit, "navmesh.bin"), "EDIT-NM")

        packs.PACKS = root
        packs.MARKERS = root
        packs.P.ARCHIVE = archive

        class _Fake(packs.PackMixin):
            def __init__(self):
                self.opt_map = object()
                self.maps = [("level1", "运输船", fp)]
                self.wp_scene = {}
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
        assert st["patch"]["add"] == 2 and st["patch"]["cut"] == 1, \
            "补块 / 挖洞没数对：%s" % st["patch"]
        assert len(st["patch"]["backups"]) == 2 and st["patch"]["navcut_bytes"] > 0, \
            "补块备份 / 老 navcut.txt 没认出来"
        assert st["misc"]["bake_files"] == 1 and st["misc"]["walk_files"] == 2, \
            "bake / 走图采样没数对：%s" % st["misc"]
        assert len(st["misc"]["marker_baks"]) == 1, \
            "标记备份没认出来：%s" % st["misc"]
        assert "stray" not in st["misc"], "用户副本又被 clean_state 扫进来了"

        # 1) 可走面：面图 + 补块 + 老挖洞 + 备份一起归档，再退回原生
        ok, msg = o.clean_navmesh()
        assert ok and "退回" in msg, "删可走面没退回原生：%s" % msg
        with open(os.path.join(edit, "navmesh.bin"), "r", encoding="utf-8") as f:
            assert f.read() == "NATIVE-NM", "edit\\navmesh.bin 没换成 native 的那份"
        assert not os.path.isfile(os.path.join(edit, "navedit.txt")), \
            "补块文件还在（进图会重新合回去）"
        assert not os.path.isfile(os.path.join(edit, "navcut.txt")), "老 navcut.txt 还在"
        assert not os.path.isfile(os.path.join(edit, "navedit.txt.bak-20261213-120001")), \
            "补块备份还在"
        nt = os.path.join(archive, "navmesh_trash")
        got_nm = []
        for dirpath, _dirs, files in os.walk(nt):
            got_nm += files
        for name in ("navmesh.bin", "navedit.txt", "navcut.txt",
                     "navedit.txt.bak-20261213-120001", "navedit.txt.bak-20261213-120002"):
            assert name in got_nm, "navmesh_trash 里没有 %s：%s" % (name, got_nm)

        # 2) 标记：edit 和 final 两份都进 markers_trash
        assert o.clear_markers(ask=False), "清标记没执行"
        assert not os.path.isfile(os.path.join(edit, "markers.txt")), "edit 标记还在"
        assert not os.path.isfile(os.path.join(base, "final", "markers.txt")), \
            "成品目录的 markers.txt 没清（成品档读它，清了才算干净）"
        mt = os.path.join(archive, "markers_trash")
        got = []
        for dirpath, _dirs, files in os.walk(mt):
            got += files
        assert "markers.txt" in got and "markers.final.txt" in got, "两份标记没都进回收站：%s" % got

        # 3) 其他残留：bake / 走图采样 / 标记备份；用户副本必须原样不动
        ok, msg = o.clean_misc(ask=False)
        assert ok, "清其他残留没执行：%s" % msg
        assert not os.path.isdir(os.path.join(edit, "bake")), "bake 没清"
        assert not os.path.isdir(os.path.join(edit, "walk_graph")), "walk_graph 没清"
        assert not os.path.isfile(os.path.join(edit, "walk_graph_%s.txt" % fp)), \
            "走图采样 txt 没清"
        assert not os.path.isfile(os.path.join(edit, "markers.txt.bak-climb-20261203-150000")), \
            "标记备份没清"
        assert os.path.isfile(os.path.join(base, "edit - 副本", "navedit.txt")), \
            "用户自己复制的 edit - 副本 被清掉了（永远不许动）"
        found_copy = []
        for _dp, _ds, _fs in os.walk(os.path.join(archive, "misc_trash")):
            found_copy += [d for d in _ds if d.startswith("edit - 副本")]
        assert not found_copy, "edit - 副本 被挪进 misc_trash：%s" % found_copy
        assert os.path.isdir(os.path.join(archive, "misc_trash")), "其他残留没进 misc_trash"

        # 4) 清其他维度不许碰草稿 / 点图 / 成品 / 原生
        assert os.path.isfile(os.path.join(edit, fp + ".txt")), \
            "清标记 / 可走面时把草稿也动了（草稿只归 navdata pack rm）"
        assert os.path.isfile(os.path.join(edit, "map.json")), "map.json 被误删"
        assert os.path.isfile(os.path.join(base, "final", fp + ".txt")), "成品被误删"
        assert os.path.isfile(os.path.join(base, "native", "navmesh.bin")), "native 被误删"
        print("功能：五档各删各的（可走面退回原生 + 补块 / 标记含 final / 残留进 misc_trash）")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    static_checks()
    functional_check()
    print("OK: 清理这张图 = 路点草稿 / 草稿元数据 / 本图标记 / 可走面（含补块）/ 其他编辑残留")
    return 0


if __name__ == "__main__":
    sys.exit(main())
