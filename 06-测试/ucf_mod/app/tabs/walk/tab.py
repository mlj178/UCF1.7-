#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""「走图」页：手动走图采点（2026-12-08 落地）。

2026-12-13 用户要求：从「日志采集」页（当时在开发调试栏）搬到新栏「路线制作」，和「录制」并排。
数据流不变：按钮 -> ucf_navcmd.txt 的 cmd=walk act=start|stop -> 插件 4 Hz 记脚下 ->
追加 <图>\edit\walk_graph\walk_graph.txt -> walkgraph.py export 成点图包并安装。
"""


import os
import shutil
import subprocess
import threading
import time

import customtkinter as ctk

from ui.consts import FONT_S
from ui.env import APP, LOG_DIR, PACKS
from ui.packs import write_nav_cmd
from ui.util import _python, find_log, game_running

WALK_TOOL = os.path.join(APP, "tools", "geo", "walkgraph.py")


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
            text="走满整张图：脚下记点、射线连边，导成一张点图。和「录制」的分工是"
                 "录制记一条 A→B 路线，这里不设起终点，走几趟累计成一张图。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(8, 2))
        self.build_walk_card(body)

    # ---- 手动走图采点（2026-12-08）--------------------------------------
    # 左上角一行字显示点 / 边计数；数据 <图>\edit\walk_graph\walk_graph.txt，状态 log\walk_graph.status。
    def build_walk_card(self, parent):
        r"""手动走图采点卡片：开始 / 停止 / 计数 / 打开目录。

        数据流：按钮 -> ucf_navcmd.txt 的 cmd=walk act=start|stop
                -> 插件 4 Hz 读玩家脚下，2 m 落点、6 m 内三射线连边
                -> 追加 <图>\edit\walk_graph\walk_graph.txt（认不出图时退回 log 目录）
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
                 "走完点「生成并安装点图」：会覆盖现役 <图>\\edit\\<指纹>.txt（自动备份到"
                 " edit\\walk_graph\\），成品另存 walk_graph_<指纹>.txt；grow / keep 跟现有包走。\n"
                 "产物：data\\maps\\<图>\\edit\\walk_graph\\walk_graph.txt（点 + 边）、"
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
        self.wk_btn_make = ctk.CTkButton(brow, text="生成并安装点图", width=150,
                                         fg_color="#2f6f4f", command=self.walk_make)
        self.wk_btn_make.pack(side="left", padx=(0, 6))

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
                  "walk_graph\\walk_graph.txt（<图>\\edit\\walk_graph\\）")
        open_cell(brow_open, "打开 log 文件夹", 120, lambda: os.startfile(LOG_DIR),
                  "walk_graph.log · walk_graph.status")
        self.wk_stat = ctk.CTkLabel(box, text="没在走。点「开始走图」，进图把能走的地方走一遍。",
                                    font=FONT_S, text_color="#9aa0a6", anchor="w",
                                    justify="left", wraplength=600)
        self.wk_stat.pack(fill="x", padx=12, pady=(0, 8))
        self.wk_state = "idle"
        self.wk_t0 = 0.0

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
        self.wk_stat.configure(
            text="已发停止命令。数据在这张图的 edit\\walk_graph.txt 里；再点开始会接着采（不重复、不覆盖）。",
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

        成品：edit\walk_graph_<指纹>.txt；现役：edit\<指纹>.txt（插件只读这个）。
        grow / keep 跟现有包走：walkgraph.py --merge 保留原包头和 grow/keep 行，
        新点、新边追加在后面。安装前备份到 edit\walk_graph\walk_graph_<指纹>.bak-<时间>.txt。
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
        walkdir = os.path.join(PACKS, folder, "edit", "walk_graph")
        graph = os.path.join(walkdir, "walk_graph.txt")
        if not os.path.isfile(graph):
            self.wk_stat.configure(text="这张图还没有 walk_graph\\walk_graph.txt：先走图再停",
                                   text_color="#c05050")
            return
        live = os.path.join(PACKS, folder, "edit", fp + ".txt")
        mapjson = os.path.join(PACKS, folder, "edit", "map.json")
        self.wk_btn_make.configure(state="disabled")
        self.wk_stat.configure(text="正在生成点图并安装…（大图要几秒）", text_color="#9aa0a6")
        threading.Thread(target=self._walk_make_worker,
                         args=(folder, fp, graph, live, mapjson), daemon=True).start()

    def _walk_make_worker(self, folder, fp, graph, live, mapjson):
        ts = time.strftime("%Y%m%d-%H%M%S")
        walkdir = os.path.dirname(graph)
        edit = os.path.dirname(walkdir)
        made = os.path.join(edit, "walk_graph_%s.txt" % fp)
        out = os.path.join(walkdir, "walk_graph_%s.tmp.txt" % fp)
        try:
            os.makedirs(walkdir, exist_ok=True)
        except OSError as exc:
            self.after(0, lambda m="建 walk_graph 目录失败：%s" % exc: self._walk_make_done(False, m))
            return
        env = os.environ.copy()
        env["PYTHONIOENCODING"] = "utf-8"
        cmd = [_python(), "-u", WALK_TOOL, "export", "--graph", graph,
               "--fp", fp, "--out", out, "--cap", "8192"]
        if os.path.isfile(mapjson):
            cmd += ["--map-json", mapjson]
        if os.path.isfile(live):
            cmd += ["--merge", live]
        try:
            cp = subprocess.run(cmd, cwd=APP, env=env, capture_output=True,
                                encoding="utf-8", errors="replace")
        except OSError as exc:
            self.after(0, lambda m="启动 walkgraph.py 失败：%s" % exc: self._walk_make_done(False, m))
            return
        if cp.returncode != 0 or not os.path.isfile(out):
            tail = (cp.stderr or cp.stdout or "").strip().splitlines()[-5:]
            msg = "生成失败（exit %d）\n%s" % (cp.returncode, "\n".join(tail))
            self.after(0, lambda m=msg: self._walk_make_done(False, m))
            return

        try:
            with open(out, "r", encoding="utf-8", errors="replace") as f:
                lines = f.read().splitlines()
        except OSError as exc:
            self.after(0, lambda m="读不了生成包：%s" % exc: self._walk_make_done(False, m))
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
        try:
            if os.path.isfile(made):
                backup = os.path.join(walkdir, "walk_graph_%s.bak-%s.txt" % (fp, ts))
                shutil.copy2(made, backup)
            if os.path.isfile(live):
                live_backup = os.path.join(walkdir, "walk_graph_%s.live-bak-%s.txt" % (fp, ts))
                shutil.copy2(live, live_backup)
            os.replace(out, made)
            shutil.copy2(made, live)
        except OSError as exc:
            self.after(0, lambda m="安装 %s 失败：%s" % (os.path.basename(live), exc):
                       self._walk_make_done(False, m))
            return
        try:
            seq = write_nav_cmd("apply", folder, fp)
            reload_note = "已发重载命令 #%d" % seq
        except OSError as exc:
            reload_note = "已安装，但重载命令写不进：%s（重进图即可）" % exc
        if mode == "grow":
            mode_note = "grow：原生点全禁用，只留这张新图"
        else:
            mode_note = "keep：原生点保留，新点叠加；没桥接原生点的话可能不连通"
        backups = "、".join(x for x in (os.path.basename(backup), os.path.basename(live_backup)) if x)
        msg = ("成品：walk_graph_%s.txt（%d 点 / %d 边行，%s）\n现役：%s · %s\n%s\n备份：%s"
               % (fp, nn, ne, mode, os.path.basename(live), reload_note, mode_note,
                  backups or "（原来没有包，没备份）"))
        self.after(0, lambda m=msg: self._walk_make_done(True, m))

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

