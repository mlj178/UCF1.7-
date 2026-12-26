#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：身份（用户 / 开发者）与页表的对应关系。

跑法：python app/tests/test_roles.py

只读，不开窗口。查 7 件事：
  1) normalize_role 认得 user/dev/用户/开发者/大小写，认不出返回空串
  2) UCF_ROLE 环境变量优先
  3) USER_PAGES = 地图 / 成品 / 部署 / 关于，成品和关于是用户只读页
  4) 开发页 9 个、一组一个不重不漏；TAB_OLD_MAP 覆盖全部页名
  5) 控制台入口有 on_flat_tab / switch_role / App(role=...)；0.3 启动默认用户、不弹选择
  6) 用户页里没有开发页（防止手滑把「人机路点」塞进用户身份）
  7) 身份切换已开放（ROLE_SWITCH_OPEN=True）
"""
import importlib.util
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)      # 项目根：靠 .ucfroot 标记，本文件搬到哪都对
APP = os.path.join(UCF_ROOT, "app")
for _p in (os.path.join(APP, "core"), APP):
    if _p not in sys.path:
        sys.path.insert(0, _p)

from ui import role as R          # noqa: E402
from ui.consts import TAB_GROUPS, TAB_OLD_MAP, USER_PAGES  # noqa: E402

FAIL = []


def check(cond, what):
    if cond:
        print("  OK   " + what)
    else:
        print("  !!   " + what)
        FAIL.append(what)


def read(rel):
    with open(os.path.join(UCF_ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def main():
    print("== 1) normalize_role")
    for raw, want in (("user", "user"), ("DEV", "dev"), ("用户", "user"), ("开发者", "dev"),
                      (" 2 ", "dev"), ("xx", ""), ("", ""), (None, "")):
        check(R.normalize_role(raw) == want, "normalize_role(%r) = %r" % (raw, want))

    print("== 2) UCF_ROLE 环境变量")
    old = os.environ.get("UCF_ROLE")
    try:
        os.environ["UCF_ROLE"] = "开发者"
        check(R.env_role() == "dev", "UCF_ROLE=开发者 -> dev")
        os.environ.pop("UCF_ROLE", None)
        check(R.env_role() == "", "没设 UCF_ROLE -> 空（回落到配置 / 弹窗）")
    finally:
        if old is None:
            os.environ.pop("UCF_ROLE", None)
        else:
            os.environ["UCF_ROLE"] = old

    print("== 3) 用户身份的四页")
    dev_pages = [p for _g, pages in TAB_GROUPS for p in pages]
    check(tuple(USER_PAGES) == ("地图", "成品", "部署", "关于"),
          "USER_PAGES = 地图 / 成品 / 部署 / 关于（实际 %s）" % (USER_PAGES,))
    check(set(USER_PAGES) - {"成品", "关于"} <= set(dev_pages),
          "用户页除成品 / 关于外都在开发页里")
    check("成品" not in dev_pages, "成品是用户只读页，不占开发页名额")
    check("关于" not in dev_pages, "关于只给用户身份，不占开发页名额")
    check(not (set(USER_PAGES) & {"人机路点", "录制", "数据", "可视化",
                                  "车测", "日志采集"}),
          "用户身份里没有开发页")

    print("== 4) 开发身份的 9 页")
    # 2026-11-26：「导出」页连同 Ctrl+E 导出一起删了；2026-11-27：「快捷键」页也删了；
    # 2026-12-07：「地图总览」页删了；2026-12-13：「路点数据」拆成 路线制作 / 地图路点管理 / 数据
    check(len(dev_pages) == len(set(dev_pages)) == 9, "开发页 9 个、不重不漏（实际 %d）" % len(dev_pages))
    check([g[0] for g in TAB_GROUPS] == ["插件开关", "地图路点管理", "路线制作", "数据",
                                         "部署与测试", "诊断工具"],
          "6 个功能组的名字和顺序")
    check(all(p in TAB_OLD_MAP for p in dev_pages), "TAB_OLD_MAP 覆盖全部页名（旧配置能迁移）")

    print("== 5) 入口与模块")
    con = read(os.path.join("app", "控制台.pyw"))
    check("def on_flat_tab" in con, "控制台有 on_flat_tab()（用户身份两页平铺）")
    check("def switch_role" in con, "控制台有 switch_role()")
    check("App(role=role)" in con, "main() 按身份创建窗口")
    check("def ask_role" in read(os.path.join("app", "ui", "role.py")), "ui/role.py 有 ask_role()")

    print("== 6) 身份写在配置里")
    ui = read(os.path.join("app", "ui", "role.py"))
    check('ui["role"]' in ui and "UCF_ROLE" in ui, "role.py 读写 ui.role / UCF_ROLE")

    print("== 7) 身份开关")
    check(R.ROLE_SWITCH_OPEN is True, "ROLE_SWITCH_OPEN=True（用户 / 开发者可切换）")
    check("state=(\"normal\" if ROLE_SWITCH_OPEN else \"disabled\")" in con,
          "切换身份按钮按 ROLE_SWITCH_OPEN 启用")
    check("role = env_role() or role_from_cfg() or ROLE_USER" in con
          and "role = ask_role()" not in con,
          "0.3 首次启动默认用户，不再弹身份选择")
    check("def _apply_frozen_role_env(role)" in con,
          "安装版按身份设置日志 / 只读开关（用户不写日志，开发者照常写）")
    check('elif page == "成品"' in con and "build_user_final_tab(frame)" in con,
          "控制台把「成品」分派到用户只读页")
    check('elif page == "关于"' in con and "build_about_tab(frame)" in con,
          "控制台把「关于」分派到用户只读页")
    way = read(os.path.join("app", "tabs", "waypoint.py"))
    check("def build_user_final_tab" in way and "def refresh_user_final" in way,
          "waypoint.py 有用户「成品」页的构建与刷新")

    if FAIL:
        print("\n!! %d 项没过" % len(FAIL))
        return 1
    print("\nOK: 用户四页 / 开发九页 / 组名 / 旧配置迁移 都对得上")
    return 0


if __name__ == "__main__":
    sys.exit(main())
