#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""发布自检：控制台冻结版的部署运行时依赖（2026-12-26）。

跑法：python app/tests/test_packaging_runtime_deps.py

0.3 初版安装器漏打 UnityPy，用户首次部署合成公共场景名册时报
No module named UnityPy。这里锁住修复：版本钉在构建环境、spec 显式收集、
build_console 在清空 release 之前先验证构建环境能 import，并在构建产物存在时对账。
"""
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
REPO = os.path.dirname(os.path.dirname(ROOT))
FAIL = []


def check(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(*parts):
    with open(os.path.join(ROOT, *parts), "r", encoding="utf-8-sig") as f:
        return f.read()


def main():
    print("== 1) 构建依赖清单固定 UnityPy 1.25.4")
    req = read("app", "packaging", "requirements-build.txt")
    check("UnityPy==1.25.4" in req, "requirements-build.txt 固定 UnityPy==1.25.4")
    check("roster_compose" in req and "globalgamemanagers" in req, "依赖清单写明首次部署合成场景名册会用到它")

    print("== 2) spec 显式收集整个 UnityPy 包")
    spec = read("app", "packaging", "console_onedir.spec")
    check("from PyInstaller.utils.hooks import collect_data_files, collect_submodules" in spec,
          "spec 引入 collect_submodules 和 collect_data_files")
    check('collect_submodules("UnityPy")' in spec and 'collect_data_files("UnityPy")' in spec,
          "收集 UnityPy 的全部子模块和包内数据")
    check("collect_data_files(\"customtkinter\") + unitypy_datas" in spec, "UnityPy 的 lzma.tpk 等数据并入 datas")
    check("*unitypy_hidden" in spec, "UnityPy 子模块加入 hiddenimports")
    check("UnityPy.UnityPyBoost" in spec and "UnityPyBoost" in spec and "lzma.tpk" in spec,
          "spec 缺原生扩展或 Tpk 数据时直接失败")

    print("== 3) build_console 清空 release 前先验依赖")
    script = read("app", "packaging", "build_console.ps1")
    probe = script.find("import UnityPy; print(UnityPy.__version__)")
    clear_release = script.find("Remove-Item -LiteralPath $release")
    check(probe > 0 and clear_release > probe, "UnityPy 探测在删除 release / build_console 之前")
    check("\"$unityPyVersion\".Trim() -ne '1.25.4'" in script, "构建环境版本不是 1.25.4 时直接抛错")
    check("requirements-build.txt" in script, "报错信息给出补装命令")

    print("== 4) 构建环境可用性与名册合成")
    vpy = os.path.join(REPO, "04-正式发行版", ".venv-build", "Scripts", "python.exe")
    if not os.path.isfile(vpy):
        check(False, "未找到共享构建环境：%s" % vpy)
    else:
        probe_code = (
            "import sys; sys.path.insert(0, %r); import UnityPy, roster_compose as RC; "
            "base=open(%r, 'rb').read(); "
            "out=RC.compose_contributions(base, [(205, 'Assets/Scenes/TeamDeath/Desert205.unity'), (206, 'Assets/Scenes/Special/KnifeDownTD035.unity')]); "
            "print(UnityPy.__version__, len(out), RC.sha_bytes(out))"
        ) % (os.path.join(ROOT, "app", "core"), os.path.join(ROOT, "run", "payload", "roster_base", "globalgamemanagers"))
        cp = subprocess.run([vpy, "-c", probe_code], capture_output=True, text=True, encoding="utf-8",
                            errors="replace", timeout=60)
        line = (cp.stdout or "").strip().splitlines()[-1] if (cp.stdout or "").strip() else ""
        check(cp.returncode == 0 and line == "1.25.4 1614608 f20e9cc7ab4d387f18f47b14068f15dd51961bb33c571a36bebd897dd904f39c",
              "构建环境 UnityPy 1.25.4 实际合成 14 条名册，哈希与地图补丁登记一致：%s" % (line or (cp.stderr or "")[-160:]))

    print("== 5) 若存在本次构建产物，核对冻结包清单")
    toc = os.path.join(ROOT, "build_console", "work", "console_onedir", "PYZ-00.toc")
    if os.path.isfile(toc):
        raw = open(toc, "r", encoding="utf-8", errors="replace").read()
        for name in ("UnityPy", "UnityPy.environment", "UnityPy.helpers.CompressionHelper", "UnityPy.helpers.Tpk",
                     "UnityPy.files.SerializedFile", "UnityPy.export.AudioClipConverter", "lz4.block", "brotli", "tpk_ar"):
            check(("'%s'" % name) in raw, "冻结清单包含 %s" % name)
        intdir = os.path.join(ROOT, "build_console", "dist", "UCF控制台0.3.2", "_internal")
        if os.path.isdir(intdir):
            boost = os.path.join(intdir, "UnityPy", "UnityPyBoost.cp312-win_amd64.pyd")
            tpk = os.path.join(intdir, "UnityPy", "resources", "lzma.tpk")
            check(os.path.isfile(boost) and os.path.getsize(boost) > 100000, "冻结目录带 UnityPyBoost.cp312-win_amd64.pyd 原生扩展")
            check(os.path.isfile(tpk) and os.path.getsize(tpk) == 207720, "冻结目录带 207,720 字节的 UnityPy/resources/lzma.tpk")
    else:
        print("  SKIP 尚未构建，跳过成品清单检查")

    if FAIL:
        print("\n!! %d 项没过" % len(FAIL))
        return 1
    print("\nOK: UnityPy 1.25.4 已进入构建依赖、冻结收集和清空 release 前的预检")
    return 0


if __name__ == "__main__":
    sys.exit(main())
