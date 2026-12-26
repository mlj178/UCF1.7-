#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""发布前自检：控制台 0.3.2。

跑法：python app/tests/test_release_030.py

只读源码 / 数据，不启动游戏、不开窗口；只在临时目录里试部署计划。检查：
  1) 程序、冻结 HOME、打包脚本和随包说明的版本都是 0.3.2；
  2) 用户身份是 地图 / 成品 / 部署 / 关于 四页，关于页只有 QQ 群与 B站 / 源代码按钮；
  3) 三张交付地图默认开启，界面出厂值能真正写进 ucf_mod.json，插件默认值一致；
  4) 飓风危城、沙漠灰205、死亡隧道035 的成品快照与各自编辑中交付输出逐字节一致；
  5) 干净配置下部署计划默认包含三张图的补丁，打包不再用编辑中临时覆盖成品；
  6) 用户身份也运行梯子攀爬这类玩法机制。
"""

import hashlib
import importlib.util
import json
import os
import shutil
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
APP = os.path.join(ROOT, "app")
for _p in (os.path.join(APP, "core"), APP, os.path.join(APP, "tabs", "deploy")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

FAIL = []


def check(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(*parts):
    with open(os.path.join(ROOT, *parts), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


RELEASE_MAPS = (
    # 图文件夹, 成品路由, 点数, 边数, 路线字节, 路线 sha256, 是否带 navmesh.bin
    ("10_Nano30_Storm飓风危城", "n0-0000000000000000.txt", 426, 1710, 107087,
     "8464f789ad1026effa2fb6e9e633c0b2dcabe756bf582bf80b2a16e9b31d4cb1", True),
    ("12_Desert205沙漠灰205", "n0-0000000000000205.txt", 3216, 6172, 423435,
     "1b376a0fad139b12a65b2f8c8951e4dc21c348006f4363f899bc2a36a12bf4ce", False),
    ("13_KnifeDownTD035死亡隧道035", "n0-0000000000000350.txt", 405, 1911, 108648,
     "6e649ca21fa89283b94a00e46b04249452fed2a893abd0bea9ab139913a6821e", False),
)


def version_checks():
    print("== 1) 版本 0.3.2")
    from ui.consts import APP_TITLE, APP_VERSION
    check(APP_VERSION == "0.3.2", "APP_VERSION = 0.3.2（窗口标题 / 标题行用它）")
    check(APP_TITLE == "UCF 控制台", "应用名 UCF 控制台")
    paths = read("app", "core", "ucf_paths.py")
    check('os.path.join(_LOCALAPPDATA, "UCFConsole", "0.3.2") if FROZEN' in paths,
          "冻结版可写 HOME = %LOCALAPPDATA%\\UCFConsole\\0.3.2")
    pkg_readme = read("app", "packaging", "README.txt")
    check(pkg_readme.startswith("UCF 控制台 0.3.2 使用说明"), "随包 README 标题是 0.3.2")
    for old in ("UCF控制台0.2.exe", "UCF-Console-0.2", "UCFConsole\\0.2", "UCF 控制台 0.2"):
        check(old not in pkg_readme, "随包 README 不再出现旧版 " + old)
    check("UCF控制台0.3.2.exe" in pkg_readme and "UCF-Console-0.3.2" in pkg_readme,
          "随包 README 的安装器和安装目录是 0.3.2")
    check("UCFConsole\\0.3.2\\log" in pkg_readme, "随包 README 的开发者日志目录是 0.3.2")
    iss = read("app", "packaging", "installer.iss")
    check('#define AppVersion "0.3.2"' in iss and "AppId=UCF.Console.{#AppVersion}" in iss,
          "安装器默认版本 0.3.2，AppId 仍按版本并存")
    check(read("app", "packaging", "免责声明.txt").startswith("UCF 控制台 0.3.2"),
          "免责声明标题是 0.3.2")
    spec = read("app", "packaging", "console_onedir.spec")
    check("控制台 0.3.2 onedir" in spec and "from ui.consts import APP_VERSION" in spec,
          "spec 标明 0.3.2，文件名仍从 APP_VERSION 派生")
    check(read("app", "packaging", "stage_console.py").startswith("#!/usr/bin/env python3\n# -*- coding: utf-8 -*-\nr\"\"\"控制台 0.3.2"),
          "数据分拣脚本标明 0.3.2")
    stage_src = read("app", "packaging", "stage_console.py")
    check('from ui.consts import APP_VERSION' in stage_src and '"控制台 %s 数据分拣完成' in stage_src,
          "分拣日志从 APP_VERSION 取版本，不再另写一份")


def about_checks():
    print("== 2) 用户身份与关于页")
    from ui.consts import USER_PAGES, TAB_GROUPS
    from ui import about as A
    dev_pages = [p for _g, pages in TAB_GROUPS for p in pages]
    check(tuple(USER_PAGES) == ("地图", "成品", "部署", "关于"),
          "USER_PAGES = 地图 / 成品 / 部署 / 关于")
    check("关于" not in dev_pages and len(dev_pages) == len(set(dev_pages)) == 9,
          "关于只在用户身份；开发者仍是 9 页")
    con = read("app", "控制台.pyw")
    check('elif page == "关于":' in con and "self.build_about_tab(frame)" in con,
          "控制台把「关于」分派到 build_about_tab")
    check("AboutTab" in con and "ensure_feature_defaults(self.cfg, FEATURE_DEFAULTS)" in con,
          "App 继承 AboutTab，并在启动时补齐磁盘配置的出厂值")
    check(tuple(A.ABOUT_QQ_GROUPS) == ("1095388251", "1130970312"),
          "QQ群保留 1095388251，新增 1130970312")
    check(A.ABOUT_UPDATED == "2026年12月26日", "更新日期保留")
    src = read("app", "ui", "about.py")
    for attr in ("ABOUT_AUTHOR", "ABOUT_CONTRIBUTORS", "ABOUT_REWARD_FILE", "ABOUT_REWARD_SIZE",
                 "contributors_text", "reward_image_path"):
        check(not hasattr(A, attr), "关于页模块不再定义 %s" % attr)
    for gone_text in ("挂呱呱呱", "少年与狗子", "卍π✘12✘NN", "学长老司机", "代码贡献者", "赞赏码", "CTkImage"):
        check(gone_text not in src, "ui/about.py 已移除「%s」" % gone_text)
    asset = os.path.join(APP, "ui", "assets", "微信赞赏码.png")
    check(not os.path.exists(asset), "控制台不再随包携带微信赞赏码图片")
    spec = read("app", "packaging", "console_onedir.spec")
    check('"ui.about"' in spec and "微信赞赏码.png" not in spec and "reward_img" not in spec,
          "spec 仍收集 ui.about，但不再收集赞赏码资源")
    check(A.ABOUT_BILIBILI_URL == "https://space.bilibili.com/481324794",
          "B站主页地址与修改器 2.8 一致")
    check(A.ABOUT_SOURCE_URL == "https://github.com/mlj178/UCF1.7-",
          "源代码地址与修改器 2.8 一致")
    check('text="🔗 B站主页"' in src and 'text="🔗 源代码"' in src,
          "关于页有「🔗 B站主页」「🔗 源代码」两个按钮")
    check("command=open_bilibili" in src and "command=open_source_code" in src and "import webbrowser" in src,
          "按钮接到 webbrowser.open，不用子进程、不依赖游戏")
    check('text="QQ群：%s" % ABOUT_QQ_GROUPS[0]' in src and 'text="QQ群：%s" % ABOUT_QQ_GROUPS[1]' in src,
          "两个 QQ 群号各自用普通文字标签只读显示")
    for gone_ui in ("CTkEntry", "clipboard_clear", "clipboard_append", "about_copy_hint",
                    "about_copy_buttons", "selection_range", 'text="复制"'):
        check(gone_ui not in src, "关于页已移除复制控件痕迹：%s" % gone_ui)
    check("ABOUT_QQ_GROUPS[0]" in src and "ABOUT_QQ_GROUPS[1]" in src and "可全选" not in src,
          "关于页不再提供全选或快捷复制 QQ 群的交互")
    check("command=open_bilibili).pack(pady=(16, 4))" in src
          and "command=open_source_code).pack(pady=(4, 2))" in src and "links =" not in src,
          "B站主页与源代码按钮各自成行、上下排列，不再包进同一行 links")
    calls = []
    old_open = A.webbrowser.open
    try:
        A.webbrowser.open = lambda url: calls.append(url) or True
        A.open_bilibili()
        A.open_source_code()
    finally:
        A.webbrowser.open = old_open
    check(calls == ["https://space.bilibili.com/481324794", "https://github.com/mlj178/UCF1.7-"],
          "两个按钮分别调用系统浏览器打开 B站主页、源代码仓库")


def default_checks():
    print("== 3) 三张地图默认开启并写入配置")
    from ui.consts import FEATURE_DEFAULTS
    from ui.util import ensure_feature_defaults
    for key in ("hidden_map", "map_mexico205", "map_knife035", "nm_path"):
        check(FEATURE_DEFAULTS.get(key) is True, "FEATURE_DEFAULTS[%s] = True" % key)
    cfg = {}
    added = ensure_feature_defaults(cfg, FEATURE_DEFAULTS)
    feats = cfg.get("features") or {}
    check(set(added) == set(FEATURE_DEFAULTS), "空配置首次启动补齐全部面板开关")
    check(feats.get("hidden_map") is True and feats.get("map_mexico205") is True
          and feats.get("map_knife035") is True, "磁盘配置里的三张地图开关都是 true")
    check(ensure_feature_defaults(cfg, FEATURE_DEFAULTS) == set(), "再次启动不重复补键")
    explicit = {"features": {"hidden_map": True, "map_mexico205": False}}
    added2 = ensure_feature_defaults(explicit, FEATURE_DEFAULTS)
    check("map_mexico205" not in added2 and explicit["features"]["map_mexico205"] is False,
          "已有配置里明确关掉的开关保留 false")
    check(explicit["features"].get("map_knife035") is True, "旧配置缺的 map_knife035 补成 true")
    check("def ensure_feature_defaults" in read("app", "ui", "util.py"), "默认值补齐函数在 ui/util.py")
    cfg_c = read("src", "cfg.c")
    for key in ("map_mexico205", "map_knife035"):
        check(('{ "%s",  1,' % key) in cfg_c or ('{ "%s",   1,' % key) in cfg_c,
              "src/cfg.c 的 %s 默认值是 1" % key)
    plugin = read("src", "plugin.c")
    check('cfg_bool("map_mexico205", 1)' in plugin and 'cfg_bool("map_knife035", 1)' in plugin,
          "插件读不到配置时两张新图的兜底默认值也是 1")
    for sub, sw in (("10_Nano30_Storm飓风危城", "hidden_map"),
                    ("13_Desert205沙漠灰205", "map_mexico205"),
                    ("14_KnifeDownTD035死亡隧道035", "map_knife035")):
        with open(os.path.join(ROOT, "run", "gamepatch", sub, "patch.json"), "r", encoding="utf-8-sig") as f:
            pack = json.load(f)
        check(pack.get("switch") == sw and pack.get("default_enabled") is True,
              "patch.json %s：%s 默认启用" % (sub, sw))


def data_checks():
    print("== 4) 三张图已发布到成品")
    import navdata as ND
    from ui import packs
    stats = ND.final_store_stats()
    meta = stats.get("maps") or {}
    check(set(meta) == {"n0-0000000000000000", "n0-0000000000000205", "n0-0000000000000350"},
          "成品台账恰好三张：飓风危城 / 沙漠灰205 / 死亡隧道035")
    for folder, route, nodes, edges, size, sha, has_nav in RELEASE_MAPS:
        ed = os.path.join(ROOT, "data", "maps", folder, "edit", "output")
        fi = os.path.join(ROOT, "data", "maps", folder, "final")
        src = os.path.join(ed, route)
        dst = os.path.join(fi, route)
        check(os.path.isfile(dst), "%s：成品路线存在" % folder)
        if not os.path.isfile(dst):
            continue
        check(ND.edit_counts(dst) == (nodes, edges),
              "%s：成品 %d 点 / %d 边" % (folder, nodes, edges))
        check(os.path.getsize(dst) == size and sha256(dst) == sha,
              "%s：成品路线 %d 字节，sha256 %s…" % (folder, size, sha[:12]))
        check(os.path.isfile(src) and sha256(src) == sha,
              "%s：成品与 edit\\output 当前交付草稿逐字节一致" % folder)
        for extra in ("markers.txt", "navmesh.bin") if has_nav else ("markers.txt",):
            a, b = os.path.join(ed, extra), os.path.join(fi, extra)
            check(os.path.isfile(a) and os.path.isfile(b) and sha256(a) == sha256(b),
                  "%s：%s 随成品发布且内容一致" % (folder, extra))
        check(os.path.isfile(os.path.join(fi, "nogen.txt")), "%s：成品带 nogen.txt" % folder)
        fp = route[:-4]
        check(meta.get(fp, {}).get("sha256") == sha and meta.get(fp, {}).get("from") == folder,
              "%s：final_index 记录的哈希和来源图对得上" % folder)
    # 程序内成品统计 / 按钮读数
    st2 = packs.final_stats()
    labels = sorted((m.get("label") or "") for m in (st2.get("maps") or {}).values())
    check(st2.get("n") == 3 and labels == sorted(["飓风危城", "沙漠灰205", "死亡隧道035"]),
          "final_stats 给界面返回 3 张图及正确中文名")
    check("0 点成品只有飓风危城" not in read("app", "ui", "packs.py"), "发布按钮的旧 Storm-only 拦截已更新")
    stage = importlib.util.spec_from_file_location("stage_console_t030", os.path.join(APP, "packaging", "stage_console.py"))
    sc = importlib.util.module_from_spec(stage)
    stage.loader.exec_module(sc)
    check(sc.LATEST_EDIT_AS_FINAL == {}, "LATEST_EDIT_AS_FINAL 为空：打包按已发布 final 原样分拣")


def deploy_checks():
    print("== 5) 干净配置的部署计划默认带齐三张图")
    import deploy_mod as D
    tmp = tempfile.mkdtemp(prefix="ucf030_deploy_")
    old_cfg, old_cache = D.RUNTIME_CFG, D.ROSTER_CACHE
    try:
        D.RUNTIME_CFG = os.path.join(tmp, "no-such-ucf_mod.json")     # 模拟全新机器：磁盘上还没有配置
        D.ROSTER_CACHE = __import__("pathlib").Path(tmp) / "roster_composed"
        steps = D.build_plan(os.path.join(tmp, "fake-game"))
    finally:
        D.RUNTIME_CFG, D.ROSTER_CACHE = old_cfg, old_cache
        shutil.rmtree(tmp, ignore_errors=True)
    patches = [s for s in steps if s.get("kind") == "gamepatch"]
    enabled = {s.get("pack") for s in patches if s.get("enabled")}
    check({"10_Nano30_Storm飓风危城", "13_Desert205沙漠灰205", "14_KnifeDownTD035死亡隧道035"} <= enabled,
          "无配置时三张图的游戏本体补丁都默认启用")
    rosters = [s for s in steps if s.get("kind") == "roster"]
    check(len(rosters) == 1 and rosters[0].get("enabled") is True, "公共场景名册按启用地图合成")
    check(bool(rosters and rosters[0].get("rebuildable") is True), "真实部署计划的公共名册标记为可重建")
    if rosters:
        check("2 条启用地图贡献" in rosters[0].get("role", ""),
              "名册包含沙漠灰205 与死亡隧道035 两条新增贡献")
    for sub in ("13_Desert205沙漠灰205", "14_KnifeDownTD035死亡隧道035"):
        with open(os.path.join(ROOT, "run", "gamepatch", sub, "patch.json"), "r", encoding="utf-8-sig") as f:
            pack = json.load(f)
        sw = pack["switch"]
        check(D.pack_enabled(pack, {"features": {sw: False}}) is False,
              "%s：配置明确关掉 %s 时部署器尊重用户选择" % (sub, sw))


def gameplay_checks():
    print("== 6) 用户身份实际启用的玩法机制")
    core = read("src", "ed_core.c")
    user_body = core[core.index("static void editor_user_tick(void) {"):core.index("void editor_tick(void) {")]
    check("climb_tick();" in user_body, "用户 tick 调用 climb_tick：普通用户也能爬飓风危城的梯子")
    marks = read("src", "ed_markers.c")
    climb_body = marks[marks.index("void climb_tick(void) {"):]
    check("if (ucf_user_mode()) return;" not in climb_body[:260], "climb_tick 不再对用户身份直接返回")
    check("climb_tick();" in core[core.index("void editor_tick(void) {"):], "开发者 tick 仍保留梯子编辑与玩法")
    navfix = read("src", "navfix.c")
    check("rf035_tick();" in navfix, "死亡隧道灯光、水面、原版脚步音与加速带走独立 tick，不受用户身份限制")
    check("vis_rebuild" not in user_body and "menu_tick" not in user_body, "用户 tick 只跑玩法，不调用可视化构造或编辑菜单")


def main():
    version_checks()
    about_checks()
    default_checks()
    data_checks()
    deploy_checks()
    gameplay_checks()
    if FAIL:
        print("\n!! %d 项未通过" % len(FAIL))
        return 1
    print("\nOK: 控制台 0.3.2 发布准备全部通过（版本 / 只读关于页 / 三图成品 / 默认部署 / 用户玩法）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
