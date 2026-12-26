# -*- mode: python ; coding: utf-8 -*-
# 控制台 0.3.2 onedir 打包脚本。
# 用法：$env:UCF_CONSOLE_STAGE=...; pyinstaller --workpath ... --distpath ... app\packaging\console_onedir.spec
# 数据分拣在 stage_console.py，spec 收集 stage、Tcl/Tk 和冻结版运行时依赖 UnityPy。
import os
import sys
import shutil

from PyInstaller.utils.hooks import collect_data_files, collect_submodules

current_dir = os.path.dirname(os.path.abspath(SPEC))       # app\packaging
app_dir = os.path.dirname(current_dir)                     # app
root = os.path.dirname(app_dir)                            # ucf_mod

sys.path.insert(0, app_dir)
from ui.consts import APP_VERSION  # noqa: E402

app_name = "UCF控制台" + APP_VERSION
stage = os.environ.get("UCF_CONSOLE_STAGE") or os.path.join(
    root, "build_console", "stage")
if not os.path.isdir(stage):
    raise FileNotFoundError("控制台 stage 不存在：%s（先跑 stage_console.py）" % stage)

# 0.3 部署首次合成公共场景名册（deploy_mod.build_plan -> roster_compose.compose）必须在
# 冻结版里 import UnityPy。它延迟导入、带原生 UnityPyBoost 扩展、Tpk 子模块和 lzma.tpk 数据，
# 只靠自动分析曾漏打进 exe；这里显式收集整个包，缺包直接让 spec 载入失败。
import UnityPy  # noqa: E402  构建环境没装时在这里就报错，不能等到用户首次部署
unitypy_hidden = collect_submodules("UnityPy")
unitypy_datas = collect_data_files("UnityPy")
unitypy_dir = os.path.dirname(os.path.abspath(UnityPy.__file__))
unitypy_boost = [fn for fn in os.listdir(unitypy_dir)
                 if fn.startswith("UnityPyBoost") and fn.endswith(".pyd")]
unitypy_tpk = [src for src, _dst in unitypy_datas if str(src).endswith("lzma.tpk")]
if ("UnityPy" not in unitypy_hidden or "UnityPy.UnityPyBoost" not in unitypy_hidden
        or not unitypy_boost or not unitypy_tpk):
    raise RuntimeError("UnityPy 收集不完整：需要 UnityPy 1.25.4 的隐藏模块、UnityPyBoost 扩展和 lzma.tpk")
datas = collect_data_files("customtkinter") + unitypy_datas


def add_tree(source, target, excludes=()):
    if not os.path.isdir(source):
        return
    for base, dirs, files in os.walk(source):
        dirs[:] = [d for d in dirs if d not in excludes and not d.startswith("__pycache__")]
        rel = os.path.relpath(base, source)
        out = target if rel == "." else os.path.join(target, rel)
        for fn in files:
            if fn.endswith((".pyc", ".pyo")):
                continue
            datas.append((os.path.join(base, fn), out))


add_tree(os.path.join(stage, "data"), "data")
add_tree(os.path.join(stage, "run"), "run")
ucfroot = os.path.join(stage, ".ucfroot")
if os.path.isfile(ucfroot):
    datas.append((ucfroot, "."))

# Tcl/Tk：与修改器打包规范一致，从本机 Python 取一份，避免目标机缺 Tcl/Tk。
python_tcl_dir = os.path.join(sys.base_prefix, "tcl")
local_tcl_library = os.path.join(python_tcl_dir, "tcl8.6")
local_tk_library = os.path.join(python_tcl_dir, "tk8.6")
local_tcl_modules = os.path.join(python_tcl_dir, "tcl8")
for p in (os.path.join(local_tcl_library, "init.tcl"),
          os.path.join(local_tk_library, "tk.tcl")):
    if not os.path.isfile(p):
        raise FileNotFoundError("本机 Python 缺少 Tcl/Tk：%s" % p)

tcl_stage = os.path.join(root, "build_console", "tcltk_staging")
if os.path.isdir(tcl_stage):
    shutil.rmtree(tcl_stage)
os.makedirs(tcl_stage, exist_ok=True)
shutil.copytree(local_tcl_library, os.path.join(tcl_stage, "tcl8.6"),
                ignore=shutil.ignore_patterns("demos", "*.lib", "tclConfig.sh"))
shutil.copytree(local_tk_library, os.path.join(tcl_stage, "tk8.6"),
                ignore=shutil.ignore_patterns("demos", "*.lib", "tkConfig.sh"))
shutil.copytree(local_tcl_modules, os.path.join(tcl_stage, "tcl8"))

add_tree(os.path.join(tcl_stage, "tcl8.6"), "_tcl_data")
add_tree(os.path.join(tcl_stage, "tk8.6"), "_tk_data")
add_tree(os.path.join(tcl_stage, "tcl8"), "tcl8")

binaries = []
python_dlls_dir = os.path.join(sys.base_prefix, "DLLs")
for binary_name in ("_tkinter.pyd", "tcl86t.dll", "tk86t.dll"):
    p = os.path.join(python_dlls_dir, binary_name)
    if not os.path.isfile(p):
        raise FileNotFoundError("本机 Python 缺少 Tcl/Tk 二进制：%s" % p)
    binaries.append((p, "."))

a = Analysis(
    [os.path.join(app_dir, "控制台.pyw")],
    pathex=[
        app_dir,
        os.path.join(app_dir, "core"),
        os.path.join(app_dir, "tabs", "deploy"),
        os.path.join(app_dir, "tabs", "record"),
        os.path.join(app_dir, "tabs", "dev"),
    ],
    binaries=binaries,
    datas=datas,
    hiddenimports=[
        "customtkinter",
        "PIL",
        "ui.about",
        # UnityPy 及全部子模块：部署阶段合成 globalgamemanagers 的运行时依赖。
        *unitypy_hidden,
        "deploy_tab",
        "first_run",
        "gamepatch",
        "ucf_paths",
        "map_table",
        "ucf_rec",
        "ucf_trace",
        "tabs.deploy.deploy_tab",
        "tabs.record.tab",
        "tabs.dev.tab",
    ],
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[],
    noarchive=False,
)

pyz = PYZ(a.pure, a.zipped_data)

exe = EXE(
    pyz,
    a.scripts,
    [],
    exclude_binaries=True,
    name=app_name,
    console=False,
    strip=False,
    upx=False,
    uac_admin=True,
    icon=None,
)

coll = COLLECT(
    exe,
    a.binaries,
    a.zipfiles,
    a.datas,
    name=app_name,
)
