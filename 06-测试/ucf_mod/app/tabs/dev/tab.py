#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""「开发者选项」页：原始轨迹采集（可加人机寻路路线）+ 跟随式可通行性采样 + 手动走图采点。

2026-11-24 目录重构：从 app/控制台.pyw 拆出，方法体原样搬，只换文件位置。
2026-11-28：「地面扫描」（从天上往下扫整图）整套删掉，地面真值改由「跟随式采样」
            采（玩家脚下的碰撞面）—— 扫描打不到 4 m 以上的室内地板，土丘侧面也打不到。
"""


import os
import shutil
import struct
import subprocess
import threading
import time
import tkinter as tk

import customtkinter as ctk

from ui.consts import DEV_ITEMS, FONT, FONT_S
from ui.env import APP, LOG_DIR, PACKS, ucf_trace
from ui.packs import write_nav_cmd
from ui.util import _python, find_log, game_running, save_cfg

GEO_SWEEP = os.path.join(APP, "tools", "geo", "sweep2navmesh.py")
WALK_TOOL = os.path.join(APP, "tools", "geo", "walkgraph.py")
#: NavMeshGraph 单 tile 顶点上限 4096（12 位索引），留点余量
NM_MAX_VERTS = 4000


class DevTab:
    # ---- 「开发者选项」页（2026-11-21 用户要求：单独成页，排在最后）----
    # 只放给开发 / 离线分析用的东西，正常玩图不需要：
    #   1) 原始轨迹采集：逐帧 JSONL，交给 AI 找「跳跃 / 蹲行 / 传送」的识别阈值
    #   2) 跟随式可通行性采样：面图用的地面真值（玩家脚下碰撞面，走一圈就采到）
    #   3) 手动走图采点：走满整张图，脚下记点 + 射线连边，导成点图包
    # 2026-12-03：人机蹲跳 / 蹲走搬到「录制」页（见 record/tab.py「人机执行」卡片）。
    def build_dev_tab(self, tab):
        r"""控制台「开发者选项」页：轨迹 + 人机路线采集 + 跟随采样 + 手动走图（人机蹲跳 / 蹲走在「录制」页）。"""
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        ctk.CTkLabel(
            body,
            text="给开发 / 离线分析用的入口，正常玩图用不到。这一页三个采集入口："
                 "逐帧轨迹（可同时采人机寻路路线）、跟随地面、手动走图（走满整张图）；"
                 "都不改游戏本身，也不影响人机跑图。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(8, 2))
        for key, label, desc, default in DEV_ITEMS:      # 开关已搬走，循环留空
            self.switch_card(body, key, label, desc, default)
        self.init_trace_state()          # 轨迹采集的运行态先备好，卡片里直接用
        self.build_trace_card(body)
        self.build_follow_card(body)
        self.build_walk_card(body)

    # ---- 跟随式可通行性采样（2026-11-28 建，2026-12-03 改为只采水平面）----
    # 2026-12-03 用户要求：storm 放弃凹凸不平的可走面，只保留水平面。
    # 插件侧按 RaycastHit.normal.y >= 0.96 过滤，斜坡 / 楼梯 / 土丘 / 凹凸不采。
    # 仍然采**玩家脚下的真实碰撞面**；从天上扫打不到室内地板，导出的模型不是碰撞面。
    def build_follow_card(self, parent):
        r"""跟随式可通行性采样卡片：开始 / 停止 / 看计数 / 打开 log 目录。

        数据流：按钮 -> ucf_navcmd.txt 的 cmd=follow act=start|stop
                -> 插件每 250 ms 以玩家脚底为中心、半径 8 m、1 m 一格向下打射线
                -> 追加 <图>\edit\ground_samples.txt（每行 x z y；认不出图时退回 log 目录）
                -> 会话日志 log\ground_follow.log、实时状态 log\ground_follow.status
        游戏内表现（采样一开就显示，不用 Ctrl+V）：
                青色小方块 = 已经采到的地面格，亮绿 = 最近 2 秒刚采到的，
                黄色圆环 = 采样范围（半径 8 m），左上角一行字是计数。
        """
        box = ctk.CTkFrame(parent, corner_radius=8)
        box.pack(fill="x", padx=10, pady=(0, 10))
        ctk.CTkLabel(box, text="跟随式可通行性采样（面图用的真实地面）",
                     font=("Microsoft YaHei UI", 12, "bold"), anchor="w").pack(fill="x", padx=12, pady=(8, 2))
        ctk.CTkLabel(
            box,
            text="进图后点「开始采样」，然后在图里走一圈：只走平地/水平地面；"
                 "楼梯可以走（水平踏面照采，台阶高差 ≤0.6 米会连起来）；斜坡、土丘、凹凸不用走，采了也会被过滤掉。\n"
                 "插件每 0.25 秒以你脚下为中心、半径 10 米、1 米一格向下打射线，"
                 "只把法线朝上的水平面按「格 x、格 z、地面高度 y」记下来。\n"
                 "格子周围 0.60 米内有墙 / 石头 / 栏杆的也不采（横着探一圈）；0.6 米以内的台阶 / 平台边不挡，"
                 "烘面时再按导出的几何剔一遍，墙两侧不会连成一片。\n"
                 "为什么必须是你脚下：从天上往下扫打不到室内地板；导出的模型不是碰撞面"
                 "（之前面图补不齐就是这个原因）。「跳上去才够得着的屋顶」不会被采到——玩家不会站上去。\n"
                 "游戏里能看见：青色=采过的格，亮绿=刚采到的，黄色圆环=采样范围，左上角一行字是计数。\n"
                 "产物：data\\maps\\<地图文件夹>\\edit\\ground_samples.txt（采样数据）、"
                 "log\\ground_follow.log（会话日志）。采样只读游戏；停止后点「烘焙并安装可走面」，"
                 "只生成 edit\\navmesh.bin，不再铺设路点。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=600).pack(fill="x", padx=12, pady=(0, 6))
        brow = ctk.CTkFrame(box, fg_color="transparent")
        brow.pack(fill="x", padx=12, pady=(0, 6))
        self.fl_btn_on = ctk.CTkButton(brow, text="开始采样", width=110, command=self.follow_start)
        self.fl_btn_on.pack(side="left", padx=(0, 6))
        self.fl_btn_off = ctk.CTkButton(brow, text="停止采样", width=110, state="disabled",
                                        fg_color="#3a3a3a", command=self.follow_stop)
        self.fl_btn_off.pack(side="left", padx=(0, 6))

        # 2026-12-08 用户要求：打开按钮旁边标出这个功能产出的文件名 + 后缀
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
                  "ground_samples.txt（<图>\\edit\\）")
        open_cell(brow_open, "打开 log 文件夹", 120, lambda: os.startfile(LOG_DIR),
                  "ground_follow.log · ground_follow.status")
        brow2 = ctk.CTkFrame(box, fg_color="transparent")
        brow2.pack(fill="x", padx=12, pady=(0, 6))
        self.fl_btn_bake = ctk.CTkButton(brow2, text="烘焙并安装可走面", width=150,
                                         fg_color="#2f6f4f", command=self.follow_bake)
        self.fl_btn_bake.pack(side="left", padx=(0, 6))
        self.fl_bake = ctk.CTkLabel(brow2, text="采完点这里：只生成 navmesh.bin（自动剔墙面），不铺点",
                                    font=FONT_S, text_color="#9aa0a6", anchor="w")
        self.fl_bake.pack(side="left")
        self.fl_stat = ctk.CTkLabel(box, text="没在采。点「开始采样」，再进图走一圈。",
                                    font=FONT_S, text_color="#9aa0a6", anchor="w",
                                    justify="left", wraplength=600)
        self.fl_stat.pack(fill="x", padx=12, pady=(0, 8))
        self.fl_state = "idle"
        self.fl_t0 = 0.0

    def follow_start(self):
        try:
            write_nav_cmd("follow", "", "", {"act": "start"})
        except OSError as exc:
            self.set_status("写命令失败：%s" % exc)
            return
        self.fl_state = "starting"
        self.fl_t0 = time.time()
        self.fl_btn_on.configure(state="disabled")
        self.fl_btn_off.configure(state="normal", fg_color="#8a3a3a")
        self.fl_stat.configure(
            text="已发命令，等插件开始采…（没反应就看 log\\ground_follow.log）", text_color="#9aa0a6")
        self.after(700, self.follow_poll)

    def follow_stop(self):
        if self.fl_state not in ("starting", "on"):
            return
        try:
            write_nav_cmd("follow", "", "", {"act": "stop"})
        except OSError:
            pass
        self.fl_state = "idle"
        self.fl_btn_on.configure(state="normal")
        self.fl_btn_off.configure(state="disabled", fg_color="#3a3a3a")
        self.fl_stat.configure(
            text="已发停止命令。数据在这张图的 edit\\ground_samples.txt 里；再点开始会接着采（不重复、不覆盖）。",
            text_color="#9aa0a6")

    # ---- 2026-12-02：采完只烘可走面，不再铺点 ------------------------------
    def follow_bake(self):
        r"""把当前图的 ground_samples.txt 烘成 edit\navmesh.bin。
        路径优先读插件状态里的 dat=；没有就找最近改过的 ground_samples.txt。
        只跑 sweep2navmesh.py，不再跑 mesh2points.py；只烘水平面，台阶高差按 0.6 m 连通。"""
        st = _read_status(find_log("ground_follow.status")) or {}
        if st.get("on") == "1" and game_running():
            self.fl_bake.configure(text="采样还开着：先点「停止采样」再烘焙", text_color="#c9a227")
            return
        dat = st.get("dat", "")
        if not dat or not os.path.isfile(dat):
            dat = _newest_ground_samples()
        if not dat:
            self.fl_bake.configure(text="没找到 ground_samples.txt：先进图采一圈", text_color="#c05050")
            return
        edit = os.path.dirname(dat)
        if os.path.basename(edit).lower() != "edit":
            self.fl_bake.configure(text="采样文件还没认到地图（写在 log 里）：先进图再采",
                                   text_color="#c05050")
            return
        self.fl_btn_bake.configure(state="disabled")
        self.fl_bake.configure(text="正在烘焙 %s …" % os.path.basename(os.path.dirname(edit)),
                               text_color="#9aa0a6")
        threading.Thread(target=self._follow_bake_worker, args=(dat, edit), daemon=True).start()

    def _follow_bake_worker(self, dat, edit):
        ts = time.strftime("%Y%m%d-%H%M%S")
        bake = os.path.join(edit, "bake")
        try:
            os.makedirs(bake, exist_ok=True)
        except OSError as exc:
            self.after(0, lambda: self._follow_bake_done(False, "建 bake 目录失败：%s" % exc))
            return
        env = os.environ.copy()
        env["PYTHONIOENCODING"] = "utf-8"
        # A* 的 NavMeshGraph 单 tile 顶点上限 4096（12 位索引）；超了扫不出节点。
        # 默认先按采样格子烘；超限就自动换更粗的格子重烘，直到塞得进一张 tile。
        chosen, chosen_cell = "", 0.0
        nv = nt = 0
        last_err = ""
        for cell in (0.0, 1.2, 1.5, 2.0, 3.0, 4.0):
            out = os.path.join(bake, "follow_%s%s.navmesh" % (
                ts, "" if not cell else "_%gm" % cell))
            cmd = [_python(), "-u", GEO_SWEEP, "--sweep", dat, "--out", out,
                   "--map", os.path.basename(os.path.dirname(edit))]
            if cell:
                cmd += ["--cell", str(cell)]
            # 2026-12-04：台阶高差按 0.6 m 连通，别再按 0.2 × 格子。
            # 0.2 m/格会把 0.3~0.6 m 的台阶、平台边整片切断，平面分成孤岛。
            # 0.6 m 约等于一级台阶 / 平台边；超过它的落差仍不连。
            cmd += ["--max-rise", "0.6", "--fill", "1"]
            try:
                cp = subprocess.run(cmd, cwd=APP, env=env, capture_output=True,
                                    encoding="utf-8", errors="replace")
            except OSError as exc:
                last_err = "启动烘焙失败：%s" % exc
                break
            if cp.returncode != 0 or not os.path.isfile(out):
                tail = (cp.stderr or cp.stdout or "").strip().splitlines()[-3:]
                last_err = "烘焙失败（exit %d）\n%s" % (cp.returncode, "\n".join(tail))
                continue
            try:
                with open(out, "rb") as f:
                    magic, ver, jl, nv, nt = struct.unpack("<4sIIII", f.read(20))
            except Exception:
                last_err = "读不了烘焙产物：%s" % out
                continue
            if nv <= NM_MAX_VERTS:
                chosen, chosen_cell = out, cell
                break
            last_err = "顶点 %d 超过单 tile 上限 %d，已自动改用更粗的格子重烘" % (
                nv, NM_MAX_VERTS)
            try:
                os.remove(out)
            except OSError:
                pass
        if not chosen:
            self.after(0, lambda: self._follow_bake_done(False, last_err or "烘焙失败"))
            return
        nm = os.path.join(edit, "navmesh.bin")
        try:
            if os.path.isfile(nm):
                shutil.copy2(nm, os.path.join(bake, "navmesh.bak-%s.bin" % ts))
            shutil.copy2(chosen, nm)
        except OSError as exc:
            self.after(0, lambda: self._follow_bake_done(False, "安装 navmesh.bin 失败：%s" % exc))
            return
        how = "" if not chosen_cell else "\n（顶点超过单 tile 上限，已自动改用 %.1f m 格重烘）" % chosen_cell
        self.after(0, lambda: self._follow_bake_done(
            True, "已安装 navmesh.bin：%d 顶点 / %d 三角%s\n进图后插件会自动扫成可寻路面图。" % (
                nv, nt, how)))

    def _follow_bake_done(self, ok, msg):
        self.fl_btn_bake.configure(state="normal")
        self.fl_bake.configure(text=msg, text_color="#4f9a6a" if ok else "#c05050")

    def follow_poll(self):
        r"""每秒读一次插件写的 log\ground_follow.status（key=value，dat= 是 UTF-8 路径）。"""
        if self.fl_state not in ("starting", "on"):
            return
        st = _read_status(find_log("ground_follow.status"))
        if st is None:
            if self.fl_state == "starting" and time.time() - self.fl_t0 < 8.0:
                self.after(500, self.follow_poll)
                return
            if self.fl_state == "starting":
                self.fl_stat.configure(
                    text="插件没回话：确认①游戏在跑 ②DLL 是带 follow 的新版"
                         "（app\\tools\\build.ps1 之后重开游戏）③已经进图（大厅里读不到玩家位置）",
                    text_color="#ff9d9d")
                self.fl_state = "idle"
                self.fl_btn_on.configure(state="normal")
                self.fl_btn_off.configure(state="disabled", fg_color="#3a3a3a")
                return
            self.after(700, self.follow_poll)
            return
        on = int(st.get("on") or 0)
        cells = int(st.get("cells") or 0)
        sess = int(st.get("sess") or 0)
        if not on:
            self.fl_state = "idle"
            self.fl_btn_on.configure(state="normal")
            self.fl_btn_off.configure(state="disabled", fg_color="#3a3a3a")
            self.fl_stat.configure(
                text="插件那边已经停了（换图会自动停）。这个文件里共 %d 格，可以接着采。" % cells,
                text_color="#9aa0a6")
            return
        if self.fl_state == "starting":
            self.fl_state = "on"
        self.fl_stat.configure(
            text="● 采集中：已采 %d 格（本次 +%d）· 1 m 格 / 半径 8 m · 边走边采，走一圈就够"
                 % (cells, sess), text_color="#8fe38f")
        self.after(700, self.follow_poll)

    # ---- 手动走图采点（2026-12-08）--------------------------------------
    # 和跟随采样共用一行左上角 HUD；插件侧两个采样互斥，开一个会停另一个。
    # 数据：<图>\edit\walk_graph.txt（N/E 行），状态：log\walk_graph.status。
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
                 "走完点「生成并安装点图」：成品 <图>\\edit\\walk_graph_<指纹>.txt，"
                 "现役 <图>\\edit\\<指纹>.txt（grow/keep 跟现有包），备份在 edit\\walk_graph\\。\n"
                 "产物：data\\maps\\<图>\\edit\\walk_graph\\walk_graph.txt（点 + 边）、"
                 "log\\walk_graph.log（会话日志）、log\\walk_graph.status（计数）。\n"
                 "和「录制」的区别：录制是一条 A→B 路线；这里不设起终点，走几趟累计成一张图。",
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
            self.wk_stat.configure(text="先在「人机路点」页选中这张图（要有草稿和指纹）",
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

    # ---- 开发者选项页：原始轨迹采集（2026-11-21 用户要求：原先在录制页，已搬走）----
    # 录制 = 走一遍 -> 重采样成路点；这里 = 把每一帧原样写下来，交给离线分析
    # （AI）找「跳跃 / 跳下 / 蹲行 / 上梯 / 传送」到底该用哪些信号识别。
    def init_trace_state(self):
        r"""轨迹采集的运行态（和录制互不影响，自己一份；建卡片前必须先调）。"""
        trace = self.cfg.get("trace")
        if not isinstance(trace, dict):
            trace = {}
            self.cfg["trace"] = trace
        # 2026-11-24：默认档位从 20 提到 30 —— 玩家实测最短滞空 0.17 s，
        # 20 Hz 只有 3~4 帧，起跳/落点会漂；30 Hz 有 5~6 帧，够判跳。
        try:
            thz = int(trace.get("hz") or 30)
        except (TypeError, ValueError):
            thz = 30
        trace["hz"] = thz if thz in ucf_trace.GEARS else 30
        # 2026-11-27：采集对象（玩家 / 人机 / 全部）和录制页同一套语义，存在会话 header 的 who。
        # 选择本身记在 ucf_mod.json 的 trace.who —— 下次打开控制台按上一次的选择恢复。
        # who_value() 顺手认中文 / 1/2/3，旧配置或手改过的文件不会把选择丢掉。
        trace["who"] = ucf_trace.who_value(trace.get("who"))
        # 2026-12-06：人机寻路路线单独一个开关（默认关），对象固定全部活人机，和 who 无关。
        trace["botpath"] = ucf_trace.flag_value(trace.get("botpath"))
        self.trace = trace
        self.tr_state = "idle"
        self.tr_file = ""
        self.tr_off = 0
        self.tr_lines = 0              # 玩家样本数（实时 Hz 只按它算）
        self.tr_bots = 0               # 人机样本条数（10 Hz，单独数，不混进玩家 Hz）
        self.tr_last_t = 0.0
        self.tr_t0 = 0.0
        self.tr_hz = 0                 # 正在采的这份日志的档位（改档位不影响它）
        self.tr_bp_file = ""           # 人机寻路路线：独立日志
        self.tr_bp_off = 0
        self.tr_bp_lines = 0
        self.tr_bp_ids = set()
        self.tr_bp_last_t = 0.0

    def build_trace_card(self, parent):
        r"""「开发者选项」页的「原始轨迹采集 + 人机寻路路线」卡：档位 / 对象 / 路线开关 / 两份文件名。"""
        box = self.wp_card(parent, "原始轨迹采集 + 人机寻路路线（给 AI 分析用）",
                           "不重采样、不生成路点；轨迹和路线各一份 JSONL 日志")

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(6, 0))
        ctk.CTkLabel(row, text="频率档位", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.tr_seg = ctk.CTkSegmentedButton(
            row, values=["%d Hz" % h for h in ucf_trace.GEARS], width=250, height=28,
            dynamic_resizing=False, font=FONT_S,
            selected_color="#2f6fdb", selected_hover_color="#255bb4",
            unselected_color="#2a2f36", unselected_hover_color="#343a42",
            command=self.on_trace_hz)
        self.tr_seg.pack(side="left")
        self.tr_seg.set("%d Hz" % self.trace["hz"])
        ctk.CTkLabel(row, text="越高越细；每小时约 5.5~33 MB",
                     font=FONT_S, text_color="#8a8f96").pack(side="left", padx=(10, 0))

        ctk.CTkLabel(
            box,
            text="每小时占用：10 Hz ≈ 3 MB · 20 Hz ≈ 6 MB · 30 Hz ≈ 9 MB · 60 Hz ≈ 18 MB\n"
                 "建议：量跳跃用 30 Hz（一跳 5~20 帧）；连跳 / 短跳 / 调阈值用 60 Hz；"
                 "10 Hz 不适合判跳。",
            font=("Microsoft YaHei UI", 11), text_color="#8a8f96", anchor="w",
            justify="left", wraplength=600).pack(fill="x", padx=12, pady=(4, 0))

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(6, 0))
        ctk.CTkLabel(row, text="采集对象", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.tr_who_seg = ctk.CTkSegmentedButton(
            row, values=["玩家", "人机", "全部"], width=180, height=28,
            dynamic_resizing=False, font=FONT_S,
            selected_color="#2f6fdb", selected_hover_color="#255bb4",
            unselected_color="#2a2f36", unselected_hover_color="#343a42",
            command=self.on_trace_who)
        self.tr_who_seg.pack(side="left")
        self.tr_who_seg.set(ucf_trace.who_label(self.trace["who"]))
        ctk.CTkLabel(row, text="人机 10 Hz（位置/动作/目标/跳跃）；实测 Hz 只按玩家样本算，人机单独计数",
                     font=FONT_S, text_color="#8a8f96").pack(side="left", padx=(10, 0))

        # 2026-11-27 用户要求：采集对象要记住上一次的选择。这里把"记住了什么、存在哪"
        # 写在卡片上，重启控制台后一眼能看出恢复的是上次那个，而不是又默认玩家。
        self.tr_who_memo = ctk.CTkLabel(
            box, text="", font=("Microsoft YaHei UI", 11), text_color="#6f7680",
            anchor="w", justify="left", wraplength=600)
        self.tr_who_memo.pack(fill="x", padx=12, pady=(2, 0))
        self.refresh_trace_who_memo()

        # 2026-12-06 用户要求：人机寻路路线也纳入采集；对象固定全部活人机，
        # 和上面的「采集对象」分开，日志也单独一份。
        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(8, 0))
        self.tr_bp_var = tk.BooleanVar(value=bool(self.trace.get("botpath")))
        ctk.CTkCheckBox(
            row, text="同时采集人机寻路路线（对象：全部活人机，独立日志）",
            variable=self.tr_bp_var, command=self.on_trace_botpath,
            font=FONT_S, checkbox_width=18, checkbox_height=18).pack(side="left")
        self.tr_bp_memo = ctk.CTkLabel(
            box, text="", font=("Microsoft YaHei UI", 11), text_color="#6f7680",
            anchor="w", justify="left", wraplength=600)
        self.tr_bp_memo.pack(fill="x", padx=12, pady=(2, 0))
        self.refresh_trace_bp_memo()

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(8, 0))
        self.tr_btn_start = ctk.CTkButton(
            row, text="开始采集", width=100, height=30, font=FONT,
            fg_color="#2f6fdb", hover_color="#255bb4", command=self.trace_start)
        self.tr_btn_start.pack(side="left")
        self.tr_btn_stop = ctk.CTkButton(
            row, text="停止", width=72, height=30, font=FONT_S,
            fg_color="#3a3f47", hover_color="#4a5058", state="disabled",
            command=self.trace_stop)
        self.tr_btn_stop.pack(side="left", padx=(8, 0))
        self.tr_btn_dir = ctk.CTkButton(
            row, text="打开日志文件夹", width=124, height=30, font=FONT_S,
            fg_color="#2a2f36", hover_color="#343a42", command=self.trace_open_dir)
        self.tr_btn_dir.pack(side="right")
        ctk.CTkLabel(row, text="→ <图>_<时间>.jsonl · <轨迹名>_botroute.jsonl",
                     font=FONT_S, text_color="#8a8f96", anchor="e").pack(
            side="right", padx=(8, 0))

        self.tr_stat = ctk.CTkLabel(box, text="未开始", font=FONT_S,
                                    text_color="#9aa0a6", anchor="w",
                                    justify="left", wraplength=600)
        self.tr_stat.pack(fill="x", padx=12, pady=(6, 0))

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(6, 0))
        ctk.CTkLabel(row, text="日志文件", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.tr_file_lbl = ctk.CTkLabel(
            row, text="（还没有）", font=("Consolas", 11), text_color="#dce4ee",
            anchor="w", justify="left", wraplength=520)
        self.tr_file_lbl.pack(side="left", fill="x", expand=True)

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(4, 0))
        ctk.CTkLabel(row, text="路线日志", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.tr_bp_file_lbl = ctk.CTkLabel(
            row, text="（未开路线采集）", font=("Consolas", 11), text_color="#8a8f96",
            anchor="w", justify="left", wraplength=520)
        self.tr_bp_file_lbl.pack(side="left", fill="x", expand=True)
        if self.trace.get("botpath"):
            self.tr_bp_file_lbl.configure(text="（已开，点「开始采集」后生成）",
                                          text_color="#8a8f96")

        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(4, 0))
        ctk.CTkLabel(row, text="日志目录", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.tr_dir_lbl = ctk.CTkLabel(
            row, text=ucf_trace.DIR, font=("Consolas", 11), text_color="#8a8f96",
            anchor="w", justify="left", wraplength=520)
        self.tr_dir_lbl.pack(side="left", fill="x", expand=True)

        ctk.CTkLabel(
            box,
            text="每行：t 相对秒 / dt 距上一样本 / x,y,z 玩家脚底坐标 / g 是否在地面 / "
                 "vy 竖直速度 / sp 空格 ct Ctrl。\n"
                 "落地那一帧插件会多写一行 ev=jump（起跳点、落点、跳距、跳高、滞空、起跳速度、类型）。\n"
                 "路线日志单独一份：<轨迹名>_botroute.jsonl，每 0.5 秒每只一行"
                 "（id、当前位置、n 点、完整 vectorPath 折线）；对象固定全部活人机，"
                 "和上面的采集对象无关；两份日志的 t 共用一个时间原点。"
                 "路线日志大小随人机数和路径长度走，长局可能几十到上百 MB/小时。\n"
                 "这里只负责采、不负责分析：轨迹要汇总就命令行跑 "
                 "python app\\tools\\data\\jump_stats.py <日志或目录>（录制日志同一套格式，也能直接喂）；"
                 "路线日志是 ucf-botroute/1，直接按 JSONL 读。",
            font=("Microsoft YaHei UI", 11), text_color="#8a8f96", anchor="w",
            justify="left", wraplength=600).pack(fill="x", padx=12, pady=(6, 10))

        last = ucf_trace.latest()
        if last:
            self.trace_show_file(last)
            if str(last).lower().endswith(".jsonl"):
                bp = last[:-6] + ucf_trace.BOTROUTE_SUFFIX + ".jsonl"
                if os.path.exists(bp):
                    self.trace_show_bp_file(bp)
            self.tr_stat.configure(text="上次日志还在目录里：%s"
                                   % os.path.basename(last))

    def on_trace_hz(self, disp):
        try:
            hz = int(str(disp).split()[0])
        except (TypeError, ValueError):
            hz = 30
        if hz not in ucf_trace.GEARS:
            hz = 30
        self.trace["hz"] = hz
        try:
            save_cfg(self.cfg)
        except OSError:
            pass
        self.set_status("轨迹采集频率：%d Hz（下一份日志生效）" % hz)
        if self.tr_state in ("starting", "running", "stopping"):
            self.tr_stat.configure(text="档位改动从下一份日志生效（当前这份按开始时的频率写）")

    def on_trace_who(self, disp):
        r"""采集对象：玩家 / 人机 / 全部。和录制页同一套语义，写进会话 header 的 who。

        2026-11-27 用户要求：选择要记住。这里一改就落进 ucf_mod.json 的 trace.who，
        下次打开控制台由 build_trace_card 把它 set 回分段按钮（不是又默认玩家）。
        """
        who = ucf_trace.who_value(disp)
        self.trace["who"] = who
        # 走到这里不一定是用户点的（也可能是程序直接调）：把分段按钮也摆正，
        # 免得「配置里是 人机、界面还停在 全部」。set() 不会回调 command，不会递归。
        seg = getattr(self, "tr_who_seg", None)
        if seg is not None:
            seg.set(ucf_trace.who_label(who))
        saved = True
        try:
            save_cfg(self.cfg)
        except OSError:
            saved = False
        self.refresh_trace_who_memo()
        self.set_status("采集对象：%s（%s；下一份日志生效；人机 10 Hz）"
                        % (ucf_trace.who_label(who),
                           "已记住" if saved else "记住了但写盘失败"))
        if self.tr_state in ("starting", "running", "stopping"):
            self.tr_stat.configure(text="采集对象改动从下一份日志生效（当前这份按开始时的设置）")

    def trace_who_now(self):
        r"""界面当前选中的采集对象（插件值）——开始采集时以它为准，控件和 trace 状态不打架。"""
        seg = getattr(self, "tr_who_seg", None)
        raw = seg.get() if seg is not None else self.trace.get("who", "player")
        return ucf_trace.who_value(raw, self.trace.get("who", "player"))

    def refresh_trace_who_memo(self):
        r"""卡片上的「上次选择已记住」一行；选了新的即时刷新，重启后也能看出恢复的是哪个。"""
        lbl = getattr(self, "tr_who_memo", None)
        if lbl is None:
            return
        lbl.configure(text="上次的采集对象：%s（记在 ucf_mod.json 的 trace.who；"
                           "下次打开控制台仍恢复成它）"
                      % ucf_trace.who_label(self.trace.get("who", "player")))

    def on_trace_botpath(self):
        r"""人机寻路路线开关：存 trace.botpath；对象固定全部活人机，和 who 无关。"""
        on = bool(self.tr_bp_var.get())
        self.trace["botpath"] = on
        saved = True
        try:
            save_cfg(self.cfg)
        except OSError:
            saved = False
        self.refresh_trace_bp_memo()
        self.set_status("人机寻路路线采集：%s（%s；下一份日志生效）"
                        % ("开" if on else "关",
                           "已记住" if saved else "记住了但写盘失败"))
        if self.tr_state in ("starting", "running", "stopping"):
            self.tr_stat.configure(text="路线采集开关从下一份日志生效（当前这份按开始时的设置）")

    def refresh_trace_bp_memo(self):
        r"""卡片上的「路线采集开没开」一行：和采集对象分开写，避免以为跟着 who 走。"""
        lbl = getattr(self, "tr_bp_memo", None)
        if lbl is None:
            return
        lbl.configure(text="路线采集：%s（记在 ucf_mod.json 的 trace.botpath；"
                           "对象固定全部活人机，每 0.5 秒一只一行；和上面的采集对象无关）"
                      % ("开" if self.trace.get("botpath") else "关"))

    def trace_start(self):
        if self.tr_state in ("starting", "running", "stopping"):
            return
        # 一个写入者（2026-11-27）：插件里只有一个采样会话，接管前先把录制收尾。
        # 录制文件不会因此丢失 —— 它照样能复盘保存，也能拿去分析（同一套格式）。
        if getattr(self, "rec_state", "idle") == "rec":
            try:
                self.rec_finish()
                self.set_status("采集接管：正在把上一段录制收尾（那一段照样能复盘保存）")
            except Exception:      # noqa: BLE001  录制页半截状态不该挡住采集
                pass
        if not game_running(fresh=True):
            self.set_status("游戏没跑：先开游戏再点「开始采集」（插件只在游戏进程里写文件）")
            return
        lv, lab, fp = self.map_disp.get(self.opt_map.get(), ("", "", ""))
        pid = self.selected_pack() if hasattr(self, "opt_map") else ""
        try:
            os.makedirs(ucf_trace.DIR, exist_ok=True)
        except OSError as exc:
            self.set_status("建不了轨迹目录：%s" % exc)
            return
        # 以界面当前选择为准（2026-11-27）：万一控件被程序改成和 trace 状态不一样，
        # 开始这一份时也把它记下来 ——「上一次的选择」= 上一次真正开始采集的那个。
        who = self.trace_who_now()
        if who != self.trace.get("who"):
            self.trace["who"] = who
            self.refresh_trace_who_memo()
            try:
                save_cfg(self.cfg)
            except OSError:
                pass
        self.tr_file = ucf_trace.make_path(lv or "map")
        bp_on = bool(self.tr_bp_var.get())      # 以界面当前勾选为准
        self.tr_bp_file = ucf_trace.make_botroute_path(self.tr_file) if bp_on else ""
        self.tr_hz = self.trace["hz"]
        self.tr_off = 0
        self.tr_lines = 0
        self.tr_bots = 0
        self.tr_last_t = 0.0
        self.tr_t0 = time.time()
        self.tr_bp_off = 0
        self.tr_bp_lines = 0
        self.tr_bp_ids = set()
        self.tr_bp_last_t = 0.0
        extra = {"act": "start", "out": self.tr_file,
                 "hz": self.trace["hz"],
                 "who": who,
                 "map": lv or "", "label": lab or ""}
        if bp_on:
            extra["botout"] = self.tr_bp_file
        try:
            seq = write_nav_cmd("trace", pid, fp or self.selected_fp(), extra)
        except OSError as exc:
            self.set_status("写不进 ucf_navcmd.txt：%s" % exc)
            return
        self.tr_state = "starting"
        self.tr_btn_start.configure(state="disabled")
        self.tr_btn_stop.configure(state="normal")
        self.trace_show_file(self.tr_file)
        self.trace_show_bp_file(self.tr_bp_file if bp_on else "")
        self.tr_stat.configure(
            text="已发命令 #%d（%d Hz，采集对象：%s%s），等插件建文件…"
                 % (seq, self.trace["hz"], ucf_trace.who_label(who),
                    "，人机路线开" if bp_on else ""),
            text_color="#9aa0a6")
        self.set_status("轨迹采集（采集对象：%s%s）：等插件开始写 %s"
                        % (ucf_trace.who_label(who),
                           " + 路线" if bp_on else "",
                           os.path.basename(self.tr_file)))
        self.after(400, self.trace_poll)

    def trace_poll(self):
        if self.tr_state not in ("starting", "running", "stopping"):
            return
        try:
            size = os.path.getsize(self.tr_file)
        except OSError:
            size = -1
        if size < 0:
            if self.tr_state == "starting" and time.time() - self.tr_t0 < 8.0:
                self.after(400, self.trace_poll)
                return
            if self.tr_state == "starting":
                self.trace_fail(
                    "插件没建文件：确认游戏在跑，且 DLL 是带 trace 的新版"
                    "（先 tools\\build.ps1 -Deploy，再重开游戏）")
                return
            self.after(600, self.trace_poll)
            return
        if self.tr_state == "starting":
            self.tr_state = "running"
        try:
            off, n, nb, last, end = ucf_trace.scan_counts(self.tr_file, self.tr_off)
        except OSError:
            off, n, nb, last, end = self.tr_off, 0, 0, None, None
        self.tr_off = off
        self.tr_lines += n
        self.tr_bots += nb
        if last is not None:
            self.tr_last_t = float(last.get("t") or 0.0)
        if self.tr_bp_file:
            boff, bn, bidos, blast, _bend = ucf_trace.scan_botroute(self.tr_bp_file, self.tr_bp_off)
            self.tr_bp_off = boff
            self.tr_bp_lines += bn
            self.tr_bp_ids |= bidos
            if blast is not None:
                self.tr_bp_last_t = float(blast)
        if size == 0:
            if not game_running(fresh=True):
                self.trace_finish(auto=True)
                return
            self.tr_stat.configure(text="等待进图…（插件已建文件；进图后写第一个样本）")
            self.after(700, self.trace_poll)
            return
        self.trace_live(size)
        if end is not None:
            self.trace_finish(auto=True)
            return
        if not game_running(fresh=True):
            self.trace_finish(auto=True)
            return
        self.after(500, self.trace_poll)

    def trace_live(self, size):
        dur = max(0.0, self.tr_last_t)
        hz = (self.tr_lines - 1) / dur if dur > 0.5 and self.tr_lines > 1 else 0.0
        bp = ""
        if self.tr_bp_file:
            if self.tr_bp_lines:
                bp = " · 路线 %d 条 / %d 只" % (self.tr_bp_lines, len(self.tr_bp_ids))
            elif os.path.exists(self.tr_bp_file):
                bp = " · 路线 0 条"
            else:
                bp = " · 路线日志未出现"
        self.tr_stat.configure(
            text="● 采集中 %02d:%02d · 采集对象：%s · 玩家 %d 样本 · 人机 %d 条%s · "
                 "%.1f KB · 实测 %.1f Hz（档位 %d Hz）"
                 % (int(dur) // 60, int(dur) % 60,
                    ucf_trace.who_label(self.trace.get("who", "player")),
                    self.tr_lines, self.tr_bots, bp, size / 1024.0,
                    hz, self.tr_hz or self.trace["hz"]),
            text_color="#ff9d9d")

    def trace_stop(self):
        if self.tr_state not in ("starting", "running"):
            return
        try:
            write_nav_cmd("trace", "", "", {"act": "stop"})
        except OSError:
            pass
        self.tr_state = "stopping"
        self.tr_btn_stop.configure(state="disabled")
        self.tr_stat.configure(text="正在收尾（插件写 end 行）…", text_color="#9aa0a6")
        self.after(600, self.trace_finish)

    def trace_finish(self, auto=False):
        if self.tr_state in ("idle", "stopped"):
            return
        if self.tr_file:
            try:
                off, n, nb, last, _end = ucf_trace.scan_counts(self.tr_file, self.tr_off)
                self.tr_off = off
                self.tr_lines += n
                self.tr_bots += nb
                if last is not None:
                    self.tr_last_t = float(last.get("t") or 0.0)
            except OSError:
                pass
        if self.tr_bp_file:
            boff, bn, bidos, blast, _bend = ucf_trace.scan_botroute(self.tr_bp_file, self.tr_bp_off)
            self.tr_bp_off = boff
            self.tr_bp_lines += bn
            self.tr_bp_ids |= bidos
            if blast is not None:
                self.tr_bp_last_t = float(blast)
        self.tr_state = "stopped"
        self.tr_btn_start.configure(state="normal")
        self.tr_btn_stop.configure(state="disabled")
        who = ucf_trace.who_label(self.trace.get("who", "player"))
        bp_txt = ""
        if self.tr_bp_file:
            if self.tr_bp_lines:
                bp_txt = ("路线 %d 条 · %d 只人机 · %.1f s（%d Hz）"
                          % (self.tr_bp_lines, len(self.tr_bp_ids),
                             self.tr_bp_last_t, ucf_trace.BOTROUTE_HZ))
            else:
                bp_txt = "没有路线样本"
        if self.tr_lines <= 0:
            bots = getattr(self, "tr_bots", 0)
            if not bots:
                try:
                    bots = int(ucf_trace.summary(self.tr_file).get("bots") or 0)
                except OSError:
                    pass
            if bots or self.tr_bp_lines:
                bits = [("人机 %d 条样本、玩家 0 条" % bots) if bots else "玩家 0 条"]
                if bp_txt:
                    bits.append(bp_txt)
                msg = "已停止：%s（采集对象：%s）" % (" · ".join(bits), who)
                self.tr_stat.configure(text=msg, text_color="#f7cd74")
                self.set_status("轨迹采集停止：" + " · ".join(bits))
                return
            self.tr_stat.configure(
                text="已停止：没有样本（人没进图，或插件不是带 trace 的版本）",
                text_color="#f7cd74")
            self.set_status("轨迹采集停止：没有样本")
            return
        try:
            sm = ucf_trace.summary(self.tr_file)
            txt = ucf_trace.summary_text(sm)
        except OSError:
            txt = "玩家 %d 样本 · 人机 %d 条" % (self.tr_lines, getattr(self, "tr_bots", 0))
        if bp_txt:
            txt += " · " + bp_txt
        head = "已收尾 · " if auto else "已停止 · "
        self.tr_stat.configure(text=head + txt, text_color="#9aa0a6")
        files = os.path.basename(self.tr_file)
        if self.tr_bp_file:
            files += " + " + os.path.basename(self.tr_bp_file)
        self.set_status(head + txt + " → " + files)

    def trace_fail(self, msg):
        self.tr_state = "idle"
        self.tr_btn_start.configure(state="normal")
        self.tr_btn_stop.configure(state="disabled")
        self.tr_stat.configure(text=msg, text_color="#f7cd74")
        self.set_status(msg)

    def trace_show_file(self, path):
        self.tr_file = path or ""
        self.tr_file_lbl.configure(text=os.path.basename(path) if path else "（还没有）")

    def trace_show_bp_file(self, path):
        r"""路线日志那一行：没开路线采集时写「未开」，开着才显示文件名。"""
        self.tr_bp_file = path or ""
        lbl = getattr(self, "tr_bp_file_lbl", None)
        if lbl is None:
            return
        if path:
            lbl.configure(text=os.path.basename(path), text_color="#dce4ee")
        else:
            lbl.configure(text="（未开路线采集）", text_color="#8a8f96")

    def trace_open_dir(self):
        try:
            os.makedirs(ucf_trace.DIR, exist_ok=True)
        except OSError as exc:
            self.set_status("建不了轨迹目录：%s" % exc)
            return
        try:
            os.startfile(ucf_trace.DIR)      # noqa: S606  Windows 专用
        except OSError as exc:
            self.set_status("打不开目录：%s" % exc)
            return
        self.set_status("已打开轨迹目录：%s" % ucf_trace.DIR)


def _newest_ground_samples():
    r"""找最近改过的 ground_samples.txt（dat= 没写 / 文件不在时兜底）。"""
    best, best_t = "", -1.0
    for root, dirs, files in os.walk(PACKS):
        dirs[:] = [d for d in dirs if d not in ("_archive", "_inbox", "bake")]
        if "ground_samples.txt" not in files:
            continue
        p = os.path.join(root, "ground_samples.txt")
        try:
            t = os.path.getmtime(p)
        except OSError:
            continue
        if t > best_t:
            best, best_t = p, t
    return best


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