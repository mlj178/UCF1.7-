#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""静态自检：测试包两条建法（空白地图 grow / 原版基础 + 新增 keep）有没有被改断。

空白地图 grow = 插件先把该图所有原生点禁用，再把包里的 node add / edge add 按
PointGraph.AddNode 真·新建（不借槽位、点数不限）。
原版基础 + 新增 keep = 原生点默认保留，新点加到原图上；node del 删原生点、
node move 挪原生点（2026-12-05 起也落盘）。
blank / seed 两种旧建法 2026-11-20 已删：旧文件里的 blank 行按 grow 读，老包照常能用。

链路跨 5 个文件：src/*.c / core/navdata.py / console/navserver.py /
console/web/navview.html / console/控制台.pyw。本测试只读源码，不需要游戏、网络或窗口。

跑法：python tests/test_blank_pack.py
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)      # 项目根：靠 .ucfroot 标记，本文件搬到哪都对
PROJ = UCF_ROOT


def read(rel):
    with open(os.path.join(PROJ, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def main():
    # 2026-12-02 拆分后没有 editor.c 了：拼所有 .c + 公共头做静态检索
    # （R_PP_LOCK / 0x5E9660 这些地址写在 ucf.h，不在 .c 里）
    src_dir = os.path.join(PROJ, "src")
    _files = [fn for fn in sorted(os.listdir(src_dir))
              if fn.endswith(".c") or fn in ("ucf.h", "ucf_api.h")]
    editor = "\n".join(read(os.path.join(src_dir, fn)) for fn in _files)
    # 空白地图（grow）：原生点点全禁 + AddNode 新建
    assert "g_nedBlank" in editor, "editor.c 丢了 g_nedBlank"
    assert "g_nedGrow" in editor, "editor.c 丢了 g_nedGrow"
    assert "nav_apply_grow" in editor, "editor.c 丢了 grow 新建节点路径"
    assert 'nav_tok(line, "grow")' in editor, "editor.c 不再解析 grow 行"
    assert 'nav_tok(line, "blank")' in editor, "editor.c 不再兼容旧文件里的 blank 行"
    assert "nav_drop_add" in editor, "editor.c 丢了「删自己加的点」修正"
    assert "naved: blank base: disabled" not in editor, \
        "editor.c 又出现了借槽位的 blank 应用路径（2026-11-20 已删）"
    assert "R_PP_LOCK" in editor and "0x5E9660" in editor, \
        "editor.c 丢了 PathProcessor.Lock（建点必须在阻塞窗口里）"
    # keep：原版基础 + 新增，原生点默认保留（node del / node move 单独套）
    assert "g_nedKeep" in editor, "editor.c 丢了 g_nedKeep"
    assert 'nav_tok(line, "keep")' in editor, "editor.c 不再解析 keep 行"
    assert "if (!keep) killed = nav_grow_swap(g);" in editor, \
        "editor.c keep 模式又去动原生数组了"
    assert "if (!keep && !g_growSwapped) {" in editor, \
        "editor.c grow 逐点禁用兜底没有 keep 判断"
    assert "nav_add_live" in editor, "editor.c 丢了运行中加点（grow/keep 必须真·新建）"
    # 2026-12-05：keep 也能删 / 移原生点（node del / node move 落盘）
    assert 'nav_tok(line, "node move")' in editor, \
        "editor.c 不再解析 node move（移动点位落盘）"
    assert "#define NMOVEP" in editor, "editor.c 丢了 NMOVEP 种类"
    assert "nav_apply_keep_point_edits" in editor, \
        "editor.c keep 不再套 node del / node move"
    assert "node move %.3f %.3f %.3f %.3f %.3f %.3f" in editor, \
        "editor.c 保存不再写 node move"
    assert "case NMOVEP:" in editor, "撤销 / 重做不再处理 node move"
    assert "nav_move_point(&e->b, &e->a)" in editor, \
        "撤销 node move 不再把点挪回原位置"
    assert "NAV_DEAD_DY" in editor and "g_navDead[k] = 1" in editor, \
        "keep 删点没有复用「标死 + 挪地下」那套"
    # 2026-12-05：grow 不再逐点禁用 786 个原生点（会卡），换成 nodes 数组整体交换
    assert "nav_grow_swap" in editor and "nav_grow_unswap" in editor, \
        "grow 丢了 nodes 数组交换（空白底图）"
    assert "x_class_get_element_class" in editor, \
        "grow 交换数组时没用 element class（会建错数组类型）"
    assert "nav_file_is_grow" in editor, "grow 文件头判断丢了"
    assert "nav_blank_canvas" in editor, "空白画布判断丢了（原版可视化层没关）"
    assert "nav_diag" in editor, "editor.c 丢了寻路诊断日志（nav_diag）"
    assert "pathID(ushort) +0x8" in editor or "pathID" in editor, \
        "editor.c 诊断不再读 PathHandler.pathID"
    assert "UCF_NAV_DIR" in editor, "editor.c 丢了 UCF_NAV_DIR（正式版 nav 可放游戏外）"
    assert "ucf_navcmd.txt" in editor and "nav_cmd_tick" in editor, \
        "editor.c 丢了控制台运行中命令（ucf_navcmd.txt / nav_cmd_tick）"

    navdata = read(os.path.join("app", "core", "navdata.py"))
    assert '"--grow"' in navdata, "navdata.py pack new 丢了 --grow"
    assert '"--keep"' in navdata, "navdata.py pack new 丢了 --keep"
    assert '"--blank"' not in navdata, "navdata.py 又加回了 --blank（已并入 --grow）"
    assert "def final_store_publish" in navdata and "pack_flags" in navdata, \
        "navdata.py promote 不再写单份成品 / 不再读 grow/keep"
    assert "def cmd_pack_seed" not in navdata, "navdata.py 又加回了 pack seed（已删）"
    assert "def seed_pack_lines" not in navdata, "navdata.py 又加回了 seed_pack_lines（已删）"

    server = read(os.path.join("app", "workbench", "navserver.py"))
    assert "/api/pack-txt" in server, "navserver.py 丢了 /api/pack-txt（只读看包）"
    assert "只读服务，不提供写入接口" in server, "navserver.py 不再拒绝网页写入"

    view = read(os.path.join("app", "workbench", "web", "navview.html"))
    assert "function hasBlank" in view, "navview.html 丢了 hasBlank"
    assert "async function loadPack" in view, "navview.html 丢了 loadPack"
    assert '"blank"' in view and "blankBase" in view, \
        "navview.html 不再兼容旧包里的 blank 行"

    # 2026-11-24 目录重构：控制台按页签拆开，建包 / 命令文件在 ui/packs.py，
    # 图文件夹别名在 ui/maps.py，map_table 导入在 ui/env.py —— 三份合起来看。
    console = chr(10).join([
        read(os.path.join("app", "ui", "packs.py")),
        read(os.path.join("app", "ui", "maps.py")),
        read(os.path.join("app", "ui", "env.py")),
    ])
    assert "def create_pack" in console, "控制台丢了「新建测试包」"
    assert "空白地图（新建节点 · grow）" in console, \
        "控制台新建弹窗丢了「空白地图（新建节点 · grow）」"
    assert "原版基础 + 新增（keep）" in console, \
        "控制台新建弹窗丢了「原版基础 + 新增（keep）」"
    assert "真·新建节点（grow）" not in console, "控制台又出现了四个选项里的 grow 老标签"
    assert "复制原版路点（seed）" not in console, "控制台又加回了 seed 选项（已删）"
    assert "def seed_lines" not in console, "控制台又加回了 seed_lines（已删）"
    assert 'summ["keep"]' in console and '"keep": bool(keep or summ["keep"])' in console, \
        "控制台不再解析/传递 keep"
    assert 'f.write("# ucf-navedit v1 fp=%s\\n# keep' in console, \
        "控制台建 keep 草稿不再写文件头（keep 行丢了）"
    assert 'if s in ("grow", "blank")' in console, "控制台不再兼容旧包里的 blank 行"
    assert "nogen.txt" in console, "控制台不再写 nogen.txt（空图标记）"
    assert 'out["blank"]' not in console and 'summ["blank"]' not in console, \
        "控制台又按 blank 单独分支（已并入 grow）"
    assert "def send_pack_cmd" in console and "ucf_navcmd" in console, \
        "控制台丢了「载入到游戏 / 重新应用 / 保存路线」命令入口"

    # 测试包文件夹带序号（2026-11-20）：packs\01_TransportShip运输船\<包名>\
    assert "from map_table import folder_name as map_folder_name" in console, \
        "控制台不再用 map_table 取序号"
    assert "def folder_alias" in console, "控制台丢了「旧文件夹改名合并」（folder_alias）"
    assert "map_table.folder_name" in navdata, "navdata.py 建包不再用 map_table 的序号"
    for _p in (os.path.join(PROJ, "app", "core"), HERE):
        if _p not in sys.path:
            sys.path.insert(0, _p)
    import map_table
    got = [map_table.folder_name(lv) for _no, lv, _cn, _sc in map_table.rows()]
    want = ["01_TransportShip运输船", "02_Factory小型工厂", "03_Cebu_City椰岛之巅",
            "04_NY_TM胜利广场", "05_Arena竞技场", "06_GrimReaperKM刀锋寨",
            "07_DeathRing死亡擂台", "08_DesertFort沙漠要塞", "09_NanoResort生化酒店",
            "10_Nano30_Storm飓风危城", "11_Nano_DawnVillage新寂静村",
            "12_TestMap12龙城"]          # 2026-11-24 新增地图（借 level11 骨架）
    assert got == want, got
    for name in want:
        assert re.match(r"^[^\\/:*?\"<>|]{1,30}$", name), name   # 控制台的包 id 规则

    # 2026-11-26：菜单里的「重读并套用」整项删除（用户要求），grow 包不会再被那条
    # 路径（nav_base_restore + 「只建一次」早退）把点全标死；重读改走控制台 cmd=reload。
    assert "static void nav_reapply" not in editor, \
        "菜单「重读并套用」又回来了（2026-11-26 已按用户要求删除）"

    print("OK: grow/keep pack chain present in editor.c / navdata.py / navserver.py / "
          "navview.html / 控制台.pyw（blank / seed 已删）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
