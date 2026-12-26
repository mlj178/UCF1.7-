#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""测试包 / 成品版本：台账、选择、启动、发布、还原、校验。

2026-11-24 目录重构：从 app/控制台.pyw 拆出，方法体原样搬，只换文件位置。
"""


import json
from tkinter import messagebox
import io
import os
import re
import shutil
import subprocess
import sys
import threading
import time
import tkinter as tk

import customtkinter as ctk

from ui.consts import CREATE_NO_WINDOW, FONT, FONT_S
from ui.env import DEV, FINAL_ROOT, HERE, MARKERS, NAVCMD, NAVDATA, ND, P, PACKS
from ui.maps import folder_alias, map_folder, map_scene
from ui.util import _python, game_running


_FINAL_FP_RE = re.compile(r"^n\d+-[0-9a-f]{16}\.txt$", re.I)   # 成品版本里的真图（不含 nogen.txt）

#: 草稿文件（含插件写的 .bak-rec- / .bak-jump- 备份）：删草稿时整组搬走
_DRAFT_ANY_RE = re.compile(r"^n\d+-[0-9a-f]{16}\.txt(\..*)?$", re.I)

#: 本图编辑标记（<图>\markers.txt）的中文名：顺序就是界面上那一行的顺序
MARKER_LABELS = (("area", "守卫区"), ("nanopos", "守卫点"), ("crouch", "蹲守点"),
                 ("tag", "标签"), ("spawn", "出生点"))

#: markers.txt 里全部行类型：弹窗按这张表列条数（含界面汇总不算的入口 / 逃跑 / 红蓝箱）
MARKER_SHOW = (("area", "守卫区"), ("nanopos", "守卫点"), ("crouch", "蹲守点"),
               ("tag", "标签"), ("spawn", "出生点"), ("spawndel", "删原生出生点"),
               ("entrance", "守卫区视野"), ("escape", "逃跑点"),
               ("spawnadd", "加出生点"), ("redbox", "红箱"), ("bluebox", "蓝箱"))


_CMD_SEQ = 0


def _size_text(n):
    r"""字节数给界面看：「空 / 812 B / 61 KB / 1.2 MB」，不显示小数点后多余的 0。"""
    n = int(n or 0)
    if n <= 0:
        return "空"
    if n < 1024:
        return "%d B" % n
    if n < 1024 * 1024:
        return "%.0f KB" % (n / 1024.0)
    return "%.1f MB" % (n / (1024.0 * 1024.0))


def _read_marker_kinds(path):
    r"""markers.txt 逐行数一遍：{行类型: 条数}；文件不在 / 读不了返回空 dict。"""
    out = {}
    if not path:
        return out
    try:
        with open(path, "r", encoding="utf-8", errors="replace") as f:
            for line in f:
                s = line.strip()
                if not s or s.startswith("#"):
                    continue
                kind = s.split()[0]
                out[kind] = out.get(kind, 0) + 1
    except OSError:
        pass
    return out


def _read_navedit_counts(path):
    r"""navedit.txt 的 (补块数, 旧挖洞行数)。

    2026-12-14 起挖面直接改 navmesh.bin，navedit 里不再写 cut 行；
    这里仍返回第二个数，只为把旧文件里的残留行数出来提示迁移，正常是 0。
    """
    add = cut = 0
    if not path:
        return add, cut
    try:
        with open(path, "r", encoding="utf-8", errors="replace") as f:
            for line in f:
                s = line.strip()
                if s.startswith("add "):
                    add += 1
                elif s.startswith("cut "):
                    cut += 1
    except OSError:
        pass
    return add, cut


def _path_tree_size(path):
    r"""文件或目录累计：(文件数, 字节数)；读不了的跳过。"""
    if os.path.isfile(path):
        try:
            return 1, os.path.getsize(path)
        except OSError:
            return 0, 0
    n = b = 0
    for dirpath, _dirs, files in os.walk(path):
        for fn in files:
            try:
                b += os.path.getsize(os.path.join(dirpath, fn))
                n += 1
            except OSError:
                pass
    return n, b


def _marker_text(kinds):
    r"""「守卫区 13 · 守卫点 31 · 守卫区视野 27」——弹窗里删之前要看见的全部条数。

    界面那行只用 MARKER_LABELS 的 5 类；删标记会把 entrance / escape / 红蓝箱一起挪走，
    所以这里一张表列全，免得删完又问「怎么还有」。
    """
    if not kinds:
        return "无"
    bits = ["%s %d" % (lab, kinds[k]) for k, lab in MARKER_SHOW if kinds.get(k)]
    return " · ".join(bits) if bits else "（文件里没有有效条目）"


def prepare_final_root():
    r"""成品开跑前补齐三件事（幂等，每次启动游戏前调一次）：

      1) nogen.txt —— 编辑中的 grow/keep 草稿都带这个文件（空图标记，兼容旧数据），成品要一致；
      2) *.txt 设只读 —— 成品不允许游戏内保存（DLL 的 fopen("w") 会失败）；
      3) navmesh.bin 设只读 —— 可走面发布进成品后同样不许改。

    一图一夹（2026-11-27）：成品在 <图>\final\<指纹>.txt，没有"一个大 final 目录"了。
    返回成品根（= data\maps，给控制台的 UCF_PACK_DIR 用）；一份成品都没有就返回空串。
    """
    n = 0
    readonly = os.environ.get("UCF_READONLY_DATA") == "1"
    for name in P.folder_names():
        d = P.final_dir(name)
        if not os.path.isdir(d):
            continue
        if not readonly:
            try:
                ng = os.path.join(d, "nogen.txt")
                if not os.path.isfile(ng):
                    with open(ng, "w", encoding="utf-8", newline="\n") as f:
                        f.write("")
            except OSError:
                pass
        try:
            for fn in os.listdir(d):
                is_route = bool(_FINAL_FP_RE.match(fn))
                if not (is_route or fn.lower() == P.NAVMESH.lower()):
                    continue
                if not readonly:
                    try:
                        os.chmod(os.path.join(d, fn), 0o444)
                    except OSError:
                        pass
                if is_route:
                    n += 1
        except OSError:
            pass
    return FINAL_ROOT if n else ""


def final_stats():
    r"""成品统计：{n, maps:{指纹:...}, latest}；读不了当空。"""
    try:
        return ND.final_store_stats()
    except Exception:                 # noqa: BLE001
        return {"n": 0, "maps": {}, "latest": ""}


def final_bytes():
    r"""成品占多大 / 最近发布（<图>\final\<指纹>.txt 加起来）。"""
    n = 0
    latest = 0.0
    for name in P.folder_names():
        d = P.final_dir(name)
        try:
            for fn in os.listdir(d):
                if not _FINAL_FP_RE.match(fn):
                    continue
                st = os.stat(os.path.join(d, fn))
                n += st.st_size
                latest = max(latest, st.st_mtime)
        except OSError:
            pass
    return n, latest


def final_versions():
    r"""兼容旧调用：成品最多只有一个“当前”，有图就返回一条，没有就空列表。

    2026-11-24 起界面不再用版本下拉；这个函数只留给还没改完的旧代码/自检。
    """
    st = final_stats()
    if not st.get("n"):
        return []
    return [{"name": "final", "exists": True, "maps": st.get("maps") or {},
             "created": st.get("latest") or "", "updated": st.get("latest") or ""}]


def final_current_name():
    r"""成品有图就返回固定名 final；没有就空串（启动成品 = 全原生）。"""
    try:
        return "final" if final_stats().get("n") else ""
    except Exception:                 # noqa: BLE001
        return ""


def pack_name_ok(name):
    r"""包名只能用英文字母、数字、下划线、短横线（插件是 C + ANSI 路径，中文读不了）。"""
    return bool(re.match(r"^[A-Za-z0-9_-]{1,48}$", name or ""))


def pack_id_ok(pid):
    r"""包 id = 地图文件夹/包名：文件夹允许中文（如 TransportShip运输船），包名仍只认英文。"""
    parts = [s for s in str(pid or "").replace("\\", "/").split("/") if s]
    if not (1 <= len(parts) <= 2):
        return False
    if len(parts) == 1:
        return pack_name_ok(parts[0])            # 老布局：根目录平铺的包名
    folder, name = parts
    if not pack_name_ok(name):
        return False
    return (bool(re.match(r'^[^\\/:*?"<>|]{1,30}$', folder))
            and folder not in (".", ".."))


def pack_dir(pid):
    r"""包 id → 目录：TransportShip/blank_b → packs\TransportShip\blank_b。

    一图一夹（2026-11-29）：单层 id 就是图文件夹名，草稿在 <图>\edit\；
    还没迁移的旧布局退回 <图>\ 根下。老布局（packs\blank_b，没分类）也认。
    """
    parts = [s for s in str(pid).replace("\\", "/").split("/") if s]
    if len(parts) == 1:
        base = os.path.join(PACKS, parts[0])
        ed = os.path.join(base, P.EDIT_SUB)
        if os.path.isdir(ed):
            return P.runtime_dir(ed)          # 新布局 <图>\edit\output\；老布局退回 edit\
        return base
    return os.path.join(PACKS, *parts)


def _is_pack_dir(path):
    r"""目录里有没有包的内容：manifest.json 或 <指纹>.txt（新布局在 output\ 里）。"""
    if os.path.isfile(os.path.join(path, "manifest.json")):
        return True
    try:
        return any(re.match(r"^n\d+-[0-9a-fA-F]{16}\.txt$", fn)
                   for fn in os.listdir(P.runtime_dir(path)))
    except OSError:
        return False


def draft_present(pid):
    r"""这个包 id 现在有没有草稿：目录里有 manifest.json 或 <指纹>.txt。"""
    d = pack_dir(pid)
    return bool(d and os.path.isdir(d) and _is_pack_dir(d))


def _is_map_root(path):
    r"""这个目录是不是「一张图的文件夹」：点图 / 可走面 / 标记 / edit\ / native\ / final\ 有一个就行。

    2026-11-27 一图一夹以后草稿就在图文件夹里。老版本的 load_packs() 只认 manifest.json /
    <指纹>.txt，于是删完草稿的图文件夹会被当成「老布局的图/包」继续往下找，
    把 <图>\final\<指纹>.txt 列成一个叫 final 的草稿（对比表里多一行假的）。
    """
    for fn in ("map.json", "navmesh.bin", "markers.txt"):
        if os.path.isfile(os.path.join(path, fn)):
            return True
    for sub in (P.EDIT_SUB, P.NATIVE_SUB, P.FINAL_SUB):
        if os.path.isdir(os.path.join(path, sub)):
            return True
    return False


def runtime_fp(lv, fp=""):
  r"""草稿文件 / 插件眼里的指纹：纯面图（没有 map.json）补完点图后是 n0-…（0 个点）。

  2026-11-27：胜利广场 / 死亡擂台 场景里没有 PointGraph，插件现场补一张 0 点的，
  运行期指纹就是 n0-0000000000000000（和飓风危城一样）。控制台这边它们的 map.json
  指纹是空串（不能冒充飓风危城去做 find_map_doc / 成品的按指纹查找），
  只在「写草稿文件名 / 告诉插件 UCF_FP」时换成这个运行期指纹。
  """
  if fp:
    return fp
  return "n0-0000000000000000" if lv else ""


def pack_manifest(pid):
    r"""读 <图>\edit\manifest.json（老布局在 <图>\ 根下 / packs\<图>\<包>\）；没有就返回空 dict。"""
    try:
        with open(os.path.join(P.edit_root_of(pack_dir(pid)), "manifest.json"), "r", encoding="utf-8") as f:
            doc = json.load(f)
        return doc if isinstance(doc, dict) else {}
    except (OSError, ValueError):
        return {}


def pack_txt(pid, fp=""):
    r"""包内某张图的 txt；不给指纹就取第一个。"""
    d = pack_dir(pid)
    if fp:
        p = os.path.join(d, fp + ".txt")
        return p if os.path.isfile(p) else ""
    try:
        files = sorted(fn for fn in os.listdir(d) if fn.endswith(".txt") and not fn.startswith("_"))
    except OSError:
        return ""
    return os.path.join(d, files[0]) if files else ""


def pack_target_fp(pid):
    r"""这个包针对哪张图：manifest.fp 优先，其次 <指纹>.txt 的文件名。"""
    fp = str(pack_manifest(pid).get("fp") or "")
    if fp:
        return fp
    p = pack_txt(pid)
    if p:
        base = os.path.basename(p)[:-4]
        if re.match(r"^n\d+-[0-9a-fA-F]{16}$", base):
            return base
    return ""


def pack_summary(pid, fp=""):
    r"""包内容摘要：空白地图(grow) / 原版+新增(keep)？几个加点 / 删点 / 加边 / 删边、最后写入时间。"""
    p = pack_txt(pid, fp)
    out = {"path": p, "grow": False, "keep": False,
           "nadd": 0, "ndel": 0, "eadd": 0, "edel": 0, "mtime": 0.0}
    if not p:
        return out
    try:
        with open(p, "r", encoding="utf-8", errors="replace") as f:
            for ln in f:
                s = ln.strip()
                if not s or s.startswith("#"):
                    continue
                if s in ("grow", "blank"):
                    out["grow"] = True       # blank 是旧写法：原生点全禁 + AddNode 新建
                elif s == "keep":
                    out["keep"] = True       # 原版基础 + 新增：原生点默认保留，删 / 移 / 加点按增量套
                elif s.startswith("node add "):
                    out["nadd"] += 1
                elif s.startswith("node del "):
                    out["ndel"] += 1
                elif s.startswith("edge "):
                    bits = s.split()
                    verb = bits[1] if len(bits) > 1 else ""
                    if verb in ("add", "out", "in"):
                        out["eadd"] += 1
                    elif verb in ("del", "delout", "delin"):
                        out["edel"] += 1
        out["mtime"] = os.stat(p).st_mtime
    except OSError:
        pass
    return out


def write_nav_cmd(cmd, name="", fp="", extra=None):
    r"""给运行中的插件写一条命令（原子替换，插件不会读到半截文件）。

    seq 必须单调递增：同一毫秒点两下也不能被插件当成同一条。
    extra 是附加行（例如 brush=normal / menu=on），插件按 key=value 读。
    name 传的是图文件夹名：一图一夹会自动补成「<图>\edit\output」，插件据此找草稿和 markers。
    """
    if name and "/" not in name and "\\" not in name:
        base = os.path.join(PACKS, name)
        ed = os.path.join(base, P.EDIT_SUB)
        if os.path.isdir(os.path.join(ed, P.OUT_SUB)):
            name = name + "\\" + P.EDIT_SUB + "\\" + P.OUT_SUB
        elif os.path.isdir(ed):
            name = name + "\\" + P.EDIT_SUB
    global _CMD_SEQ
    ms = int(time.time() * 1000)
    _CMD_SEQ = ms if ms > _CMD_SEQ else (_CMD_SEQ + 1)
    lines = ["seq=%d" % _CMD_SEQ, "cmd=%s" % cmd]
    if name:
        lines.append("pack=%s" % name)
    if fp:
        lines.append("fp=%s" % fp)
    for key, value in (extra or {}).items():
        if value is None or value == "":
            continue
        lines.append("%s=%s" % (key, value))
    d = os.path.dirname(NAVCMD)
    if d:
        os.makedirs(d, exist_ok=True)
    tmp = NAVCMD + ".tmp"
    # 包 id 里可能带中文地图文件夹；插件是 ANSI(GBK) 文件路径，命令文件也按 GBK 写。
    with open(tmp, "w", encoding="gbk", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    os.replace(tmp, NAVCMD)
    return _CMD_SEQ


def load_packs():
    r"""packs\ 下所有测试包 id：地图文件夹/包名（老布局的 packs\<包名> 也算，排后面）。"""
    out = []
    try:
        entries = sorted(os.listdir(PACKS))
    except OSError:
        return out
    for entry in entries:
        if entry.startswith("_"):
            continue
        d = os.path.join(PACKS, entry)
        if not os.path.isdir(d):
            continue
        if _is_pack_dir(os.path.join(d, P.EDIT_SUB)):
            out.append(entry)                      # 新布局：草稿在 <图>\edit\
            continue
        if _is_pack_dir(d):
            out.append(entry)                      # 旧布局：草稿直接放在 <图>\ 根下
            continue
        if _is_map_root(d):
            continue                               # 图文件夹：native\ / final\ 是图数据，不是包
        try:
            subs = sorted(os.listdir(d))
        except OSError:
            continue
        for sub in subs:
            sd = os.path.join(d, sub)
            if sub.startswith("_") or not os.path.isdir(sd):
                continue
            if _is_pack_dir(sd):
                out.append("%s/%s" % (entry, sub))
    return out


def migrate_flat_packs():
    r"""把老的 packs\<包名>\ 自动挪进 packs\<地图文件夹>\<包名>\；返回 [(旧, 新)]。

    文件夹名用地图英文场景名（插件是 C + ANSI 路径，读不了中文目录）。
    目标已存在就原地不动，绝不覆盖。
    """
    moved = []
    try:
        entries = sorted(os.listdir(PACKS))
    except OSError:
        return moved
    for entry in entries:
        d = os.path.join(PACKS, entry)
        if entry.startswith("_") or not os.path.isdir(d) or not _is_pack_dir(d):
            continue
        man = pack_manifest(entry)                # 老布局按平铺名字读
        fp = str(man.get("fp") or "")
        if not fp:
            fp = pack_target_fp(entry)
        folder = map_folder(str(man.get("level") or ""), fp)
        dst = os.path.join(PACKS, folder, entry)
        if os.path.abspath(dst) == os.path.abspath(d) or os.path.isdir(dst):
            continue
        try:
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            shutil.move(d, dst)
        except OSError:
            continue
        moved.append((entry, "%s/%s" % (folder, entry)))
    return moved


def _navdata_inproc(args):
    r"""安装版（PyInstaller）没有独立的 python.exe，navdata.py 也不再以文件形式躺在盘上。

    直接调已打包进来的 navdata.main()，把 stdout 收成字符串贴回「数据」页；
    只用于控制台点按钮的这几条命令，命令行仍走子进程。
    """
    import contextlib
    import traceback

    buf = io.StringIO()
    old_argv = sys.argv
    code = -1
    try:
        sys.argv = ["navdata.py"] + [str(a) for a in args]
        with contextlib.redirect_stdout(buf), contextlib.redirect_stderr(buf):
            try:
                code = ND.main()
            except SystemExit as exc:
                if isinstance(exc.code, str):
                    buf.write(exc.code + "\n")
                    code = 1
                elif isinstance(exc.code, int):
                    code = exc.code
                else:
                    code = 0
    except Exception:                       # noqa: BLE001
        buf.write("\n" + traceback.format_exc())
        code = -1
    finally:
        sys.argv = old_argv
    return (0 if code is None else code), buf.getvalue()


class PackMixin:
    # ---- 原来三个 .bat 的按钮：后台跑 navdata.py，输出贴回本页 ----
    def run_navdata(self, args, title):
        if getattr(self, "_busy", ""):
            self.set_status("正在执行：%s，等它跑完" % self._busy)
            return
        self._busy = title
        self.data_out.configure(state="normal")
        self.data_out.insert("end", "\n> python navdata.py %s\n" % " ".join(args))
        self.data_out.see("end")
        self.data_out.configure(state="disabled")
        self.set_status("%s …" % title)
        env = dict(os.environ)
        env["PYTHONIOENCODING"] = "utf-8"
        env.setdefault("UCF_PROFILE", "dev")

        def work():
            try:
                if getattr(sys, "frozen", False):
                    code, text = _navdata_inproc(args)
                else:
                    cp = subprocess.run([_python(), NAVDATA] + list(args), cwd=HERE, env=env,
                                        capture_output=True, timeout=300,
                                        creationflags=CREATE_NO_WINDOW)
                    text = ((cp.stdout or b"").decode("utf-8", "replace")
                            + (cp.stderr or b"").decode("utf-8", "replace"))
                    code = cp.returncode
            except Exception as exc:                       # noqa: BLE001
                text, code = "执行失败：%s" % exc, -1
            self._q.put((title, code, text))

        threading.Thread(target=work, daemon=True).start()

    def _navdata_done(self, title, code, text):
        self._busy = ""
        self.data_out.configure(state="normal")
        self.data_out.insert("end", (text.strip() or "（没有输出）") + "\n")
        self.data_out.see("end")
        self.data_out.configure(state="disabled")
        self.set_status("%s %s" % (title, "完成" if code == 0 else "失败（退出码 %s）" % code))
        self.refresh_data()
        if hasattr(self, "wp_meta"):
            self.refresh_wp_status()
        self.refresh_final_combo()
        self.refresh_compare()
        self.refresh_launch_strip()
        if title in ("删除本图草稿", "清理这张图", "清理路点草稿"):
            kept = getattr(self, "_clean_done", "")
            prefix = (kept + "；") if kept else ""
            self._clean_done = ""
            if code != 0:
                self.set_status(prefix + "草稿没删掉（看上面的输出）")
                return
            tail = ""
            if getattr(self, "pack_on", None) and self.pack_on.get() and not self.draft_exists():
                # 启动档还停在「编辑中」时这张图已经没草稿了：说清楚，免得以为没生效
                tail = "；启动档还是「编辑中」，这张图会走原版，要做新的点「开始编辑这张图」"
            self.set_status(prefix + "草稿已删：这张图回到「还没有草稿」" + tail)

    def _guard_game(self, title):
        r"""游戏开着时部署/还原不会报错，但这一局读的还是旧数据 —— 先问一句，别让人以为改完没生效。"""
        if not game_running():
            return True
        return messagebox.askyesno(title, "游戏正在运行：这一局已经读进内存的数据不会变。\n"
                                          "要现在继续吗？（想让它这次生效就先关游戏）", parent=self)

    def ask_publish(self):
        r"""发布确认：只发布当前地图，成品里同图那份会被覆盖。取消返回 False。"""
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if not folder or not fp:
            return False
        if self.draft_exists():
            nd, ed = self.draft_counts()
            head = "把「%s」的草稿发布到成品？\n\n草稿：%d 点 / %d 边" % (lab or lv, nd, ed)
        else:
            return False
        if ND.final_store_has(fp, folder):
            head += "\n成品里已有这张图的一份，会被覆盖；旧文件自动留 1 份快照。"
        else:
            head += "\n成品里还没有这张图，这是第一次发布。"
        head += "\n\n发布后，启动「成品」就会加载它。继续？"
        return messagebox.askyesno("发布这张图到成品", head, parent=self)

    def do_promote(self):
        r"""编辑中 -> 成品：覆盖 final\<指纹>.txt（和编辑中同一套加载逻辑）。

        不再新建版本、不再整套复制；旧成品由 navdata.py 自动留快照。
        """
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if not folder:
            self.set_status("先在「编辑中」页选一张图")
            return
        lv, _lab, fp = self.current_map()
        if not fp:
            self.set_status("先在「编辑中」页选一张图")
            return
        if fp.startswith("n0-") and lv not in ND.PUBLISHABLE_ZERO_FP_LEVELS:
            self.set_status("0 点图只有飓风危城 / 沙漠灰205 / 死亡隧道035 可以发布；胜利广场 / 死亡擂台请留在编辑中")
            return
        if not self.draft_exists():
            self.set_status("这张图还没有草稿：先点「开始编辑这张图」")
            return
        if not self._guard_game("发布到成品"):
            return
        if not self.ask_publish():
            return
        self.run_navdata(["pack", "promote", folder], "发布到成品")

    def do_restore(self):
        if not self._guard_game("从备份还原"):
            return
        if not messagebox.askyesno("从备份还原",
                                   "② 开发版会被 ① 备份版覆盖：\n成品里的改动和测试包都会丢掉。\n\n继续？",
                                   parent=self):
            return
        self.run_navdata(["restore"], "从备份还原")

    def do_verify(self):
        self.run_navdata(["verify"], "校验备份版")

    # ---- 测试包：取值 / 切换（UI 在「人机路点」① 选图与数据）----
    def ensure_pack_folders(self):
        r"""packs\ 下按地图建文件夹：序号_英文场景名中文名（如 01_TransportShip运输船）。

        老文件夹（没序号、纯英文、旧中文名之外的同名写法）按「去掉序号后同名」认出来，
        改名合并到新名字，里面的包跟着走；每张图最后一定有一个带序号的文件夹。
        """
        want = {}

        def accept(lv, fp=""):
            new = map_folder(lv, fp)
            want[folder_alias(new)] = new
            want[folder_alias(map_scene(lv, fp))] = new
            want[str(lv)] = new              # 更早的命名：直接叫 level1 / level9

        for lv, _lab, fp in self.maps:
            accept(lv, fp)
        for lv, _row in self.wp_scene.items():
            accept(lv)
        try:
            existing = [d for d in os.listdir(PACKS) if os.path.isdir(os.path.join(PACKS, d))]
        except OSError:
            existing = []
        for name in existing:
            new = want.get(folder_alias(name))
            if not new or new == name:
                continue
            oldp, newp = os.path.join(PACKS, name), os.path.join(PACKS, new)
            try:
                if not os.path.isdir(newp):
                    os.rename(oldp, newp)
                else:                          # 两边都在：把包挪过去，不覆盖同名
                    for sub in os.listdir(oldp):
                        src = os.path.join(oldp, sub)
                        dst = os.path.join(newp, sub)
                        if os.path.isdir(src) and not os.path.exists(dst):
                            shutil.move(src, dst)
                    try:
                        os.rmdir(oldp)
                    except OSError:
                        pass
            except OSError:
                pass
        for new in sorted(set(want.values())):
            try:
                os.makedirs(os.path.join(PACKS, new), exist_ok=True)
            except OSError:
                pass

    def folder_label(self, folder):
        r"""地图文件夹 → 界面上显示的中文名（兼容没序号 / 纯英文的旧文件夹）。"""
        key = folder_alias(folder)
        for lv, lab, fp in self.maps:
            if key in (folder_alias(map_folder(lv, fp)), folder_alias(map_scene(lv, fp))):
                return lab
        for lv, row in self.wp_scene.items():
            if key in (folder_alias(map_folder(lv)), folder_alias(map_scene(lv))):
                return str(row.get("name") or folder)
        return folder

    # ---- 单草稿模型：当前地图 -> 唯一草稿目录 ----------------------------
    def current_map(self):
        r"""下拉框当前地图 -> (level, 中文名, 指纹)；没选返回空三元组。"""
        disp = self.opt_map.get() if hasattr(self, "opt_map") else ""
        return self.map_disp.get(disp, ("", "", ""))

    def current_folder(self):
        r"""当前地图对应的 packs\ 一级目录名（01_TransportShip运输船）。"""
        lv, _lab, fp = self.current_map()
        return map_folder(lv, fp) if lv else ""

    def draft_dir(self):
        folder = self.current_folder()
        return pack_dir(folder) if folder else ""

    def draft_exists(self):
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if not folder:
            return False
        d = pack_dir(folder)
        if not d or not os.path.isdir(d):
            return False
        root = P.edit_root_of(d)
        if os.path.isfile(os.path.join(root, "manifest.json")):
            return True
        try:
            return any(_FINAL_FP_RE.match(fn) for fn in os.listdir(d))
        except OSError:
            return False

    def draft_manifest(self):
        return pack_manifest(self.current_folder()) if self.current_folder() else {}

    def draft_counts(self):
        r"""当前草稿的 (node add 数, edge add 数)；没有草稿就是 (0, 0)。"""
        folder = self.current_folder()
        if not folder or not self.draft_exists():
            return 0, 0
        fp = pack_target_fp(folder)
        p = pack_txt(folder, fp)
        if not p:
            return 0, 0
        summ = pack_summary(folder, fp)
        return summ.get("nadd", 0) + summ.get("ndel", 0), summ.get("eadd", 0) + summ.get("edel", 0)

    # ---- 本图编辑标记（守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点）--------------------
    # 2026-11-25 用户问「守卫区怎么删了还在」：这些标记根本不在草稿 txt 里 ——
    # 草稿只装路点/边/跳跃；标记由插件每次进图重放 markers\<图>\markers.txt。
    def marker_path(self):
        r"""当前地图的编辑标记文件：<图>\edit\output\markers.txt（旧布局退回 edit\ 或图根）。"""
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if not folder:
            return ""
        base = os.path.join(MARKERS, folder)
        ed = os.path.join(base, P.EDIT_SUB)
        return os.path.join(P.runtime_dir(ed) if os.path.isdir(ed) else base, "markers.txt")

    def marker_counts(self, path=""):
        r"""当前图标记条数 {area/nanopos/crouch/tag/spawn: n}；没文件全 0。

        path 可以指定别的文件（成品目录那份 final\markers.txt），不给就是 edit 的。
        """
        counts = {k: 0 for k, _lab in MARKER_LABELS}
        kinds = _read_marker_kinds(path or self.marker_path())
        counts["area"] = kinds.get("area", 0)
        counts["nanopos"] = kinds.get("nanopos", 0)
        counts["crouch"] = kinds.get("crouch", 0)
        counts["tag"] = kinds.get("tag", 0)
        counts["spawn"] = kinds.get("spawn", 0) + kinds.get("spawndel", 0)   # 删原生出生点也是一条改动
        return counts

    def final_markers_path(self):
        r"""成品目录里那份标记：<图>\final\markers.txt（插件成品档优先读它）。"""
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        return os.path.join(PACKS, folder, P.FINAL_SUB, "markers.txt") if folder else ""

    def marker_summary(self, counts=None, max_items=2):
        r"""「守卫区 9 · 守卫点 2」——只列非 0 的；类型多时收成「等 N 项」，别把按钮挤掉。"""
        c = counts if counts is not None else self.marker_counts()
        items = [(lab, c[k]) for k, lab in MARKER_LABELS if c.get(k)]
        bits = ["%s %d" % (lab, n) for lab, n in items[:max_items]]
        if len(items) > max_items:
            bits.append("等 %d 项" % len(items))
        return " · ".join(bits)

    def clear_markers(self, ask=True, include_final=True):
        r"""清空当前图的编辑标记：edit\markers.txt 挪到 archive\markers_trash\<图>__<时间>\。

        成品目录里那份 <图>\final\markers.txt 也一起挪：插件成品档优先读它
        （ed_markers.c 的 mk_set_path），只清 edit 的等于清了个寂寞。
        不真删（和删草稿一个思路），误清能从 archive 挪回来。
        ask=False 给「清理这张图」复用（那边已经确认过了，不再二次弹框）。
        返回 True = 真的挪走了；False = 没动。
        """
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        p = self.marker_path()
        fp = self.final_markers_path() if include_final else ""
        if not folder or not ((p and os.path.isfile(p)) or (fp and os.path.isfile(fp))):
            if ask:
                self.set_status("这张图没有编辑标记（守卫区 / 守卫点 / 蹲守点 / 标签）")
            return False
        # 计数优先用 edit 的；只有成品那份时读成品，别让弹窗显示「无」
        src = p if (p and os.path.isfile(p)) else fp
        kinds = _read_marker_kinds(src)
        summary = _marker_text(kinds)
        if ask and not self._guard_game("清空本图标记"):
            return False
        lines = ["「%s」的编辑标记整份清掉。" % (self.folder_label(folder) or folder),
                 "",
                 "现有：" + summary,
                 "文件：%s\\edit\\output\\markers.txt" % folder.replace("/", "\\")]
        if fp and os.path.isfile(fp):
            lines.append("成品目录里还有一份 final\\markers.txt（成品档读的是它），一并清。")
        lines += ["",
                  "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点 / 守卫区视野 / 逃跑点 / 红蓝箱",
                  "都存在 markers.txt 里，不在草稿里；所以删草稿不会带走它们。",
                  "标记按图存、不分档：清空后成品档和原版也一起没有。",
                  "文件先挪到 archive\\markers_trash\\，误清可以挪回来。",
                  "",
                  "游戏开着时，重进图或按 Ctrl+7 才按新文件重放。"]
        if ask and not self.confirm_danger("清空本图标记", lines, ok_text="清空标记"):
            return False
        dst_dir = os.path.join(P.ARCHIVE, "markers_trash",
                               "%s__%s" % (folder, time.strftime("%Y%m%d_%H%M%S")))
        try:
            os.makedirs(dst_dir, exist_ok=True)
            if p and os.path.isfile(p):
                shutil.move(p, os.path.join(dst_dir, "markers.txt"))
            if fp and os.path.isfile(fp):
                shutil.move(fp, os.path.join(dst_dir, "markers.final.txt"))
        except OSError as exc:
            self.set_status("清空标记失败：%s" % exc)
            return False
        self.refresh_draft_panel()
        self.set_status("已清空本图标记（%s）：文件在 archive\\markers_trash\\；重进图生效" % summary)
        return True

    # ---- 清理这张图：五类 -----------------------------------------------------
    # 2026-12-03：用户「删除本图草稿只删路点，维度太少」。弹窗里逐项列条数 + 一行说明，
    # 勾谁清谁；每类各进自己的回收站，清错一项不影响别的。
    def navmesh_path(self):
        r"""编辑中的可走面：<图>\edit\output\navmesh.bin（插件编辑中档和成品档都读这份）。"""
        d = self.draft_dir()
        return os.path.join(d, P.NAVMESH) if d else ""

    def native_navmesh_path(self):
        r"""原生冻结的可走面：<图>\native\navmesh.bin（删完可走面退回它）。"""
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        return os.path.join(PACKS, folder, P.NATIVE_SUB, P.NAVMESH) if folder else ""

    def clean_state(self):
        r"""当前图可清理项的现状：文件、条数、体积。弹窗和按钮都读这一个字典。

        新布局（2026-12-15）：
            <图>\edit\output\   路线 / 可走面 / 标记 / 补块 / nogen（运行时 = 发布源）
            <图>\edit\input\    走图采样 walk_graph（来源）
            <图>\edit\_backup\  edit\（*.bak）/ bake\ / walk_graph\（备份）
        老布局（运行时文件还在 edit 根下）照样认。用户自己复制的「edit - 副本」一类目录不扫、不动。
        """
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        st = {"folder": folder,
              "draft": {"files": [], "bytes": 0, "backups": 0, "node": 0, "edge": 0},
              "meta": {"files": [], "bytes": 0},
              "markers": {"path": "", "bytes": 0, "kinds": {}, "final": "", "final_bytes": 0},
              "navmesh": {"path": "", "bytes": 0, "native": "", "native_bytes": 0},
              "patch": {"path": "", "bytes": 0, "add": 0, "cut": 0,
                        "backups": [], "bak_bytes": 0,
                        "navcut": "", "navcut_bytes": 0},
              "misc": {"bake_path": "", "bake_paths": [], "bake_files": 0, "bake_bytes": 0,
                       "walk_path": "", "walk_paths": [], "walk_files": 0, "walk_bytes": 0,
                       "walk_txts": [], "marker_baks": [], "marker_bak_bytes": 0},
              "dirs": {}}
        if not folder:
            return st
        d = self.draft_dir()                  # 运行时目录（新布局 edit\output）
        if not d:
            return st
        root = P.edit_root_of(d)              # 草稿根（新布局 edit\，老布局同 d）
        bdir = os.path.join(root, P.BACKUP_SUB)
        b_edit = os.path.join(bdir, "edit")
        b_bake = os.path.join(bdir, "bake")
        b_walk = os.path.join(bdir, "walk_graph")
        idir = os.path.join(root, P.INPUT_SUB)
        st["dirs"] = {"output": d, "edit": root, "input": idir, "backup": bdir}

        if os.path.isdir(d):
            try:
                for fn in sorted(os.listdir(d)):
                    p = os.path.join(d, fn)
                    if not os.path.isfile(p):
                        continue
                    if _DRAFT_ANY_RE.match(fn):
                        st["draft"]["files"].append(p)
                        st["draft"]["bytes"] += os.path.getsize(p)
                        if ".txt." in fn:
                            st["draft"]["backups"] += 1
                    elif fn == "nogen.txt":
                        st["meta"]["files"].append(p)
                        st["meta"]["bytes"] += os.path.getsize(p)
            except OSError:
                pass
        # 备份目录 edit\：路线备份 / 补块备份 / 标记备份
        try:
            names_b = sorted(os.listdir(b_edit))
        except OSError:
            names_b = []
        for fn in names_b:
            p = os.path.join(b_edit, fn)
            if not os.path.isfile(p):
                continue
            if _DRAFT_ANY_RE.match(fn):
                st["draft"]["backups"] += 1
                st["draft"]["bytes"] += os.path.getsize(p)
            elif fn.startswith("navedit.txt.bak-"):
                st["patch"]["backups"].append(p)
                st["patch"]["bak_bytes"] += os.path.getsize(p)
            elif fn.startswith("markers.txt.bak-"):
                st["misc"]["marker_baks"].append(p)
                st["misc"]["marker_bak_bytes"] += os.path.getsize(p)
        # manifest.json 在草稿根（老布局在运行时目录 / 图根）
        for cand in (os.path.join(root, "manifest.json"), os.path.join(d, "manifest.json")):
            if os.path.isfile(cand) and cand not in st["meta"]["files"]:
                st["meta"]["files"].append(cand)
                st["meta"]["bytes"] += os.path.getsize(cand)
        # 补块 / 老挖洞：output\navedit.txt（老布局在 edit 根）
        st["patch"]["path"] = os.path.join(d, "navedit.txt")
        if os.path.isfile(st["patch"]["path"]):
            st["patch"]["bytes"] = os.path.getsize(st["patch"]["path"])
            st["patch"]["add"], st["patch"]["cut"] = _read_navedit_counts(st["patch"]["path"])
        for cand in (os.path.join(d, "navcut.txt"), os.path.join(root, "navcut.txt")):
            if os.path.isfile(cand):
                st["patch"]["navcut"] = cand
                st["patch"]["navcut_bytes"] = os.path.getsize(cand)
                break
        # 老布局里还在 edit 根下的补块备份 / 标记备份 / 走图文件
        try:
            names_r = sorted(os.listdir(root))
        except OSError:
            names_r = []
        for fn in names_r:
            p = os.path.join(root, fn)
            if not os.path.isfile(p):
                continue
            if fn.startswith("navedit.txt.bak-") and p not in st["patch"]["backups"]:
                st["patch"]["backups"].append(p)
                st["patch"]["bak_bytes"] += os.path.getsize(p)
            elif fn.startswith("markers.txt.bak-") and p not in st["misc"]["marker_baks"]:
                st["misc"]["marker_baks"].append(p)
                st["misc"]["marker_bak_bytes"] += os.path.getsize(p)
            elif fn.startswith("walk_graph_"):
                st["misc"]["walk_txts"].append(p)
                st["misc"]["walk_files"] += 1
                st["misc"]["walk_bytes"] += os.path.getsize(p)
        # 走图采样：新布局 input\walk_graph\ + input\walk_graph_*.txt；老布局在 edit 根
        for wd in (os.path.join(idir, "walk_graph"), os.path.join(root, "walk_graph"), b_walk):
            if os.path.isdir(wd):
                n, b = _path_tree_size(wd)
                if n:
                    st["misc"]["walk_paths"].append(wd)
                    if not st["misc"]["walk_path"]:
                        st["misc"]["walk_path"] = wd
                    st["misc"]["walk_files"] += n
                    st["misc"]["walk_bytes"] += b
        try:
            names_i = sorted(os.listdir(idir))
        except OSError:
            names_i = []
        for fn in names_i:
            p = os.path.join(idir, fn)
            if os.path.isfile(p) and fn.startswith("walk_graph_") and fn.endswith(".txt"):
                st["misc"]["walk_txts"].append(p)
                st["misc"]["walk_files"] += 1
                st["misc"]["walk_bytes"] += os.path.getsize(p)
        # bake（合并归档 + 试作面 + 报告）：新布局 _backup\bake\，老布局 edit\bake\
        for bd in (b_bake, os.path.join(root, "bake")):
            if os.path.isdir(bd):
                n, b = _path_tree_size(bd)
                if n:
                    st["misc"]["bake_paths"].append(bd)
                    if not st["misc"]["bake_path"]:
                        st["misc"]["bake_path"] = bd
                    st["misc"]["bake_files"] += n
                    st["misc"]["bake_bytes"] += b
        st["draft"]["node"], st["draft"]["edge"] = self.draft_counts()

        p = self.marker_path()
        st["markers"]["path"] = p
        if p and os.path.isfile(p):
            st["markers"]["bytes"] = os.path.getsize(p)
            st["markers"]["kinds"] = _read_marker_kinds(p)
        fp = self.final_markers_path()
        st["markers"]["final"] = fp
        if fp and os.path.isfile(fp):
            st["markers"]["final_bytes"] = os.path.getsize(fp)
            if not st["markers"]["kinds"]:
                st["markers"]["kinds"] = _read_marker_kinds(fp)

        nm = self.navmesh_path()
        st["navmesh"]["path"] = nm
        if nm and os.path.isfile(nm):
            st["navmesh"]["bytes"] = os.path.getsize(nm)
        nat = self.native_navmesh_path()
        st["navmesh"]["native"] = nat
        if nat and os.path.isfile(nat):
            st["navmesh"]["native_bytes"] = os.path.getsize(nat)

        return st

    @staticmethod
    def clean_has_any(st):
        r"""这张图有没有可清的：任一档非空就返回 True。"""
        return bool(st["draft"]["files"] or st["meta"]["files"]
                    or st["markers"]["kinds"] or st["markers"]["final_bytes"]
                    or st["navmesh"]["bytes"]
                    or st["patch"]["add"] or st["patch"]["cut"]
                    or st["patch"]["navcut_bytes"]
                    or st["misc"]["bake_bytes"] or st["misc"]["walk_bytes"]
                    or st["misc"]["marker_bak_bytes"])

    def clean_navmesh(self):
        r"""删可走面：面图 + 补块 + 老挖洞 + 补块备份一起归档，再把 native 那份复制回来。

        2026-12-13：补块也归这一档。只清 navmesh.bin 不够 —— 插件进图会把
        edit\navedit.txt 重新合进去，等于没清。空白图没有 navmesh.bin、只有补块时也能清。
        返回 (True, 说明) / (False, 原因)。
        """
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        p = self.navmesh_path()
        pt = self.clean_state()["patch"]
        have_bin = bool(p and os.path.isfile(p))
        have_patch = bool(pt["add"] or pt["cut"] or pt["navcut_bytes"])
        if not folder or not (have_bin or have_patch):
            return False, "这张图没有面图，也没有补块"
        dst_dir = os.path.join(P.ARCHIVE, "navmesh_trash",
                               "%s__%s" % (folder, time.strftime("%Y%m%d_%H%M%S")))
        moved = []
        try:
            os.makedirs(dst_dir, exist_ok=True)
            if have_bin:
                shutil.move(p, os.path.join(dst_dir, P.NAVMESH))
                moved.append("navmesh.bin")
            for src in ([pt["path"]] if pt["bytes"] else []) + \
                       ([pt["navcut"]] if pt["navcut_bytes"] else []) + \
                       list(pt["backups"]):
                try:
                    shutil.move(src, os.path.join(dst_dir, os.path.basename(src)))
                    moved.append(os.path.basename(src))
                except OSError:
                    pass
        except OSError as exc:
            return False, "可走面挪不走：%s" % exc
        msg = ("已归档 " + "、".join(moved)) if moved else "没有可归档的文件"
        if have_bin:
            nat = self.native_navmesh_path()
            if nat and os.path.isfile(nat):
                try:
                    os.makedirs(os.path.dirname(p), exist_ok=True)
                    shutil.copy2(nat, p)
                    return True, msg + "；退回 native\\navmesh.bin"
                except OSError as exc:
                    return True, msg + "；原生面图没复制回来：%s" % exc
            return True, msg + "；这张图原生没有面图，现在只剩点图寻路"
        return True, msg + "；图里不再有补块，进图不会套用"

    # ---- 定稿：补块并进 bin，navedit 进回收站 ------------------------------
    def finalize_navmesh(self, ask=True):
        r"""定稿：把 output\navedit.txt 的补块焊进 output\navmesh.bin，再把 navedit 挪进回收站。

        离线做，规则和插件 nr_merge_all / nr_tsplit 一致（app/core/navmesh_merge.py）。
        合并前先备份旧 bin；合并失败什么都不动。返回 (True, 说明) / (False, 原因)。
        """
        if not hasattr(self, "opt_map"):
            return False, "没有选图"
        folder = self.current_folder()
        d = self.draft_dir()
        if not folder or not d:
            return False, "没有选图"
        p = self.navmesh_path()
        nv = os.path.join(d, "navedit.txt")
        if not os.path.isfile(nv):
            return False, "这张图没有 navedit.txt（补块已经合并过，或者还没画过补块）"
        try:
            from core import navmesh_merge as NM
        except ImportError as exc:
            return False, "合并模块加载失败：%s" % exc
        where = self.folder_label(folder) if hasattr(self, "folder_label") else folder
        if ask:
            if not self._guard_game("合并补块并归档"):
                return False, ""
            st = self.clean_state()["patch"]
            lines = ["「%s」定稿：把 output\\navedit.txt 的 %d 块补块焊进 navmesh.bin。" % (
                        where, st["add"]), ""]
            lines += ["· 合并前把旧 bin 备份到 edit\\_backup\\bake\\navmesh.bak-final-<时间>.bin",
                      "· 合并后 navedit.txt 挪进 archive\\navmesh_trash\\，output\\ 里不再有补块",
                      "· 游戏里要重进图；分发只带 bin"]
            if not self.confirm_danger("合并补块并归档", lines, ok_text="合并并归档"):
                return False, ""
        try:
            v, t, stats = NM.merge_files(p, nv)
        except Exception as exc:            # noqa: BLE001
            return False, "合并失败：%s" % exc
        if p and os.path.isfile(p):
            bdir = os.path.join(P.edit_root_of(os.path.dirname(p)), P.BACKUP_SUB, "bake")
            try:
                os.makedirs(bdir, exist_ok=True)
                shutil.copy2(p, os.path.join(
                    bdir, "navmesh.bak-final-%s.bin" % time.strftime("%Y%m%d-%H%M%S")))
                olds = sorted(fn for fn in os.listdir(bdir) if fn.startswith("navmesh.bak-final-"))
                for fn in olds[:-5]:
                    try:
                        os.remove(os.path.join(bdir, fn))
                    except OSError:
                        pass
            except OSError:
                pass
        meta = {"source": "console-finalize", "add": stats["rects"],
                "verts": len(v), "tris": len(t),
                "at": time.strftime("%Y-%m-%d %H:%M:%S")}
        try:
            if not p:
                return False, "认不出 edit 目录"
            os.makedirs(os.path.dirname(p), exist_ok=True)
            NM.write_ucfn(p, v, t, meta)
        except (OSError, ValueError) as exc:
            return False, "写 bin 失败：%s" % exc
        dst_dir = os.path.join(P.ARCHIVE, "navmesh_trash",
                               "%s__%s" % (folder, time.strftime("%Y%m%d_%H%M%S")))
        try:
            os.makedirs(dst_dir, exist_ok=True)
            shutil.move(nv, os.path.join(dst_dir, "navedit.txt"))
        except OSError as exc:
            return True, ("已合并 %d 块（%d 顶点 / %d 三角），但 navedit.txt 没挪走：%s"
                          % (stats["rects"], len(v), len(t), exc))
        return True, ("已合并 %d 块：%d 顶点 / %d 三角，跳过 %d 格（已被面盖住）；"
                      "navedit.txt 已归档，output\\ 里只剩 bin"
                      % (stats["rects"], len(v), len(t), stats["skipped"]))

    def finalize_navmesh_btn(self):
        r"""单项：合并补块并归档（定稿）。"""
        ok, msg = self.finalize_navmesh(ask=True)
        if not msg:
            return
        self.refresh_draft_panel()
        self.set_status(("定稿完成：%s" if ok else "定稿没做：%s") % msg)

    # ---- 单项清理：卡片上五个按钮，各清一类 --------------------------------
    def clean_draft(self):
        r"""单项：清路点草稿（连草稿元数据、历史备份），等于弹窗里勾「路点草稿」。"""
        if not hasattr(self, "opt_map"):
            return
        folder = self.current_folder()
        lv, lab, _fp = self.current_map()
        where = lab or lv or folder
        if not folder or not self.draft_exists():
            self.set_status("「%s」还没有草稿，没有可清的" % where)
            return
        if not self._guard_game("清理路点草稿"):
            return
        st = self.clean_state()
        d = st["draft"]
        lines = ["「%s」的路点草稿整份清掉。" % where,
                 "",
                 "现有：%d 点 / %d 边（%d 个文件，含 %d 份录制 / 调参备份）" % (
                     d["node"], d["edge"], len(d["files"]) + len(st["meta"]["files"]),
                     d["backups"]),
                 "目录：%s\\edit\\" % folder.replace("/", "\\"),
                 "",
                 "搬走的是点 / 边 / 跳链的改动（<指纹>.txt）和草稿元数据（manifest.json / nogen.txt / _建法-*.txt）；",
                 "删完这张图回到「还没有草稿」，重画点「开始编辑这张图」。",
                 "文件进 archive\\pack_trash\\，误删能挪回；",
                 "点图 map.json / 可走面 / 本图标记 / 成品 final\\ 都不动。"]
        if not self.confirm_danger("清理路点草稿", lines, ok_text="清理草稿"):
            return
        self._clean_done = ""
        self.run_navdata(["pack", "rm", folder], "清理路点草稿")

    def clean_meta(self):
        r"""单项：只搬 manifest.json + nogen.txt，路线文件 <指纹>.txt 留着。

        单独删元数据会留下「没有身份、也没有空图标记」的草稿；确认框里把后果写全，
        常规做法仍是连路点草稿一起清（clean_draft）。
        """
        if not hasattr(self, "opt_map"):
            return
        folder = self.current_folder()
        lv, lab, _fp = self.current_map()
        where = lab or lv or folder
        st = self.clean_state()
        files = st["meta"]["files"]
        if not folder or not files:
            self.set_status("「%s」没有草稿元数据（manifest.json / nogen.txt）" % where)
            return
        if not self._guard_game("清理草稿元数据"):
            return
        lines = ["「%s」的草稿元数据清掉，路线文件不动。" % where,
                 "",
                 "要搬：manifest.json（建法 / 指纹 / 创建时间）、nogen.txt（空图标记）",
                 "不搬：_建法-*.txt（文件名就是建法，跟草稿一起留；草稿删了才会走）",
                 "不搬：<指纹>.txt —— 点 / 边 / 跳链的改动全部保留",
                 "",
                 "清完这张图仍算「有草稿」，建法改看草稿头那一行（没有就显示「增量」）；",
                 "nogen.txt 没了，空图标记不完整；插件已不自动铺点，不影响路线。",
                 "常规做法是连路点草稿一起清（「清理路点草稿」），只删元数据是给排查用的。",
                 "文件进 archive\\pack_trash\\，误删能挪回。"]
        if not self.confirm_danger("清理草稿元数据", lines, ok_text="清理元数据"):
            return
        dst_dir = os.path.join(P.ARCHIVE, "pack_trash",
                               "%s__%s" % (folder, time.strftime("%Y%m%d_%H%M%S")))
        try:
            os.makedirs(dst_dir, exist_ok=True)
            for p in files:
                shutil.move(p, os.path.join(dst_dir, os.path.basename(p)))
        except OSError as exc:
            self.set_status("清理元数据失败：%s" % exc)
            return
        self.refresh_draft_panel()
        self.set_status("已清草稿元数据（%d 个文件）：%s\\edit\\；路线文件还在，清点用「清理路点草稿」" % (
            len(files), folder.replace("/", "\\")))

    def clean_navmesh_btn(self):
        r"""单项：清可走面（面图 + 补块 + 备份）并退回原生，等于弹窗里勾「可走面」。"""
        if not hasattr(self, "opt_map"):
            return
        folder = self.current_folder()
        lv, lab, _fp = self.current_map()
        where = lab or lv or folder
        st = self.clean_state()
        nm, pt = st["navmesh"], st["patch"]
        if not folder or not (nm["bytes"] or pt["add"] or pt["cut"] or pt["navcut_bytes"]):
            self.set_status("「%s」没有可走面，也没有补块" % where)
            return
        if not self._guard_game("清理可走面"):
            return
        nat = self.native_navmesh_path()
        has_nat = bool(nat and os.path.isfile(nat))
        lines = ["「%s」编辑中的可走面归档。" % where, ""]
        if nm["bytes"]:
            lines.append("面图：%s\\edit\\output\\navmesh.bin（%s）" % (
                folder.replace("/", "\\"), _size_text(nm["bytes"])))
        if pt["add"]:
            lines.append("补块：output\\navedit.txt（%d 块，%s）" % (
                pt["add"], _size_text(pt["bytes"])))
        if pt["cut"]:
            lines.append("旧格式：navedit.txt 里还有 %d 行 cut（2026-12-14 起已废弃，先跑迁移脚本）" % pt["cut"])
        if pt["backups"]:
            lines.append("补块备份：navedit.txt.bak-* 共 %d 份（%s），一起归档" % (
                len(pt["backups"]), _size_text(pt["bak_bytes"])))
        if pt["navcut_bytes"]:
            lines.append("旧文件：edit\\navcut.txt（%s），插件已经不读，一起归档" % _size_text(pt["navcut_bytes"]))
        lines.append("")
        if nm["bytes"] and has_nat:
            lines.append("归档后把 native\\navmesh.bin（%s）复制回来，这张图退回原生面图。" %
                         _size_text(nm["native_bytes"]))
        elif nm["bytes"]:
            lines.append("这张图原生没有面图，归档后只剩点图寻路（人机按你画的路点走）。")
        elif pt["add"] or pt["cut"]:
            lines.append("这张图本来就没有 navmesh.bin（空白图靠补块铺面），"
                         "清掉补块就回到没有可走面的状态。")
        else:
            lines.append("这张图没有面图，只剩老挖洞文件；归档后回到没有可走面的状态。")
        lines += ["编辑中档和成品档都读 output\\ 这一份，两档同时生效。",
                  "误删能从 archive\\navmesh_trash\\ 挪回。"]
        if not self.confirm_danger("清理可走面", lines, ok_text="清理可走面"):
            return
        ok, msg = self.clean_navmesh()
        self.refresh_draft_panel()
        self.set_status(("已清可走面：%s" if ok else "可走面没清掉：%s") % msg)

    def clean_misc(self, ask=True):
        r"""清「其他编辑残留」：合并归档 / 走图采样 / 标记备份。

        2026-12-13：这些不属于草稿，也不属于可走面，但都躺在 edit\ 里越攒越大。
        全部挪进 archive\misc_trash\<图>__<时间>\，不真删；草稿 / 面图 / 补块 / 标记原件不动。
        用户自己复制的「edit - 副本」一类目录不在此列，永远不扫、不动。
        ask=False 给「清理这张图」复用（那边已经确认过）。返回 (True, 说明) / (False, 原因)。
        """
        if not hasattr(self, "opt_map"):
            return False, "没有选图"
        folder = self.current_folder()
        if not folder:
            return False, "没有选图"
        mc = self.clean_state()["misc"]
        has = bool(mc["bake_bytes"] or mc["walk_bytes"] or mc["marker_bak_bytes"])
        if not has:
            return False, "这张图没有其他编辑残留"
        where = self.folder_label(folder) if hasattr(self, "folder_label") else folder
        if ask:
            if not self._guard_game("清理其他残留"):
                return False, ""
            lines = ["「%s」的编辑残留清掉，草稿 / 可走面 / 补块 / 标记原件都不动。" % where, ""]
            if mc["bake_bytes"]:
                lines.append("合并归档 bake\\：%d 个文件（%s）" % (
                    mc["bake_files"], _size_text(mc["bake_bytes"])))
            if mc["walk_bytes"]:
                lines.append("走图采样：walk_graph\\ 和 walk_graph_*.txt，%d 个文件（%s）" % (
                    mc["walk_files"], _size_text(mc["walk_bytes"])))
            if mc["marker_bak_bytes"]:
                lines.append("标记备份 markers.txt.bak-*：%d 份（%s）" % (
                    len(mc["marker_baks"]), _size_text(mc["marker_bak_bytes"])))
            lines += ["", "都先挪到 archive\\misc_trash\\，误清能挪回来。"]
            if not self.confirm_danger("清理其他残留", lines, ok_text="清理残留"):
                return False, ""
        dst_dir = os.path.join(P.ARCHIVE, "misc_trash",
                               "%s__%s" % (folder, time.strftime("%Y%m%d_%H%M%S")))
        items = []
        for bp in (mc.get("bake_paths") or ([mc["bake_path"]] if mc["bake_path"] else [])):
            items.append((bp, "bake"))
        for wp in (mc.get("walk_paths") or ([mc["walk_path"]] if mc["walk_path"] else [])):
            items.append((wp, "walk_graph"))
        items += [(p, os.path.basename(p)) for p in mc["walk_txts"]]
        items += [(p, os.path.basename(p)) for p in mc["marker_baks"]]
        moved = 0
        try:
            os.makedirs(dst_dir, exist_ok=True)
            for src, name in items:
                if not os.path.exists(src):
                    continue
                target = os.path.join(dst_dir, name)
                if os.path.exists(target):
                    base, ext = os.path.splitext(name)
                    target = os.path.join(dst_dir, "%s__%d%s" % (base, moved, ext))
                shutil.move(src, target)
                moved += 1
        except OSError as exc:
            return False, "挪不走：%s" % exc
        return True, "已归档 %d 项（%s）" % (moved, where)

    def clean_misc_btn(self):
        r"""单项：清其他编辑残留（bake\ / 走图采样 / 标记备份 / 旧副本）。"""
        ok, msg = self.clean_misc(ask=True)
        if not msg:
            return
        if ok:
            self.refresh_draft_panel()
        self.set_status(("已清其他残留：%s" if ok else "其他残留没清掉：%s") % msg)

    def clean_map(self):
        r"""「清理这张图…」总入口：弹窗里按五类勾选，一次清掉。"""
        if not hasattr(self, "opt_map"):
            return
        folder = self.current_folder()
        lv, lab, _fp = self.current_map()
        where = lab or lv or folder
        if not folder:
            self.set_status("先在「编辑中」页选一张图")
            return
        st = self.clean_state()
        if not self.clean_has_any(st):
            self.set_status("「%s」没有可清理的编辑数据（草稿 / 标记 / 可走面都是空的）" % where)
            return
        if not self._guard_game("清理这张图"):
            return
        picks = self.ask_clean_map(where, st)
        if not picks:
            return
        self.do_clean_map(picks, st)

    def ask_clean_map(self, where, st):
        r"""清理弹窗：四行勾选，每行标题 + 条数，下一行写清里面是什么。返回选中集合。"""
        top = ctk.CTkToplevel(self)
        top.title("清理这张图")
        top.resizable(False, False)
        top.transient(self)
        if bool(self.topmost_var.get()):
            top.attributes("-topmost", True)
        try:
            top.grab_set()
        except tk.TclError:
            top.after(150, lambda: top.winfo_exists() and top.grab_set())
        top.bind("<Escape>", lambda _e: top.destroy())

        out = {"picks": set()}
        vars = {}
        boxes = {}

        head = ctk.CTkFrame(top, fg_color="transparent")
        head.pack(fill="x", padx=16, pady=(14, 0))
        ctk.CTkLabel(head, text="清理「%s」的编辑数据" % where,
                     font=("Microsoft YaHei UI", 15, "bold"), anchor="w").pack(side="left")
        ctk.CTkLabel(top,
                     text="只动这张图。勾中的文件先挪进 archive\\<类>_trash\\<图>__<时间>\\，误清能挪回来；"
                          "成品 final\\ 不动，要撤发布去「成品」页。",
                     font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
                     wraplength=520).pack(fill="x", padx=16, pady=(4, 6))

        body = ctk.CTkFrame(top, fg_color="transparent")
        body.pack(fill="x", padx=14)

        def add_row(key, title, count, desc, enabled=True, checked=False):
            row = ctk.CTkFrame(body, corner_radius=7, fg_color="#262626",
                               border_width=1, border_color="#383838")
            row.pack(fill="x", pady=3)
            hrow = ctk.CTkFrame(row, fg_color="transparent")
            hrow.pack(fill="x", padx=10, pady=(6, 0))
            var = tk.BooleanVar(value=bool(checked))
            cb = ctk.CTkCheckBox(hrow, text=title, variable=var,
                                 font=("Microsoft YaHei UI", 12, "bold"),
                                 checkbox_width=18, checkbox_height=18,
                                 fg_color="#8a1c1c", hover_color="#a32424",
                                 state="normal" if enabled else "disabled")
            cb.pack(side="left")
            ctk.CTkLabel(hrow, text=count, font=FONT_S, text_color="#8a8f96",
                         anchor="e").pack(side="right")
            ctk.CTkLabel(row, text=desc, font=FONT_S, text_color="#8a8f96",
                         anchor="w", justify="left", wraplength=490).pack(
                fill="x", padx=(40, 12), pady=(0, 6))
            vars[key] = var
            boxes[key] = cb

        d, m = st["draft"], st["meta"]
        mk, nm, pt = st["markers"], st["navmesh"], st["patch"]
        mc = st["misc"]

        add_row(
            "draft", "路点草稿",
            ("%d 点 / %d 边 · %d 个文件 · %s" % (d["node"], d["edge"], len(d["files"]),
                                                _size_text(d["bytes"])))
            if d["files"] else "这张图还没有草稿",
            "路点、边、跳链的增删改动（edit\\<指纹>.txt）"
            + ("，连 %d 份录制 / 调参备份一起" % d["backups"] if d["backups"] else "")
            + "。删完这张图回到「还没有草稿」，重画点「开始编辑这张图」。",
            enabled=bool(d["files"]), checked=bool(d["files"]))

        add_row(
            "meta", "草稿元数据（随路点草稿）",
            "manifest.json / nogen.txt · %d 个文件 · %s" % (len(m["files"]), _size_text(m["bytes"]))
            if m["files"] else "无",
            "manifest.json 记建法（空白地图 / 原版+新增）、指纹、创建时间；nogen.txt 是空图标记（兼容旧数据）。"
            "它是草稿的身份证，不能单独删（留下来只会是一份没有身份的草稿），勾路点草稿就自动带上。",
            enabled=False, checked=bool(m["files"]) and bool(d["files"]))

        mk_count = _marker_text(mk["kinds"])
        if mk["final_bytes"]:
            mk_count += " · 另成品目录一份"
        add_row(
            "markers", "本图标记", mk_count,
            "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点，外加守卫区视野、逃跑点、红蓝箱"
            "（markers.txt 里一起存）。挪走 edit\\markers.txt；成品目录里的 final\\markers.txt "
            "也一起，成品档读的是它。",
            enabled=bool(mk["kinds"] or mk["final_bytes"]), checked=bool(mk["kinds"] or mk["final_bytes"]))

        nm_parts = []
        if nm["bytes"]:
            nm_parts.append("navmesh.bin · " + _size_text(nm["bytes"]))
        if pt["add"]:
            nm_parts.append("补块 %d 块" % pt["add"])
        if pt["backups"]:
            nm_parts.append("备份 %d 份" % len(pt["backups"]))
        if pt["navcut_bytes"]:
            nm_parts.append("旧 navcut.txt")
        nm_count = " · ".join(nm_parts) or "无"
        if nm["bytes"] and nm["native_bytes"]:
            nm_count += " · 原生有备份可退回"
        add_row(
            "navmesh", "可走面", nm_count,
            "原生面图，或自己手画补块（edit\\navedit.txt）合进来的面图（NavMesh）。"
            "清掉先归档，再把 native\\navmesh.bin 复制回来退回原生；补块、补块备份、"
            "旧 navcut.txt 一起走（只清 navmesh.bin 的话，进图补块又会合回去）。"
            "原生没有面图的图（运输船 / 生化酒店）清完只剩点图寻路。",
            enabled=bool(nm["bytes"] or pt["add"] or pt["navcut_bytes"]),
            checked=False)

        mc_parts = []
        if mc["bake_bytes"]:
            mc_parts.append("合并归档 %s" % _size_text(mc["bake_bytes"]))
        if mc["walk_bytes"]:
            mc_parts.append("走图采样 %s" % _size_text(mc["walk_bytes"]))
        if mc["marker_bak_bytes"]:
            mc_parts.append("标记备份 %d 份" % len(mc["marker_baks"]))
        add_row(
            "misc", "其他编辑残留", " · ".join(mc_parts) or "无",
            "合并补块时写的 bake\\ 归档、走图采样（walk_graph\\ 和 walk_graph_*.txt）、"
            "标记备份（markers.txt.bak-*）。"
            "草稿 / 可走面 / 补块 / 标记原件都不动，挪进 archive\\misc_trash\\。",
            enabled=bool(mc_parts), checked=False)

        def link(*_a):
            # 元数据永远跟着路点草稿：勾上一起删，取消一起留
            vars["meta"].set(bool(vars["draft"].get()))
            boxes["meta"].configure(state="disabled")

        vars["draft"].trace_add("write", link)
        link()

        bar = ctk.CTkFrame(top, fg_color="transparent")
        bar.pack(fill="x", padx=16, pady=(10, 14))

        def ok():
            out["picks"] = {k for k, v in vars.items() if v.get()}
            top.destroy()

        ctk.CTkButton(bar, text="清理选中项", width=112, height=32, font=FONT,
                      fg_color="#8a1c1c", hover_color="#a32424",
                      command=ok).pack(side="right")
        ctk.CTkButton(bar, text="取消", width=90, height=32, font=FONT,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=top.destroy).pack(side="right", padx=(0, 8))
        top.update_idletasks()
        try:
            x = self.winfo_rootx() + (self.winfo_width() - top.winfo_width()) // 2
            y = self.winfo_rooty() + (self.winfo_height() - top.winfo_height()) // 3
            top.geometry("+%d+%d" % (max(x, 0), max(y, 0)))
        except tk.TclError:
            pass
        self.wait_window(top)
        return out["picks"]

    def do_clean_map(self, picks, st):
        r"""按勾选逐个清：本地几项先搬，草稿最后交给 navdata.py pack rm（输出贴到日志区）。"""
        folder = self.current_folder()
        done, notes = [], []
        if "markers" in picks:
            if self.clear_markers(ask=False):
                done.append("本图标记")
            else:
                notes.append("本图标记没清掉（文件被占用？）")
        if "navmesh" in picks:
            ok, msg = self.clean_navmesh()
            (done if ok else notes).append("可走面：%s" % msg)
        if "misc" in picks:
            ok, msg = self.clean_misc(ask=False)
            (done if ok else notes).append("其他残留：%s" % msg)
        head = "已清理：" + ("、".join(done) if done else "（没有本地项）")
        if notes:
            head += "；没清掉：" + "；".join(notes)
        if picks & {"draft", "meta"}:
            self._clean_done = head
            self.set_status(head + "；草稿交给 navdata 删 …")
            self.run_navdata(["pack", "rm", folder], "清理这张图")
            return
        self.refresh_draft_panel()
        self.set_status(head + "；重进图生效")
        self.refresh_launch_strip()

    def resolve_pack_id(self, pid):
        r"""老配置里存的是平铺包名：按尾名找回分类后的 id（地图文件夹/包名）。"""
        pid = str(pid or "").replace("\\", "/").strip("/")
        if not pid:
            return ""
        if os.path.isdir(pack_dir(pid)):
            return pid
        tail = pid.split("/")[-1]
        for x in load_packs():
            if x.split("/")[-1] == tail:
                return x
        return ""

    def disp_of(self, pid):
        for disp, x in getattr(self, "pack_disp", {}).items():
            if x == pid:
                return disp
        return ""

    def _pack_values(self):
        r"""下拉框：按地图分组排列，显示成「运输船 · blank_b」。"""
        ids = load_packs()
        self.pack_disp = {}
        order = {lv: i for i, (lv, _l, _f) in enumerate(self.maps)}

        def sort_key(pid):
            lv = str(pack_manifest(pid).get("level") or "")
            return (order.get(lv, 99), pid)

        vals = []
        for pid in sorted(ids, key=sort_key):
            folder, _sep, name = pid.rpartition("/")
            lab = self.folder_label(folder) if folder else "未分类"
            disp = "%s · %s" % (lab, name)
            while disp in self.pack_disp:      # 同名包极少见，重了就加空格区分
                disp += " "
            self.pack_disp[disp] = pid
            vals.append(disp)
        return vals or ["（还没有测试包）"]

    def pack_dict(self):
        """当前选择 → 写回 ucf_mod.json 的 pack 段（只给控制台自己用，插件不读它）。"""
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if lv and not fp:
            # 纯面图（胜利广场 / 死亡擂台）：场景里没有 PointGraph，插件进图会现场补一张
            # （0 节点），再按 grow 套草稿。有草稿才带 UCF_PACK；指纹是运行期的 n0-…。
            name = folder if (folder and self.draft_exists()) else ""
            return {"on": bool(self.pack_on.get()) if hasattr(self, "pack_on") else False,
                    "name": name, "map": lv, "label": lab,
                    "fp": runtime_fp(lv, fp) if name else "",
                    "face": True, "only_map": True}
        name = folder if (folder and self.draft_exists()) else ""
        return {
            "on": bool(self.pack_on.get()) if hasattr(self, "pack_on") else False,
            "name": name,
            "map": lv, "label": lab, "fp": fp,
            "only_map": True,
        }

    def pack_manifest_map(self, pid):
        """包对应的地图（manifest.json 的 level）；没有 manifest 就按文件夹名反查。"""
        lv = str(pack_manifest(pid).get("level") or "")
        if lv:
            return lv
        folder = folder_alias(str(pid).replace("\\", "/").split("/")[0])
        for lvl, _lab, fp in self.maps:
            if folder in (folder_alias(map_folder(lvl, fp)), folder_alias(map_scene(lvl, fp))):
                return lvl
        return ""

    def on_pack_change(self, persist=True):
        r"""地图 / 启动档变了：只刷新状态，不再有“选哪个包”这一步。"""
        on = self.seg_mode.get().startswith("编辑中") if hasattr(self, "seg_mode") else False
        if hasattr(self, "pack_on"):
            self.pack_on.set(on)
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        self._last_pack = folder
        self.pack_name = folder if (on and self.draft_exists()) else ""
        try:
            if hasattr(self, "opt_map"):
                self.opt_map.configure(state="normal")
        except Exception:                 # noqa: BLE001
            pass
        if persist:
            self.persist("编辑状态")
        self.refresh_launch_strip()
        self.refresh_wp_status()
        if hasattr(self, "lbl_final"):
            self.refresh_final_combo()
        self.update_mode_hint()
        self.refresh_compare()
        if hasattr(self, "rec_pre"):
            self.refresh_rec_ready()
        self.refresh_pick_strip()

    def start_or_open_draft(self):
        r"""有草稿就打开目录；没有就弹「开始编辑这张图」。"""
        if self.draft_exists():
            self.open_packs_dir()
        else:
            self.create_pack()

    def open_packs_dir(self):
        try:
            d = self.draft_dir() if self.draft_exists() else PACKS
            os.makedirs(d, exist_ok=True)
            os.startfile(d)          # noqa: SLF001  Windows 资源管理器
        except OSError as exc:
            self.set_status("打不开草稿目录：%s" % exc)

    # ---- 控制台 → 运行中插件：载入 / 重读 / 保存 / 回正式版 ----
    def selected_pack(self):
        r"""当前地图的草稿目录名（01_TransportShip运输船）；没有草稿返回空串。"""
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        return folder if (folder and self.draft_exists()) else ""

    def selected_fp(self):
        disp = self.opt_map.get() if hasattr(self, "opt_map") else ""
        return self.map_disp.get(disp, ("", "", ""))[2]

    def send_pack_cmd(self, cmd):
        r"""把「载入 / 重新应用 / 保存」写进 ucf_navcmd.txt，插件 0.5 s 内执行。"""
        name = self.selected_pack()
        if not name:
            self.set_status("先选一个测试包（或点「新建测试包」）")
            return
        if not pack_id_ok(name):
            self.set_status("包名只能用英文字母、数字、下划线（_）和短横线（-）：%s" % name)
            return
        fp = pack_target_fp(name) or self.selected_fp()
        try:
            seq = write_nav_cmd(cmd, name, fp)
        except OSError as exc:
            self.set_status("写不进 ucf_navcmd.txt：%s" % exc)
            return
        self.persist("测试包")
        running = game_running()
        act = {"apply": "载入", "reload": "重新应用", "save": "保存"}.get(cmd, cmd)
        short = self.folder_label(name) if hasattr(self, "folder_label") else name
        if running:
            self.set_status("已发送 #%d：%s %s；游戏日志看 navcmd / naved" % (seq, act, short))
        else:
            self.set_status("游戏没开：已选中 %s，点「开始游戏」生效" % short)

    def delete_draft(self):
        r"""老入口：截图脚本 / 旧自检还在按这个名字调。

        2026-12-03 起统一走「清理这张图…」：弹窗里按路点草稿 / 草稿元数据 / 本图标记 /
        可走面勾选，单维度删除不再有第二个实现。
        """
        self.clean_map()

    def default_pack_name(self, lv, fp):
        r"""测试包默认名：地图英文场景名 + 当前日期时间，如 TransportShip_20261119_213512。

        插件是 C + ANSI 路径，包里不能有中文，所以用场景名（《原版地图数据标准》§2.1 里那一列）；
        中文名照旧写进 manifest 的 label，界面上显示的仍是中文。
        """
        base = map_scene(lv, fp)
        stamp = time.strftime("%Y%m%d_%H%M%S")
        return "%s_%s" % (base[:48 - len(stamp) - 1], stamp)

    def ask_pack_name(self, lab, lv, fp):
        r"""新建空白包的名字弹窗；点「创建」返回包名，取消返回空串。"""
        default = self.default_pack_name(lv, fp)
        top = ctk.CTkToplevel(self)
        top.title("新建测试包")
        top.resizable(False, False)
        top.transient(self)
        if bool(self.topmost_var.get()):
            top.attributes("-topmost", True)   # 控制台置顶时别把弹窗藏到后面

        def grab():
            try:
                if top.winfo_exists():
                    top.grab_set()
            except tk.TclError:
                pass

        try:
            top.grab_set()
        except tk.TclError:
            top.after(150, grab)
        top.bind("<Escape>", lambda _e: top.destroy())

        out = {"name": "", "grow": True, "keep": False}

        ctk.CTkLabel(top, text="新建测试包", font=("Microsoft YaHei UI", 17, "bold"),
                     anchor="w").pack(fill="x", padx=18, pady=(16, 0))
        ctk.CTkLabel(
            top,
            text="两种建法：空白地图（grow）= 原生路点全禁用、从 0 画；"
                 "原版基础 + 新增（keep）= 原版路线照常走，可删点 / 移点 / 加点。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=460).pack(fill="x", padx=18, pady=(4, 10))

        # 两种建法：grow（空白地图） / keep（原版基础 + 新增）
        mode = {"keep": False}
        ctk.CTkLabel(top, text="新建方式", font=FONT_S, text_color="#9aa0a6",
                     anchor="w").pack(fill="x", padx=20, pady=(2, 4))
        seg = ctk.CTkSegmentedButton(
            top, values=["空白地图（新建节点 · grow）", "原版基础 + 新增（keep）"],
            font=FONT_S, height=32)
        seg.set("空白地图（新建节点 · grow）")
        seg.pack(fill="x", padx=18)
        mode_hint = ctk.CTkLabel(top, text="", font=FONT_S, text_color="#9aa0a6",
                                 anchor="w", justify="left", wraplength=460)
        mode_hint.pack(fill="x", padx=20, pady=(4, 10))

        grid = ctk.CTkFrame(top, fg_color="transparent")
        grid.pack(fill="x", padx=14)
        cells = [("地图", "%s（%s）" % (lab, lv)), ("建好后的效果", "空白地图 · 从 0 画路线")]
        effect_lbl = [None]
        for i, (k, v) in enumerate(cells):
            cell = ctk.CTkFrame(grid, corner_radius=7, fg_color="#262626",
                                border_width=1, border_color="#383838")
            cell.grid(row=0, column=i, sticky="nsew", padx=4, pady=4)
            ctk.CTkLabel(cell, text=k, font=FONT_S, text_color="#9aa0a6",
                         anchor="w").pack(fill="x", padx=10, pady=(6, 0))
            lbl = ctk.CTkLabel(cell, text=v, font=("Microsoft YaHei UI", 13, "bold"),
                               anchor="w")
            lbl.pack(fill="x", padx=10, pady=(0, 6))
            if k == "建好后的效果":
                effect_lbl[0] = lbl
        for c in range(2):
            grid.grid_columnconfigure(c, weight=1)

        def on_mode(_v=None):
            keep = str(seg.get()).startswith("原版")
            mode["keep"] = keep
            if keep:
                text = ("原版基础 + 新增（keep）：原生路点默认保留，原版路线照常能走；"
                        "新点按 PointGraph.AddNode 新建，数量不限。"
                        "删原生点、移原生点也会写进草稿，重进图仍然生效。")
            else:
                text = ("空白地图：进图后原生路点全部禁用，"
                        "人机只走你画的路线；新点按 PointGraph.AddNode 新建，数量不限"
                        "（同一张图只建一次，大改点集要重进图）。")
            mode_hint.configure(text=text)
            if effect_lbl[0] is not None:
                effect_lbl[0].configure(
                    text=("原版路线 + 你加的点" if keep else "空白地图 · 从 0 画路线"))

        seg.configure(command=on_mode)
        on_mode()

        ctk.CTkLabel(top, text="包名", font=FONT_S, text_color="#9aa0a6",
                     anchor="w").pack(fill="x", padx=20, pady=(12, 2))
        var = tk.StringVar(value=default)
        entry = ctk.CTkEntry(top, textvariable=var, font=FONT, height=38,
                             placeholder_text="给这个包起个名字")
        entry.pack(fill="x", padx=18)
        hint = ctk.CTkLabel(top, text="", font=FONT_S, anchor="w",
                            justify="left", wraplength=460)
        hint.pack(fill="x", padx=20, pady=(4, 0))
        path = ctk.CTkLabel(top, text="", font=("Consolas", 11),
                            text_color="#6f767d", anchor="w")
        path.pack(fill="x", padx=20, pady=(2, 0))
        folder_dir = map_folder(lv, fp)

        def refresh(*_a):
            name = var.get().strip()
            if not name:
                msg, color = "还没起名", "#9aa0a6"
            elif not pack_name_ok(name):
                msg, color = "名字里只能用英文字母、数字、下划线（_）和短横线（-）", "#ff8f8f"
            elif os.path.isdir(os.path.join(folder_dir, name)):
                msg, color = "已有同名测试包：创建会覆盖这张图的旧路线", "#ffc46b"
            else:
                msg, color = "名字可以用", "#69db7c"
            hint.configure(text=msg, text_color=color)
            path.configure(text="保存到  packs\\%s\\%s\\" % (folder_dir, name or "…"))

        var.trace_add("write", refresh)
        refresh()

        def ok(_e=None):
            name = var.get().strip()
            if not pack_name_ok(name):
                refresh()
                entry.focus_set()
                self.bell()
                return
            out["name"] = name
            out["grow"] = True
            out["keep"] = bool(mode["keep"])
            top.destroy()

        btns = ctk.CTkFrame(top, fg_color="transparent")
        btns.pack(fill="x", padx=18, pady=(12, 16))
        ctk.CTkButton(btns, text="创建测试包", width=112, height=34, font=FONT,
                      fg_color="#2f6fdb", hover_color="#255bb4",
                      command=ok).pack(side="right")
        ctk.CTkButton(btns, text="取消", width=76, height=34, font=FONT_S,
                      fg_color="transparent", border_width=1, border_color="#4a4a4a",
                      hover_color="#2e2e2e", command=top.destroy).pack(
            side="right", padx=(0, 8))

        entry.bind("<Return>", ok)
        entry.bind("<KP_Enter>", ok)
        top.update_idletasks()
        w = max(520, top.winfo_reqwidth())
        h = top.winfo_reqheight()
        x = self.winfo_rootx() + (self.winfo_width() - w) // 2
        y = self.winfo_rooty() + (self.winfo_height() - h) // 2
        top.geometry("%dx%d+%d+%d" % (w, h, max(x, 0), max(y, 0)))
        entry.select_range(0, "end")
        entry.focus_set()
        self.wait_window(top)
        return dict(out)

    def create_pack(self):
        r"""给当前地图建唯一草稿：从成品继续 / 空白地图（grow）/ 原版基础 + 新增（keep）。

        一张图只有一个草稿；已有草稿就直接打开目录，不再建第二个。
        """
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        if not lv:
            self.set_status("先选一张图，再点「开始编辑这张图」")
            return
        face = not fp
        if face:
            # 纯面图：插件进图会现场补一张 0 节点的 PointGraph（没有就没法 AddNode），
            # 草稿文件名 / manifest 用运行期指纹 n0-…。grow 时插件还会把可走面摘掉。
            fp = runtime_fp(lv, fp)
        folder = map_folder(lv, fp)
        if self.draft_exists():
            self.set_status("这张图已经有草稿：%s" % folder)
            self.open_packs_dir()
            return
        has_final = ND.final_store_has(fp, folder)
        choices = (["从成品继续改（推荐）"] if has_final else []) + [
            "空白地图（新建节点 · grow）", "原版基础 + 新增（keep）"]
        out = {"mode": choices[0] if choices else "", "go": False}
        top = ctk.CTkToplevel(self)
        top.title("开始编辑这张图")
        top.resizable(False, False)
        top.transient(self)
        if bool(self.topmost_var.get()):
            top.attributes("-topmost", True)
        try:
            top.grab_set()
        except tk.TclError:
            top.after(150, lambda: top.winfo_exists() and top.grab_set())
        top.bind("<Escape>", lambda _e: top.destroy())

        ctk.CTkLabel(top, text="开始编辑  %s" % (lab or lv),
                     font=("Microsoft YaHei UI", 17, "bold"),
                     anchor="w").pack(fill="x", padx=18, pady=(16, 0))
        ctk.CTkLabel(top, text=("成品里已有这张图（%d 点），推荐复制过来接着改；"
                                "也可以从空白地图或原版基础重画。" % (
                                    ND.final_store_meta().get(fp, {}).get("node", 0)))
                 if has_final else
                 "成品里还没有这张图：选一种底图开始画，做完再发布。",
                 font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
                 wraplength=470).pack(fill="x", padx=18, pady=(4, 10))

        seg = ctk.CTkSegmentedButton(top, values=choices, font=FONT_S, height=32)
        seg.set(choices[0])
        seg.pack(fill="x", padx=18)
        hint = ctk.CTkLabel(top, text="", font=FONT_S, text_color="#9aa0a6",
                            anchor="w", justify="left", wraplength=460)
        hint.pack(fill="x", padx=20, pady=(4, 10))

        def on_mode(_v=None):
            now = str(seg.get())
            if now.startswith("从成品"):
                text = "成品那一份原样复制成草稿；改完发布就是覆盖回成品。"
            elif now.startswith("空白"):
                text = ("空白地图：原生点全部禁用，只走你画的路线；"
                        "新点按 AddNode 新建，数量不限。")
            else:
                text = ("原版基础 + 新增（keep）：原生点默认保留，原版路线照常走；"
                        "新点按 AddNode 追加到原图上，删点 / 移点也记进草稿。")
            hint.configure(text=text)
            out["mode"] = now

        seg.configure(command=on_mode)
        on_mode()

        bar = ctk.CTkFrame(top, fg_color="transparent")
        bar.pack(fill="x", padx=18, pady=(12, 16))
        ctk.CTkButton(bar, text="取消", width=76, height=34, font=FONT_S,
                      fg_color="transparent", border_width=1, border_color="#4a4a4a",
                      hover_color="#2e2e2e", command=top.destroy).pack(side="right")
        def go():
            out["go"] = True
            top.destroy()

        ctk.CTkButton(bar, text="开始编辑", width=110, height=34, font=FONT,
                      fg_color="#2f6fdb", hover_color="#255bb4",
                      command=go).pack(side="right", padx=(0, 8))
        top.update_idletasks()
        w = max(520, top.winfo_reqwidth())
        h = top.winfo_reqheight()
        x = self.winfo_rootx() + (self.winfo_width() - w) // 2
        y = self.winfo_rooty() + (self.winfo_height() - h) // 2
        top.geometry("%dx%d+%d+%d" % (w, h, max(x, 0), max(y, 0)))
        self.wait_window(top)

        if not out["go"]:
            return
        mode = out["mode"]
        if not mode:
            return
        root = os.path.join(PACKS, folder, P.EDIT_SUB)
        base = os.path.join(PACKS, folder)
        if not os.path.isdir(root) and os.path.isdir(base) and _is_pack_dir(base):
            root = base                  # 老布局：草稿还在图文件夹根下
        odir = P.runtime_dir(root)       # 新布局：<图>\edit\output
        pdir = root
        tpath = os.path.join(odir, fp + ".txt")
        keep = mode.startswith("原版")
        grow = mode.startswith("空白")
        try:
            os.makedirs(pdir, exist_ok=True)
            os.makedirs(odir, exist_ok=True)
            if mode.startswith("从成品"):
                shutil.copyfile(ND.final_store_map(fp, folder), tpath)
            elif keep:
                with open(tpath, "w", encoding="utf-8", newline="\n") as f:
                    f.write("# ucf-navedit v1 fp=%s\n# keep: 原生点默认保留，可删点 / 移点 / 加点\nkeep\n" % fp)
            else:
                with open(tpath, "w", encoding="utf-8", newline="\n") as f:
                    f.write("# ucf-navedit v1 fp=%s\ngrow\n" % fp)
            with open(os.path.join(odir, "nogen.txt"), "w", encoding="utf-8") as f:
                f.write("")                       # 空图标记（兼容旧数据；插件不再自动铺点）
            now = time.strftime("%Y-%m-%d %H:%M:%S")
            summ = pack_summary(folder, fp)
            man = {
                "name": "%s_%s" % ((lab or lv) if face else map_scene(lv, fp),
                                    time.strftime("%Y%m%d")),
                "folder": folder, "level": lv, "label": lab, "fp": fp,
                "created": now, "updated": now,
                "source": ("copy-final" if mode.startswith("从成品") else
                           "console-keep" if keep else
                           "console-grow-face" if face else "console-grow"),
                "grow": bool(grow or summ["grow"]),
                "keep": bool(keep or summ["keep"]),
                "note": ("grow 草稿（空白地图）：原生点全禁用 + 新点按 AddNode 新建"
                         if not keep and not mode.startswith("从成品") else
                         "keep 草稿：原生点默认保留 + 新点 / 删点 / 移点按增量套用"
                         if keep else "草稿：复制成品后继续改"),
            }
            with open(os.path.join(pdir, "manifest.json"), "w", encoding="utf-8",
                      newline="\n") as f:
                json.dump(man, f, ensure_ascii=False, indent=2)
                f.write("\n")
            ND.sync_draft_mark(pdir)      # edit\_建法-*.txt：文件名把建法说清楚
        except OSError as exc:
            self.set_status("建草稿失败：%s" % exc)
            return
        self.seg_mode.set("编辑中（packs·可写）")
        self.pack_on.set(True)
        self.on_pack_change()
        msg = "已建草稿 %s（%s · %s）" % (man["name"], lab, folder)
        if game_running():
            try:
                write_nav_cmd("apply", folder, fp)
                msg += "，已发送到运行中的游戏"
            except OSError:
                pass
        self.set_status(msg)

    # ---- 成品（每张图一份，没有版本下拉）----------------------------------
    def final_selected(self):
        r"""兼容旧调用：成品有图就返回固定名 final，否则空串。"""
        return final_current_name()

    def refresh_final_combo(self):
        r"""刷新成品状态行/按钮（不再有版本下拉）。"""
        st = final_stats()
        meta = st.get("maps") or {}
        if hasattr(self, "lbl_final"):
            if not meta:
                self.lbl_final.configure(
                    text="成品里还没有图：去「编辑中」选一张图，点「发布这张图到成品」。",
                    text_color="#f59f00")
            else:
                lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
                cur = meta.get(fp) if fp else None
                if cur:
                    text = ("本图已发布：%s · %s · %d 点 / %d 边 · %s · sha %s" % (
                        lv, lab, cur.get("node", 0), cur.get("edge", 0),
                        (cur.get("published") or cur.get("mtime") or "-")[:16],
                        (cur.get("sha256") or "")[:8]))
                else:
                    text = "本图还没发布；成品里已有 %d 张图，最近发布 %s" % (
                        len(meta), (st.get("latest") or "-")[:16])
                self.lbl_final.configure(text=text, text_color="#8ab4f8")
        btn = getattr(self, "btn_revoke_final", None)
        if btn is not None:
            lv, _lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
            try:
                btn.configure(state="normal" if (fp and ND.final_store_has(
                    fp, self.current_folder())) else "disabled")
            except Exception:                 # noqa: BLE001
                pass
        if hasattr(self, "lbl_final_all"):
            if meta:
                names = []
                for _fp, m in sorted(meta.items(), key=lambda kv: (
                        str(kv[1].get("level") or ""), kv[0])):
                    names.append(m.get("label") or m.get("level") or _fp)
                self.lbl_final_all.configure(
                    text="已发布 %d 张：%s" % (len(meta), "、".join(names)),
                    text_color="#8a8f96")
            else:
                self.lbl_final_all.configure(text="成品为空：启动成品时所有图走原生。",
                                             text_color="#f59f00")
        self.update_mode_hint()
        self.refresh_game_button()

    def on_final_change(self):
        self.refresh_final_combo()
        self.refresh_wp_status()
        self.refresh_compare()

    def open_final_dir(self):
        d = FINAL_ROOT
        try:
            os.makedirs(d, exist_ok=True)
        except OSError:
            pass
        try:
            os.startfile(d)                    # noqa: S606  Windows 专用
        except OSError as exc:
            self.set_status("打不开目录：%s" % exc)

    def revoke_final(self):
        r"""撤销当前地图的发布：真删 final\<指纹>.txt（草稿不动）。"""
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        if not fp or not ND.final_store_has(fp, self.current_folder()):
            self.set_status("这张图还没发布")
            return
        if not messagebox.askyesno(
                "撤销这张图的发布",
                "把「%s」从成品里撤掉？\n\n"
                "只删 final\\%s.txt；草稿不动，启动成品时这张图会走原生。\n"
                "发布前的快照仍在 archive\\final_prev\\，需要时可以手工找回。\n\n继续？"
                % (lab or lv, fp),
                parent=self):
            return
        self.run_navdata(["final", "rm", fp], "撤销发布")
