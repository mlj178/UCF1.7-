#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""「日志采集」页：原始轨迹采集（可加人机寻路路线）。

2026-11-24 目录重构：从 app/控制台.pyw 拆出，方法体原样搬，只换文件位置。
2026-12-13：跟随式可通行性采样整套删除；可走面改由游戏内 F2 补块编辑。
2026-12-13：手动走图采点搬到「路线制作 → 走图」（app/tabs/walk/tab.py），这一页只剩轨迹。
"""


import os
import time
import tkinter as tk

import customtkinter as ctk

from ui.consts import DEV_ITEMS, FONT, FONT_S
from ui.env import ucf_trace
from ui.packs import write_nav_cmd
from ui.util import game_running, save_cfg


class DevTab:
    # ---- 「日志采集」页（2026-11-21 用户要求：单独成页，排在最后）----
    # 只放给开发 / 离线分析用的东西，正常玩图不需要：
    #   原始轨迹采集：逐帧 JSONL，交给 AI 找「跳跃 / 蹲行 / 传送」的识别阈值
    # 2026-12-03：人机蹲跳 / 蹲走搬到「录制」页（见 record/tab.py「人机执行」卡片）。
    # 2026-12-13：手动走图采点搬到「路线制作 → 走图」。
    def build_dev_tab(self, tab):
        r"""控制台「日志采集」页：原始轨迹 + 人机寻路路线采集。"""
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        ctk.CTkLabel(
            body,
            text="给开发 / 离线分析用的入口，正常玩图用不到。\n"
                 "逐帧轨迹（可同时采人机寻路路线）；不改游戏本身，也不影响人机跑图。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(8, 2))
        for key, label, desc, default in DEV_ITEMS:      # 开关已搬走，循环留空
            self.switch_card(body, key, label, desc, default)
        self.init_trace_state()          # 轨迹采集的运行态先备好，卡片里直接用
        self.build_trace_card(body)

    # ---- 日志采集页：原始轨迹采集（2026-11-21 用户要求：原先在录制页，已搬走）----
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
        r"""「日志采集」页的「原始轨迹采集 + 人机寻路路线」卡：档位 / 对象 / 路线开关 / 两份文件名。"""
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
