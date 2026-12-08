#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：edit\ 里的建法标记（2026-12-08 建）。

用户翻资源管理器时不知道这张图是空白地图还是原版 + 新增，得点开 manifest.json。
所以每份草稿旁边放一个「文件名就把建法说清楚」的文件：

    edit\_建法-空白地图(grow).txt      grow（原生点全禁用）
    edit\_建法-原版加新增(keep).txt    keep（原生点保留，只追加 / 删 / 移）
    edit\_建法-增量(inc).txt           从成品复制后继续改 / 旧草稿没写建法

规则：manifest 优先，其次草稿头那一行，都没有算增量；换建法改名、删草稿跟着进回收站、
没草稿不生成；文件只给人看，插件不读，删了控制台刷新会重建。

跑法：python app/tests/test_draft_mark.py
"""
import os
import shutil
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

FP = "n786-57a46e3465c847cb"


def read(*parts):
    with open(os.path.join(ROOT, *parts), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def _write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def static_checks():
    nav = read("app", "core", "navdata.py")
    packs = read("app", "ui", "packs.py")
    way = read("app", "tabs", "waypoint.py")
    web = read("app", "workbench", "web", "nav-studio-app.js")
    srv = read("app", "workbench", "navserver.py")
    jumps = read("app", "tools", "data", "check_jumps.py")

    for name in ("DRAFT_MARK_RE", "DRAFT_MARK_TXT", "def draft_kind",
                 "def draft_mark_path", "def sync_draft_mark"):
        assert name in nav, "navdata.py 缺 %s" % name
    draft = nav[nav.index("def pack_draft_files"):nav.index("def draft_kind")]
    assert "DRAFT_MARK_RE.match(fn)" in draft, "pack_draft_files 没把建法标记算进草稿"
    new = nav[nav.index("def cmd_pack_new"):nav.index("def cmd_pack_diff")]
    assert "sync_draft_mark(pdir)" in new, "pack new 建完草稿没写建法标记"

    assert "_建法-*.txt" in packs, "清理路点草稿的确认框没写建法标记"
    assert "ND.sync_draft_mark(pdir)" in packs, "控制台建草稿没写建法标记"
    assert 'not fn.startswith("_")' in packs, "pack_txt 会把 _建法-*.txt 当成草稿读"

    assert '"全部图"' in way, "控制台「编辑中」页缺「全部图」子页"
    for name in ("def build_map_overview", "def refresh_map_overview", "def pick_map"):
        assert name in way, "waypoint.py 缺 %s" % name
    assert "ND.sync_draft_mark(self.draft_dir())" in way, "刷新草稿面板没补建法标记"
    assert "edit\\\\_建法-*.txt" in way, "界面上没告诉用户标记文件在哪"

    assert 'fn.startswith("_")' in srv, "工作台统计没跳过建法标记"
    assert 'not f.startswith("_")' in jumps, "跳链体检没跳过建法标记"
    assert "p.grow ? '空白地图'" in web, "工作台草稿卡片还是英文 grow"

    doc = read("docs", "guide", "00-游戏事实与标准-地图数据文件说明.md")
    assert "_建法-*.txt" in doc, "地图数据文件说明里没写建法标记"
    assert "_建法-*.txt" in read("README.md"), "README 的 edit\\ 清单里没写建法标记"


def functional_check():
    r"""临时目录里真跑：写标记 / 换建法 / 没有 manifest / 没草稿 / 删草稿跟着走。"""
    tmp = tempfile.mkdtemp(prefix="ucf_mark_")
    maps = os.path.join(tmp, "maps")
    trash = os.path.join(tmp, "pack_trash")
    folder_name = "01_TransportShip运输船"
    ed = os.path.join(maps, folder_name, "edit")
    old_pack, old_trash = (os.environ.get("UCF_PACK_DIR"),
                           os.environ.get("UCF_PACK_TRASH"))
    try:
        os.environ["UCF_PACK_DIR"] = maps
        os.environ["UCF_PACK_TRASH"] = trash
        core = os.path.join(ROOT, "app", "core")
        if core not in sys.path:
            sys.path.insert(0, core)
        import navdata as nd                                    # noqa: E402
        assert os.path.abspath(nd.packs_root()) == os.path.abspath(maps), \
            "自检没指到临时目录（UCF_PACK_DIR 没生效），不往下跑"

        # 1) grow：文件名直接写着建法
        _write(os.path.join(ed, "manifest.json"), '{"fp": "%s", "grow": true}' % FP)
        _write(os.path.join(ed, FP + ".txt"), "# ucf-navedit v1 fp=%s\ngrow\n" % FP)
        _write(os.path.join(ed, "nogen.txt"), "")
        p = nd.sync_draft_mark(ed)
        assert os.path.basename(p) == "_建法-空白地图(grow).txt", "grow 草稿没写成空白地图：%r" % p
        assert nd.draft_kind(ed) == "grow", "draft_kind 没认出 grow"
        assert "建法：空白地图" in open(p, encoding="utf-8").read(), "标记文件里没写建法"
        assert not nd._DRAFT_TXT.match(os.path.basename(p)), "建法标记被当成了草稿文件"

        # 2) 反复刷新不改盘（内容固定，不写时间戳）
        stamp = os.stat(p).st_mtime_ns
        nd.sync_draft_mark(ed)
        assert os.stat(p).st_mtime_ns == stamp, "重复刷新还在重写建法标记"

        # 3) 换建法：keep，旧标记清掉，只留一个
        _write(os.path.join(ed, "manifest.json"), '{"fp": "%s", "keep": true}' % FP)
        p2 = nd.sync_draft_mark(ed)
        assert os.path.basename(p2) == "_建法-原版加新增(keep).txt", "keep 草稿没写成原版加新增"
        names = [fn for fn in os.listdir(ed) if fn.startswith("_建法-")]
        assert names == ["_建法-原版加新增(keep).txt"], "换了建法还留着旧标记：%s" % names
        assert nd.draft_kind(ed) == "keep"

        # 4) 没有 manifest：看草稿头那一行
        os.remove(os.path.join(ed, "manifest.json"))
        _write(os.path.join(ed, FP + ".txt"), "# ucf-navedit v1 fp=%s\nkeep\n" % FP)
        assert nd.draft_kind(ed) == "keep", "没有 manifest 时没读草稿头的 keep"

        # 5) 没有草稿：不留标记
        os.remove(os.path.join(ed, FP + ".txt"))
        nd.sync_draft_mark(ed)
        assert not [fn for fn in os.listdir(ed) if fn.startswith("_建法-")], "没有草稿还留了标记"

        # 6) 增量 + 删草稿：标记跟着草稿进回收站
        _write(os.path.join(ed, "manifest.json"), '{"fp": "%s"}' % FP)
        _write(os.path.join(ed, FP + ".txt"), "# ucf-navedit v1 fp=%s\n" % FP)
        p3 = nd.sync_draft_mark(ed)
        assert os.path.basename(p3) == "_建法-增量(inc).txt", "没写建法的草稿没算成增量"
        assert nd.draft_kind(ed) == "inc"
        draft = [os.path.basename(x) for x in nd.pack_draft_files(ed)]
        assert "_建法-增量(inc).txt" in draft, "删草稿的清单里没有建法标记"
        _pdir, where, _n, _e = nd.pack_store_remove(folder_name)
        got = os.listdir(where)
        assert "_建法-增量(inc).txt" in got, "删草稿没把建法标记一起搬走：%s" % got
        assert not [fn for fn in os.listdir(ed) if fn.startswith("_建法-")], "删完草稿标记还在"
        print("功能：grow / keep / 增量三种标记；换建法改名；没草稿清掉；删草稿跟着进回收站")
    finally:
        # 别把临时数据根留给后面的界面自检（ui.env 在 import 时读这个变量）
        for key, val in (("UCF_PACK_DIR", old_pack), ("UCF_PACK_TRASH", old_trash)):
            if val is None:
                os.environ.pop(key, None)
            else:
                os.environ[key] = val
        shutil.rmtree(tmp, ignore_errors=True)


def ui_layer():
    r"""「全部图」用假控件真跑一遍：每行得写清建法 / 点数 / 成品。"""
    for p in (os.path.join(ROOT, "app"), os.path.join(ROOT, "app", "ui"),
              os.path.join(ROOT, "app", "core")):
        if p not in sys.path:
            sys.path.insert(0, p)
    from tabs.waypoint import WaypointTab
    from ui.maps import load_maps
    import ui.packs as packs_mod

    # functional_check 先在临时数据根下 import 过 ucf_paths，PACKS 被缓存成临时目录；
    # 这里显式指回工程数据，界面自检读的才是真草稿。
    packs_mod.PACKS = os.path.join(ROOT, "data", "maps")

    class Btn:
        def __init__(self):
            self.kw = {}

        def configure(self, **kw):
            self.kw.update(kw)

    o = object.__new__(WaypointTab)
    o.maps = load_maps()
    o.ov_rows = {lv: Btn() for lv, _lab, _fp in o.maps}
    o.map_disp = {}
    WaypointTab.refresh_map_overview(o)
    rows = [o.ov_rows[lv].kw.get("text", "") for lv, _lab, _fp in o.maps]
    assert any("空白地图" in t for t in rows), "「全部图」没显示空白地图：%s" % rows
    assert any("无草稿" in t for t in rows), "「全部图」没显示无草稿：%s" % rows
    grow = [t for t in rows if "空白地图" in t]
    assert grow and "点" in grow[0] and "边" in grow[0], "「全部图」没写点数 / 边数"
    empty = [t for t in rows if "无草稿" in t]
    assert empty and "—" in empty[0], "「全部图」无草稿那行没留空位"
    print("界面：全部图 %d 行，建法 / 点数 / 成品都在一行里" % len(rows))


def main():
    static_checks()
    functional_check()
    ui_layer()
    print("OK: edit\\_建法-*.txt 写、改名、清理；控制台「全部图」；工作台 / 跳链体检不把它当草稿")
    return 0


if __name__ == "__main__":
    sys.exit(main())
