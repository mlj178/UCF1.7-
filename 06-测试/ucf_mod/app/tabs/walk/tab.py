#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""「走图」页：手动走图采点（2026-12-08 落地）。

2026-12-13 用户要求：从「日志采集」页（当时在开发调试栏）搬到新栏「路线制作」，和「录制」并排。
数据流不变：按钮 -> ucf_navcmd.txt 的 cmd=walk act=start|stop -> 插件 4 Hz 记脚下 ->
追加 <图>\edit\input\walk_graph\walk_graph.txt -> walkgraph.py export 成点图包并安装。
"""


import json
import hashlib
import os
import shutil
import subprocess
import threading
import time

from tkinter import messagebox

import customtkinter as ctk

from ui.consts import FONT_S
from ui.env import APP, LOG_DIR, PACKS, P
from ui.packs import write_nav_cmd
from ui.util import _python, find_log, game_running

WALK_TOOL = os.path.join(APP, "tools", "geo", "walkgraph.py")


def _file_sha256(path):
    """文件内容指纹；读不了返回空串。判断「现役包有没有变」必须看字节，不能看段文件名。"""
    h = hashlib.sha256()
    try:
        with open(path, "rb") as f:
            for chunk in iter(lambda: f.read(1 << 20), b""):
                h.update(chunk)
        return h.hexdigest()
    except OSError:
        return ""


class WalkTab:
    # ---- 「走图」页（2026-12-13 从「日志采集」搬来）----
    # 走满整张图，脚下记点 + 射线连边，导成点图包；和「录制」同属「路线制作」。
    def build_walk_tab(self, tab):
        r"""控制台「路线制作 → 走图」页：选图入口 + 手动走图采点卡片。"""
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        self.build_pick_strip(body)
        ctk.CTkLabel(
            body,
            text="走满整张图：脚下记点、射线连边，导成一张点图。和「录制」一样一次一段："
                 "每点一次「开始走图」新建一段（seg_时间.txt），走完生成安装，下一段和上一段无关。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(8, 2))
        self.build_walk_card(body)

    # ---- 手动走图采点（2026-12-08）--------------------------------------
    # 左上角一行字显示点 / 边计数；数据 <图>\edit\input\walk_graph\walk_graph.txt，状态 log\walk_graph.status。
    def build_walk_card(self, parent):
        r"""手动走图采点卡片：开始 / 停止 / 计数 / 打开目录。

        数据流：按钮 -> ucf_navcmd.txt 的 cmd=walk act=start|stop
                -> 插件 4 Hz 读玩家脚下，2 m 落点、6 m 内三射线连边
                -> 追加 <图>\edit\input\walk_graph\walk_graph.txt（认不出图时退回 log 目录）
                -> 会话日志 log\walk_graph.log、实时状态 log\walk_graph.status
        游戏内：绿色线网 = 边，青色点 = 节点，黄色折线 = 本次轨迹，
                粉色十字 = 最新点；左上角一行字是计数。
        """
        box = ctk.CTkFrame(parent, corner_radius=8)
        box.pack(fill="x", padx=10, pady=(0, 10))
        ctk.CTkLabel(box, text="手动走图采点（走满整张图 → 点图）",
                     font=("Microsoft YaHei UI", 12, "bold"), anchor="w").pack(fill="x", padx=12, pady=(8, 2))
        ctk.CTkLabel(
            box,
            text="进图后点「开始走图」，把这张图能走的地方走一遍：主路、支路、楼梯、室内、平台。\n"
                 "平行路线间隔 ≤5 米，射线才连得上。站得住的面都收：平地、斜坡、土丘；"
                 "坡上自动加密补点，曲面上只连走出来的边；腾空 / 跳下不记点。\n"
                 "游戏里：绿色线网=边，青色点=节点，黄色折线=本次走的路，粉色十字=最新点。\n"
                 "一次「开始走图」= 一段，存成 edit\\input\\walk_graph\\seg_时间.txt，下一段和上一段没关系。\n"
                 "走完点「生成并安装（本段）」：只把选中的这一段焊进现役 <图>\\edit\\<指纹>.txt"
                 "（自动备份到 edit\\_backup\\walk_graph\\），成品另存 walk_graph_<指纹>.txt；grow / keep 跟现有包走。\n"
                 "装错了点「撤销上次安装」。\n"
                 "产物：data\\maps\\<图>\\edit\\input\\walk_graph\\walk_graph.txt（点 + 边）、"
                 "log\\walk_graph.log（会话日志）、log\\walk_graph.status（计数）。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=600).pack(fill="x", padx=12, pady=(0, 6))
        brow = ctk.CTkFrame(box, fg_color="transparent")
        brow.pack(fill="x", padx=12, pady=(0, 6))
        self.wk_btn_on = ctk.CTkButton(brow, text="开始走图", width=110, command=self.walk_start)
        self.wk_btn_on.pack(side="left", padx=(0, 6))
        self.wk_btn_off = ctk.CTkButton(brow, text="停止走图", width=110, state="disabled",
                                        fg_color="#3a3a3a", command=self.walk_stop)
        self.wk_btn_off.pack(side="left", padx=(0, 6))
        self.wk_btn_make = ctk.CTkButton(brow, text="生成并安装（本段）", width=150,
                                         fg_color="#2f6f4f", command=self.walk_make)
        self.wk_btn_make.pack(side="left", padx=(0, 6))
        brow2 = ctk.CTkFrame(box, fg_color="transparent")
        brow2.pack(fill="x", padx=12, pady=(0, 6))
        ctk.CTkLabel(brow2, text="段：", font=FONT_S, text_color="#9aa0a6").pack(side="left")
        self.wk_seg_var = ctk.StringVar(value="（还没有段）")
        self.wk_seg = ctk.CTkOptionMenu(brow2, variable=self.wk_seg_var,
                                        values=["（还没有段）"], width=250, font=FONT_S,
                                        command=lambda _v: self._walk_seg_info())
        self.wk_seg.pack(side="left", padx=(0, 6))
        ctk.CTkButton(brow2, text="刷新", width=48, fg_color="#3a3f47",
                      command=self.refresh_walk_segments).pack(side="left", padx=(0, 6))
        self.wk_btn_undo = ctk.CTkButton(brow2, text="撤销上次安装", width=130,
                                         fg_color="#8a3a3a", command=self.walk_undo)
        self.wk_btn_undo.pack(side="left", padx=(0, 6))
        self.wk_seg_stat = ctk.CTkLabel(box, text="", font=FONT_S, text_color="#9aa0a6",
                                        anchor="w", justify="left", wraplength=600)
        self.wk_seg_stat.pack(fill="x", padx=12, pady=(0, 4))

        brow_open = ctk.CTkFrame(box, fg_color="transparent")
        brow_open.pack(fill="x", padx=12, pady=(0, 6))

        def open_cell(parent, text, width, cmd, files):
            cell = ctk.CTkFrame(parent, fg_color="transparent")
            cell.pack(side="left", padx=(0, 10))
            ctk.CTkButton(cell, text=text, width=width, fg_color="#3a3a3a",
                          command=cmd).pack(anchor="w")
            ctk.CTkLabel(cell, text="→ " + files, font=FONT_S,
                         text_color="#8a8f96", anchor="w").pack(anchor="w", pady=(2, 0))

        open_cell(brow_open, "打开地图数据文件夹", 140, lambda: os.startfile(PACKS),
                  "seg_*.txt（<图>\\edit\\input\\walk_graph\\）")
        open_cell(brow_open, "打开 log 文件夹", 120, lambda: os.startfile(LOG_DIR),
                  "walk_graph.log · walk_graph.status")
        self.wk_stat = ctk.CTkLabel(box, text="没在走。点「开始走图」，进图把能走的地方走一遍。",
                                    font=FONT_S, text_color="#9aa0a6", anchor="w",
                                    justify="left", wraplength=600)
        self.wk_stat.pack(fill="x", padx=12, pady=(0, 8))
        self.after(50, self.refresh_walk_segments)
        self.wk_state = "idle"
        self.wk_t0 = 0.0

    # ---- 走图分段：一次「开始走图」= 一个 seg_时间.txt，互不相接 ----------------
    def _walk_paths(self, folder, fp):
        ed = os.path.join(PACKS, folder, "edit")
        walkdir = os.path.join(ed, P.INPUT_SUB, "walk_graph")
        live = os.path.join(P.runtime_dir(ed), fp + ".txt")
        return walkdir, "", live

    @staticmethod
    def _count_lines(path):
        try:
            with open(path, "rb") as f:
                return sum(1 for _ in f)
        except OSError:
            return 0

    def refresh_walk_segments(self):
        r"""按当前选中的图，把 walk_graph\seg_*.txt 列进下拉框，最新的排前面。"""
        folder = self.current_folder() if hasattr(self, "current_folder") else ""
        cmap = self.current_map() if hasattr(self, "current_map") else ("", "", "")
        fp = cmap[2] if len(cmap) > 2 else ""
        walkdir = os.path.join(PACKS, folder, "edit", "input", "walk_graph") if folder else ""
        self._walk_refresh_segments(walkdir or "")

    def _walk_refresh_segments(self, walkdir):
        segs = []
        try:
            segs = sorted((os.path.join(walkdir, n) for n in os.listdir(walkdir)
                           if n.startswith("seg_") and n.endswith(".txt")), reverse=True)
        except OSError:
            segs = []
        labels = [os.path.basename(s) for s in segs] or ["（还没有段）"]
        self._walk_seg_map = dict(zip(labels, segs))
        newest = segs[0] if segs else ""
        if hasattr(self, "wk_seg"):
            self.wk_seg.configure(values=labels)
            # 2026-12-14 13:10：出现新段就自动选中它。以前只在「当前选项不在列表里」
            # 时才换，走完一段回来下拉框还停在上一段，「生成并安装（本段）」装的是上一段，
            # 游戏里自然看不到刚走的那一块。
            fresh = bool(newest) and newest != getattr(self, "_walk_seg_newest", "")
            if fresh or self.wk_seg_var.get() not in labels:
                self.wk_seg_var.set(labels[0])
        self._walk_seg_newest = newest
        self._walk_seg_info()

    def _walk_seg_info(self):
        if not hasattr(self, "wk_seg_stat"):
            return
        p = getattr(self, "_walk_seg_map", {}).get(self.wk_seg_var.get())
        if not p or not os.path.isfile(p):
            self.wk_seg_stat.configure(text="还没有段：点「开始走图」会新建一段（seg_时间.txt）")
            return
        self.wk_seg_stat.configure(
            text="%s · %d 行 · 生成时只装这一段，和别的段无关"
                 % (os.path.basename(p), self._count_lines(p)))

    def walk_start(self):
        if self.wk_state in ("starting", "on"):
            return
        try:
            write_nav_cmd("walk", "", "", {"act": "start"})
        except OSError as exc:
            self.set_status("写命令失败：%s" % exc)
            return
        self.wk_state = "starting"
        self.wk_t0 = time.time()
        self.wk_btn_on.configure(state="disabled")
        self.wk_btn_off.configure(state="normal", fg_color="#8a3a3a")
        self.wk_stat.configure(
            text="已发命令，等插件开始采…（没反应就看 log\\walk_graph.log）", text_color="#9aa0a6")
        self.after(700, self.walk_poll)

    def walk_stop(self):
        if self.wk_state not in ("starting", "on"):
            return
        try:
            write_nav_cmd("walk", "", "", {"act": "stop"})
        except OSError:
            pass
        self.wk_state = "idle"
        self.wk_btn_on.configure(state="normal")
        self.wk_btn_off.configure(state="disabled", fg_color="#3a3a3a")
        self.after(600, self.refresh_walk_segments)
        self.after(1800, self.refresh_walk_segments)   # 插件写盘慢一点也能自动选中新段
        self.wk_stat.configure(
            text="已发停止命令。这一段会存成 edit\\input\\walk_graph\\seg_时间.txt；"
                 "再点「开始走图」是新的一段，和上一段没关系。",
            text_color="#9aa0a6")

    def walk_poll(self):
        r"""每秒读一次插件写的 log\walk_graph.status（key=value，dat= 是 UTF-8 路径）。"""
        if self.wk_state not in ("starting", "on"):
            return
        st = _read_status(find_log("walk_graph.status"))
        if st is None:
            if self.wk_state == "starting" and time.time() - self.wk_t0 < 8.0:
                self.after(500, self.walk_poll)
                return
            if self.wk_state == "starting":
                self.wk_stat.configure(
                    text="插件没回话：确认①游戏在跑 ②DLL 是带 walk 的新版"
                         "（app\\tools\\build.ps1 之后重开游戏）③已经进图（大厅里读不到玩家位置）",
                    text_color="#ff9d9d")
                self.wk_state = "idle"
                self.wk_btn_on.configure(state="normal")
                self.wk_btn_off.configure(state="disabled", fg_color="#3a3a3a")
                return
            self.after(700, self.walk_poll)
            return
        on = int(st.get("on") or 0)
        nodes = int(st.get("nodes") or 0)
        edges = int(st.get("edges") or 0)
        sn = int(st.get("sess_nodes") or 0)
        se = int(st.get("sess_edges") or 0)
        gap = st.get("gap") or "?"
        link = st.get("link") or "?"
        if not on:
            self.wk_state = "idle"
            self.wk_btn_on.configure(state="normal")
            self.wk_btn_off.configure(state="disabled", fg_color="#3a3a3a")
            self.after(300, self.refresh_walk_segments)   # 换图 / 插件自己停了：跟上新段
            self.wk_stat.configure(
                text="插件那边已经停了（换图会自动停）。这张图共 %d 点 / %d 边，可以接着走。"
                     % (nodes, edges),
                text_color="#9aa0a6")
            return
        if self.wk_state == "starting":
            self.wk_state = "on"
        self.wk_stat.configure(
            text="● 走图中：点 %d · 边 %d（本次 +%d/+%d）· 间距 %s m / 连边 %s m"
                 % (nodes, edges, sn, se, gap, link), text_color="#8fe38f")
        self.after(700, self.walk_poll)

    def walk_make(self):
        r"""把 walk_graph\walk_graph.txt 导出成成品并安装。

        2026-12-14：一段一文件。插件每次「开始走图」新建 seg_时间.txt，这里只导
        下拉框选中的那一段，和别的段互不影响。

        成品：edit\input\walk_graph_<指纹>.txt；现役：edit\output\<指纹>.txt（插件只读这个）。
        grow / keep 跟现有包走：walkgraph.py --merge 保留原包头和 grow/keep 行，
        新点、新边追加在后面。安装前备份到 edit\_backup\walk_graph\walk_graph_<指纹>.bak-<时间>.txt。
        """
        if self.wk_state in ("starting", "on"):
            self.wk_stat.configure(text="采样还开着：先点「停止走图」再生成", text_color="#c9a227")
            return
        st = _read_status(find_log("walk_graph.status")) or {}
        if int(st.get("on") or 0) and game_running():
            self.wk_stat.configure(text="插件那边还在采：等状态变成停止再生成", text_color="#c9a227")
            return
        folder = self.current_folder() if hasattr(self, "current_folder") else ""
        cmap = self.current_map() if hasattr(self, "current_map") else ("", "", "")
        fp = cmap[2] if len(cmap) > 2 else ""
        if not folder or not fp:
            self.wk_stat.configure(text="先在「地图路点管理」页选中这张图（要有草稿和指纹）",
                                   text_color="#c05050")
            return
        ed = os.path.join(PACKS, folder, "edit")
        walkdir = os.path.join(ed, "input", "walk_graph")
        self._walk_refresh_segments(walkdir)
        # 下拉框里放的是文件名（seg_时间.txt），完整路径在 _walk_seg_map 里。
        # 2026-12-14：这里以前拿显示出来的文件名直接当路径 isfile，永远判成没选段。
        label = self.wk_seg_var.get() if hasattr(self, "wk_seg_var") else ""
        graph = getattr(self, "_walk_seg_map", {}).get(label, "")
        if not graph or not os.path.isfile(graph):
            self.wk_stat.configure(text="先在上面选一段（还没有段就点「开始走图」走一段）",
                                   text_color="#c05050")
            return
        live = os.path.join(P.runtime_dir(ed), fp + ".txt")
        mapjson = os.path.join(PACKS, folder, "edit", "map.json")
        self.wk_btn_make.configure(state="disabled")
        self.wk_stat.configure(text="正在生成这一段并安装…（大图要几秒）", text_color="#9aa0a6")
        threading.Thread(target=self._walk_make_worker,
                         args=(folder, fp, graph, live, mapjson), daemon=True).start()

    def _walk_make_worker(self, folder, fp, graph, live, mapjson):
        r"""线程入口：任何没料到的异常都要回到界面上，不能让线程悄悄死掉。"""
        try:
            self._walk_make_worker_inner(folder, fp, graph, live, mapjson)
        except Exception as exc:            # noqa: BLE001
            msg = "安装线程异常：%s: %s" % (type(exc).__name__, exc)
            self._walk_fail(msg)

    def _walk_fail(self, msg):
        r"""失败也落 walk_install.log，并把原始原因原样回到界面；不能只红一下就没痕迹。"""
        self._walk_log_line("失败：" + " | ".join(str(msg).splitlines()))
        self.after(0, lambda m=msg: self._walk_make_done(False, m))

    def _walk_make_worker_inner(self, folder, fp, graph, live, mapjson):
        ts = time.strftime("%Y%m%d-%H%M%S")
        walkdir = os.path.dirname(graph)
        edit = os.path.dirname(walkdir)          # <图>\edit\input
        made = os.path.join(edit, "walk_graph_%s.txt" % fp)
        out = os.path.join(walkdir, "walk_graph_%s.tmp.txt" % fp)
        edit_root = os.path.dirname(edit)
        bakdir = os.path.join(edit_root, P.BACKUP_SUB, "walk_graph")
        try:
            os.makedirs(walkdir, exist_ok=True)
            os.makedirs(bakdir, exist_ok=True)
        except OSError as exc:
            self._walk_fail("建 walk_graph 目录失败：%s" % exc)
            return
        env = os.environ.copy()
        env["PYTHONIOENCODING"] = "utf-8"
        # 上限以 walkgraph.EDIT_CAP 为准（与插件 src/ucf.h 的 NAV_ED_MAX 同步），
        # 不在界面里写死数字；否则插件放宽了，控制台还会按旧上限把整包拒掉。
        # 每次导出前清掉上次可能残留的临时包，避免子进程失败却误读旧文件。
        try:
            if os.path.exists(out):
                os.remove(out)
        except OSError:
            pass
        cmd = [_python(), "-u", WALK_TOOL, "export", "--graph", graph,
               "--fp", fp, "--out", out]
        if os.path.isfile(mapjson):
            cmd += ["--map-json", mapjson]
        if os.path.isfile(live):
            cmd += ["--merge", live]
        try:
            cp = subprocess.run(cmd, cwd=APP, env=env, capture_output=True,
                                encoding="utf-8", errors="replace")
        except OSError as exc:
            self._walk_fail("启动 walkgraph.py 失败：%s" % exc)
            return
        if cp.returncode != 0 or not os.path.isfile(out):
            tail = (cp.stderr or cp.stdout or "").strip().splitlines()[-5:]
            msg = ("生成失败（exit %d）\n%s" % (cp.returncode, "\n".join(tail))).rstrip()
            self._walk_fail(msg)
            return

        try:
            with open(out, "r", encoding="utf-8", errors="replace") as f:
                lines = f.read().splitlines()
        except OSError as exc:
            self._walk_fail("读不了生成包：%s" % exc)
            return
        mode = "grow"
        for ln in lines:
            s = ln.strip()
            if s and not s.startswith("#"):
                mode = s
                break
        nn = sum(1 for ln in lines if ln.startswith("node add "))
        ne = sum(1 for ln in lines if ln.startswith("edge add "))
        backup = ""
        live_backup = ""
        live_existed = os.path.isfile(live)
        made_existed = os.path.isfile(made)
        # 2026-12-19：以前只比 .last_install.json 里的段路径，同一段再点一次就一口咬定
        # 「现役包内容没变」，还会把原安装的备份和撤销记录覆盖成刚装完的自己。
        # 现在按生成结果和现役包的实际字节判断：内容相同就不重写、不动撤销记录，
        # 只发重载命令让游戏重载并重画；内容变了才走备份 / 覆盖 / 记撤销。
        new_sha = _file_sha256(out)
        old_live_sha = _file_sha256(live) if live_existed else ""
        same_live = bool(live_existed and new_sha and new_sha == old_live_sha)
        try:
            if same_live:
                os.replace(out, made)       # 成品始终同步；现役 / 备份 / 撤销记录保持原样
            else:
                if made_existed:
                    backup = os.path.join(bakdir, "walk_graph_%s.bak-%s.txt" % (fp, ts))
                    shutil.copy2(made, backup)
                if live_existed:
                    live_backup = os.path.join(bakdir, "walk_graph_%s.live-bak-%s.txt" % (fp, ts))
                    shutil.copy2(live, live_backup)
                for pref in ("walk_graph_%s.bak-" % fp, "walk_graph_%s.live-bak-" % fp):
                    olds = sorted(fn for fn in os.listdir(bakdir) if fn.startswith(pref))
                    for fn in olds[:-5]:
                        try:
                            os.remove(os.path.join(bakdir, fn))
                        except OSError:
                            pass
                # 记下安装前的状态，「撤销上次安装」按它还原
                with open(os.path.join(walkdir, ".last_install.json"), "w", encoding="utf-8") as f:
                    json.dump({"ts": ts, "seg": graph, "fp": fp, "folder": folder, "live": live,
                               "live_existed": live_existed, "live_backup": live_backup,
                               "made": made, "made_existed": made_existed,
                               "made_backup": backup}, f, ensure_ascii=False)
                os.replace(out, made)
                shutil.copy2(made, live)
        except OSError as exc:
            self._walk_fail("安装 %s 失败：%s" % (os.path.basename(live), exc))
            return
        self.after(0, lambda: self.refresh_walk_segments())
        seq = 0
        log_off = self._walk_log_size()
        waiting = ("生成结果与现役包内容相同，发重载命令让游戏重新载入并重画…" if same_live
                   else "现役点图已写入，等游戏认领重载命令…")
        self.after(0, lambda t=waiting: self.wk_stat.configure(text=t, text_color="#9aa0a6"))
        try:
            seq = write_nav_cmd("apply", folder, fp)
            reload_note = self._walk_wait_apply(seq, log_off)
        except OSError as exc:
            reload_note = "已安装，但重载命令写不进：%s（重进图即可）" % exc
        self._walk_note_install(ts, graph, fp, nn, ne, seq,
                                reload_note + ("（内容相同，未重写现役包/未改撤销记录）" if same_live else ""))
        if mode == "grow":
            mode_note = "grow：原生点全禁用，只留这张新图"
        else:
            mode_note = "keep：原生点保留，新点叠加；没桥接原生点的话可能不连通"
        if same_live:
            msg = ("这一段：%s\n成品：walk_graph_%s.txt（%d 点 / %d 边行，%s）\n"
                   "现役：%s · %s\n%s\n"
                   "本次生成结果与现役包逐字节相同：没有重写现役包，也没有覆盖备份或「撤销上次安装」的记录。"
                   % (os.path.basename(graph), fp, nn, ne, mode, os.path.basename(live),
                      reload_note, mode_note))
        else:
            backups = "、".join(x for x in (os.path.basename(backup), os.path.basename(live_backup)) if x)
            msg = ("这一段：%s\n成品：walk_graph_%s.txt（%d 点 / %d 边行，%s）\n"
                   "现役：%s · %s\n%s\n备份：%s"
                   % (os.path.basename(graph), fp, nn, ne, mode, os.path.basename(live),
                      reload_note, mode_note, backups or "（原来没有包，没备份）"))
        self.after(0, lambda m=msg: self._walk_make_done(True, m))

    def walk_undo(self):
        r"""撤销上次安装：把现役点图恢复成安装前的样子（有 .last_install.json 才认）。"""
        folder = self.current_folder() if hasattr(self, "current_folder") else ""
        cmap = self.current_map() if hasattr(self, "current_map") else ("", "", "")
        fp = cmap[2] if len(cmap) > 2 else ""
        if not folder or not fp:
            self.wk_stat.configure(text="先在地图页选中这张图", text_color="#c05050")
            return
        walkdir, _graph, live = self._walk_paths(folder, fp)
        recf = os.path.join(walkdir, ".last_install.json")
        if not os.path.isfile(recf):
            self.wk_stat.configure(text="没有可撤销的安装记录（这个会话里没点过「生成并安装」）",
                                   text_color="#c9a227")
            return
        try:
            with open(recf, "r", encoding="utf-8") as f:
                rec = json.load(f)
        except (OSError, ValueError):
            self.wk_stat.configure(text="安装记录读不出来：%s" % recf, text_color="#c05050")
            return
        if not messagebox.askyesno(
                "撤销上次安装",
                "把现役点图恢复成 %s 安装前的样子？\n\n会覆盖 output\\%s.txt，"
                "然后发重载命令。" % (rec.get("ts", "上次"), fp)):
            return
        try:
            lb = rec.get("live_backup") or ""
            if lb and os.path.isfile(lb):
                shutil.copy2(lb, live)
                how = "已还原成安装前的包（%s）" % os.path.basename(lb)
            elif rec.get("live_existed") is False:
                if os.path.isfile(live):
                    os.remove(live)
                how = "安装前本来没有现役包，已删掉这次装的"
            else:
                raise OSError("找不到安装前的备份文件")
            made = rec.get("made") or ""
            mb = rec.get("made_backup") or ""
            if made and mb and os.path.isfile(mb):
                shutil.copy2(mb, made)
            elif made and rec.get("made_existed") is False and os.path.isfile(made):
                os.remove(made)
            try:
                seq = write_nav_cmd("apply", folder, fp)
                reload_note = "已发重载命令 #%d" % seq
            except OSError as exc:
                reload_note = "重载命令写不进：%s（重进图即可）" % exc
            os.remove(recf)
        except OSError as exc:
            self.wk_stat.configure(text="撤销失败：%s" % exc, text_color="#c05050")
            return
        self.wk_stat.configure(text="已撤销上次走图安装：%s\n%s" % (how, reload_note),
                               text_color="#4f9a6a")
        self.set_status("手动走图：已撤销上次安装")

    # ---- 安装回执：问插件「命令收到没有」，别让界面只说「已发」 ------------------
    @staticmethod
    def _walk_log_line(text):
        r"""安装流水写 log\walk_install.log（一行一次）。点完没反应先看这个文件。"""
        try:
            with open(os.path.join(LOG_DIR, "walk_install.log"), "a", encoding="utf-8") as f:
                f.write(time.strftime("%Y-%m-%d %H:%M:%S ") + text + "\n")
        except OSError:
            pass

    @staticmethod
    def _walk_log_size():
        r"""写命令前的日志长度。回执从这里往后找：一次 apply 会往日志里灌几十 KB，
        只扫末尾 16 KB 会把刚写下的 navcmd 行挤出去（12-14 13:04 就是这样误报「没认领」）。"""
        try:
            return os.path.getsize(find_log("ucf_mod.log"))
        except OSError:
            return 0

    def _walk_wait_apply(self, seq, log_off=0, timeout=2.5):
        r"""等插件在日志里认领这条命令（`navcmd: seq=N`），返回给用户看的一句准话。

        游戏没开、或者还停在大厅时，命令文件写进去了也没人读：文件已经装好，
        进图会自动套用。这里如实说清楚，别再用「已发命令」让人以为马上就会变。
        """
        if not game_running():
            return "命令 #%d 已写：游戏没开，下次进图自动套用" % seq
        needle = "navcmd: seq=%d" % seq
        logp = find_log("ucf_mod.log")
        deadline = time.time() + timeout
        seen = ""
        done = False
        while True:
            chunk = ""
            try:
                size = os.path.getsize(logp)
                start = log_off if 0 < log_off <= size else max(0, size - 16384)
                with open(logp, "rb") as f:
                    f.seek(start)
                    chunk = f.read().decode("utf-8", "replace")
            except OSError:
                pass
            i = chunk.find(needle)
            if i >= 0:
                seen = chunk[i:i + 600]
                done = "naved: " in chunk[i:]
            if done or time.time() >= deadline:
                break
            time.sleep(0.2)
        if not seen:
            return ("命令 #%d 已写，插件 %d 秒内没认领（大厅 / 加载中？）：进图自动套用"
                    % (seq, int(timeout)))
        if "ignored in user role" in seen:
            return "命令 #%d 到了插件，但当前是用户身份（不执行命令）：用开发档启动" % seq
        if "pack: skip" in seen:
            return "命令 #%d 到了，但指纹对不上，包被跳过（日志里有 pack: skip）" % seq
        if "refuse switch" in seen:
            return "命令 #%d 到了，插件拒绝切换（基底快照丢了）：重进图再点一次" % seq
        if done:
            return "命令 #%d 已重载完（naved: ... 已写进日志），新点在图里" % seq
        return "命令 #%d 插件已收到，正在重载；不在图里的话进图生效" % seq

    def _walk_note_install(self, ts, graph, fp, nn, ne, seq, note):
        self._walk_log_line(
            "安装 %s -> %s.txt（%d 点 / %d 边，seq=%d）：%s"
            % (os.path.basename(graph), fp, nn, ne, seq, note))

    def _walk_make_done(self, ok, msg):
        self.wk_btn_make.configure(state="normal")
        self.wk_stat.configure(text=msg, text_color="#4f9a6a" if ok else "#c05050")
        self.set_status(("手动走图：点图已安装" if ok else "手动走图：生成失败") + " · " + msg.splitlines()[0])


def _read_status(path):
    r"""读插件写的状态文件（key=value 若干行）；dat= 是 UTF-8 路径，按 UTF-8 读。"""
    try:
        with open(path, "r", encoding="utf-8", errors="replace") as f:
            out = {}
            for ln in f:
                s = ln.strip()
                if not s or "=" not in s:
                    continue
                k, v = s.split("=", 1)
                out[k.strip()] = v.strip()
            return out or None
    except OSError:
        return None
