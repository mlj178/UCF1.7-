#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""「人机路点」页：编辑中 / 成品两档、节点计数、清空、版本对比。

2026-11-24 目录重构：从 app/控制台.pyw 拆出，方法体原样搬，只换文件位置。
"""


import time
import tkinter as tk

import customtkinter as ctk

from ui.consts import CMP_COLOR, CMP_SHORT, CMP_TEXT, FONT_S
from ui.env import ND
from ui.maps import (
    _navmesh_name, find_map_doc, load_maps, load_scene_counts, map_folder, maps_not_listed,
)
from ui.packs import (
    _marker_text, _size_text, draft_present, final_stats, load_packs, pack_dir, pack_manifest,
    pack_summary, pack_target_fp, pack_txt, runtime_fp,
)
from ui.util import _cut, file_sha256


class WaypointTab:
    # ---- 「人机路点」页：SyPB 式现场编辑的控制台入口 ----
    def wp_card(self, parent, title, sub=""):
        box = ctk.CTkFrame(parent, corner_radius=8)
        box.pack(fill="x", padx=10, pady=(8, 0))
        head = ctk.CTkFrame(box, fg_color="transparent")
        head.pack(fill="x", padx=12, pady=(8, 2))
        ctk.CTkLabel(head, text=title, font=("Microsoft YaHei UI", 12, "bold"),
                     anchor="w").pack(side="left")
        if sub:
            ctk.CTkLabel(head, text=sub, font=FONT_S, text_color="#9aa0a6",
                         anchor="e").pack(side="right")
        return box

    @staticmethod
    def map_label(lv, lab, fp=""):
        r"""地图下拉的显示名：纯面图加「· 纯面图」，一眼看出它为什么不能画点。"""
        return ("%s（%s · 纯面图）" % (lab, lv)) if not fp else ("%s（%s）" % (lab, lv))

    def is_face_map(self):
        r"""当前这场图是不是「纯面图」：原生只有可走面、没有 PointGraph（胜利广场 / 死亡擂台）。

        判据就是 load_maps() 给的指纹为空 —— 没有点图就没有指纹，也就没有 <指纹>.txt 草稿。
        """
        lv, _lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        return bool(lv) and not fp

    def wp_var(self, key, default):
        if key in self.vars:
            return self.vars[key]
        var = tk.BooleanVar(value=bool(self.feats.get(key, default)))
        self.vars[key] = var
        return var

    def wp_switch(self, parent, key, label, default):
        var = self.wp_var(key, default)
        sw = ctk.CTkSwitch(parent, text=label, variable=var, font=FONT_S,
                           progress_color="#2f9e44",
                           command=lambda k=key: self.on_toggle(k))
        return sw

    def build_waypoint_tab(self, tab):
        r"""控制台「人机路点」页。

        设计：早期 design/ 下的页签样稿（已归档到 archive/design/）。它不直接改游戏，
        只负责选图/包、写 ucf_mod.json 开关、给运行中的插件发 ucf_navcmd，
        并显示当前图的指纹与原生点/边数。
        """
        # 地图 / 启动档由本页持有；一张图只有一个草稿，不再有包/版本下拉。
        self.maps = load_maps()                 # [(level, 中文名, 指纹)]；纯面图（没有 PointGraph）指纹是空串
        self.map_disp = {self.map_label(lv, lab, fp): (lv, lab, fp) for lv, lab, fp in self.maps}
        pk = self.cfg.get("pack") if isinstance(self.cfg.get("pack"), dict) else {}
        self.pack_on = tk.BooleanVar(value=bool(pk.get("on", False)))
        self.pack_map = str(pk.get("map") or (self.maps[0][0] if self.maps else ""))
        self.wp_scene = load_scene_counts()
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        self.wp_body = body        # 「去人机路点改」跳过来时滚回 ① 卡
        # ① 启动档 + 当前地图（编辑和成品共用一个地图选择）
        box = self.wp_card(body, "启动档", "地图只用于编辑 / 查看")
        self.card_mode = box
        srow = ctk.CTkFrame(box, fg_color="transparent")
        srow.pack(fill="x", padx=12, pady=(6, 0))
        self.seg_mode = ctk.CTkSegmentedButton(
            srow, values=["编辑中（可写）", "成品（只读）"],
            width=470, height=36, dynamic_resizing=False,
            font=("Microsoft YaHei UI", 13, "bold"),
            selected_color="#2f6fdb", selected_hover_color="#255bb4",
            unselected_color="#2a2f36", unselected_hover_color="#343a42",
            command=lambda _v: self.on_page_change())
        self.seg_mode.pack(side="left")
        self.seg_mode.set("编辑中（可写）" if self.pack_on.get() else "成品（只读）")

        mrow = ctk.CTkFrame(box, fg_color="transparent")
        mrow.pack(fill="x", padx=12, pady=(6, 0))
        ctk.CTkLabel(mrow, text="当前地图", font=FONT_S, text_color="#9aa0a6",
                     width=64, anchor="w").pack(side="left", padx=(0, 6))
        self.opt_map = ctk.CTkOptionMenu(
            mrow, values=list(self.map_disp) or ["（没有可测的路点图）"],
            font=FONT_S, width=250,
            command=lambda _v: self.on_pack_change())
        self.opt_map.pack(side="left", padx=(0, 8))
        if self.pack_map:
            for mdisp, (lv, _lab, _fp) in self.map_disp.items():
                if lv == self.pack_map:
                    self.opt_map.set(mdisp)
                    break
        ctk.CTkLabel(mrow, text="草稿和成品都只对这张图", font=FONT_S,
                     text_color="#8a8f96").pack(side="left")

        self.lbl_mode = ctk.CTkLabel(box, text="", font=FONT_S, text_color="#9aa0a6",
                                     anchor="w", justify="left", wraplength=620)
        self.lbl_mode.pack(fill="x", padx=12, pady=(6, 8))

        self.page_holder = ctk.CTkFrame(body, fg_color="transparent")
        self.page_holder.pack(fill="x")
        self.page_edit = ctk.CTkFrame(self.page_holder, fg_color="transparent")
        self.page_final = ctk.CTkFrame(self.page_holder, fg_color="transparent")
        self.page_is_edit = True
        self.build_edit_page(self.page_edit)
        # 2026-11-26 启动加速：「成品」页（含对比表，约 1 s）等第一次切过去再建
        self._final_built = False
        self.show_page("编辑中" if self.pack_on.get() else "成品")

        self.on_pack_change(persist=False)
        self.refresh_wp_status()

    # ---- 「人机路点」页内：编辑中 / 成品 两页 ------------------------------
    # 页内按钮条在 ui/kit.py 的 build_sub_tabs()（2026-11-24 分组时提到共用层）。
    def _ensure_final(self):
        r"""「成品」页按需建：第一次切过去才建（约 1 s，含对比表）。"""
        if getattr(self, "_final_built", False):
            return
        self._final_built = True
        self.build_final_page(self.page_final)

    def show_page(self, which):
        r"""切换「编辑中 / 成品」整页：两档内容各占一块，不再共用一个下拉。"""
        if not str(which).startswith("编辑中"):
            self._ensure_final()
        self.page_is_edit = str(which).startswith("编辑中")
        if self.page_is_edit:
            self.page_final.pack_forget()
            self.page_edit.pack(fill="x")
        else:
            self.page_edit.pack_forget()
            self.page_final.pack(fill="x")
        self.update_mode_hint()
        # 对比表：回到成品页时如果它正开着又脏着，当场补上（否则要等用户点标签）
        if (not self.page_is_edit and getattr(self, "_cmp_dirty", False)
                and str(getattr(self, "_final_tab", "")).startswith("草稿")):
            self.refresh_compare(force=True)

    def update_mode_hint(self):
        r"""启动档下面那行话：这一页在做什么、启动会用哪一档。"""
        if not hasattr(self, "lbl_mode"):
            return
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        where = lab or lv or "这张图"
        if self.is_face_map() and not self.draft_exists():
            self.lbl_mode.configure(
                text=("%s 是纯面图：原生只有可走面 %s，没有 PointGraph（A* 里连点图对象都没有）。"
                      "点「开始编辑这张图」建空白草稿后，插件进图会现场补一张 0 点的点图，"
                      "grow 时再把可走面摘掉 —— 人机只走你画的点（和飓风危城一样）。"
                      % (where, _navmesh_name(lv))),
                text_color="#f7cd74")
            return
        if getattr(self, "page_is_edit", True):
            if self.draft_exists():
                man = self.draft_manifest()
                mode = self.draft_kind_text() or "增量"
                nd, ed = self.draft_counts()
                txt = ("编辑中：%s · %s · 创建 %s · %d 点 / %d 边；"
                       "进游戏 F2 改完点「发布这张图到成品」。" % (
                           man.get("name") or where, mode,
                           (man.get("created") or "-")[:10], nd, ed))
            else:
                txt = ("编辑中（可写）：%s 还没有草稿。点「开始编辑这张图」，"
                       "从成品继续 / 空白地图 / 原版+新增 三选一。" % where)
        else:
            st = final_stats() if "final_stats" in globals() else {"n": 0}
            if st.get("n"):
                txt = ("成品（只读）：当前已发布 %d 张图（每图一份，没有版本）。"
                       "启动成品 = 这些图一起加载，其余图走原生。" % st["n"])
            else:
                txt = "成品：还没有发布任何图。先去「编辑中」做好，再点「发布这张图到成品」。"
        self.lbl_mode.configure(text=txt)

    def on_page_change(self):
        r"""启动档切换：整页换掉，并记住这次启动用哪一档（写进 ucf_mod.json）。"""
        self.show_page(self.seg_mode.get())
        self.on_pack_change(persist=False)
        self.persist("启动档")

    def missing_maps_hint(self):
        r"""地图下拉下面那行灰字：为什么少了几张图（不说清楚，看起来就像数据丢了）。"""
        miss = maps_not_listed([lv for lv, _lab, _fp in self.maps])
        if not miss:
            return ""
        face = [m for m in miss if m[3]]       # 有可走面、没路点图 = 纯面图
        todo = [m for m in miss if not m[3]]   # 连可走面都没落盘
        bits = []
        if face:
            name = "、".join("%02d %s（%s）" % (int(no), cn, lv)
                              for no, lv, cn, _f in face)
            nm = " / ".join(_navmesh_name(lv) for _no, lv, _cn, _f in face)
            bits.append("%s只有可走面 %s：场景里原生没有 PointGraph（0 个路点），"
                        "导不出 map.json 和指纹，人机走三角网、改点图对它无效"
                        % (name, nm))
        if todo:
            name = "、".join("%02d %s（%s）" % (int(no), cn, lv)
                              for no, lv, cn, _f in todo)
            bits.append("%s 还没采集到路点图" % name)
        return ("下拉里只有 %d 张有路点图的图；" % len(self.maps)) + "；".join(bits) + "。"

    def build_edit_page(self, page):
        r"""「编辑中」页：本图草稿 + 发布到成品（一张图只有一个草稿）。"""
        frames, show = self.build_sub_tabs(page, ["本图草稿", "发布到成品", "全部图"])
        self.page_edit_tabs = show

        # 2026-12-03：现场编辑开关从页面顶部下沉到这里，只留编辑时真正要动的两个。
        # 路点 / 边显示、可走面线框归「可视化」页，这里不再放第二份（两处入口会不同步）。
        box = self.wp_card(frames["本图草稿"], "现场编辑", "配置写 ucf_mod.json")
        srow = ctk.CTkFrame(box, fg_color="transparent")
        srow.pack(fill="x", padx=12, pady=(4, 0))
        self.wp_switch(srow, "wp_menu", "编辑菜单（F2 / 长按 T）", True).pack(
            side="left", padx=(0, 20))
        self.wp_switch(srow, "wp_autoground", "加点自动落地", True).pack(side="left")
        ctk.CTkLabel(
            box,
            text="改完存进 ucf_mod.json；游戏开着时要重启才生效。"
                 "路点 / 边显示、可走面线框在「可视化」页。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(2, 8))

        box = self.wp_card(frames["本图草稿"], "本图草稿", "一张图只有一个；可写")
        self.card_pick = box
        self.lbl_draft = ctk.CTkLabel(box, text="", font=("Microsoft YaHei UI", 12, "bold"),
                                      anchor="w", justify="left", wraplength=620)
        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(2, 0))
        self.btn_start_draft = ctk.CTkButton(
            row, text="开始编辑这张图", width=120, height=28, font=FONT_S,
            fg_color="#2f6fdb", hover_color="#255bb4",
            command=self.start_or_open_draft)
        self.btn_start_draft.pack(side="left", padx=(0, 6))
        self.btn_open_draft = ctk.CTkButton(
            row, text="打开草稿目录", width=96, height=28, font=FONT_S,
            fg_color="#3a3f47", hover_color="#4a5058", command=self.open_packs_dir)
        self.btn_open_draft.pack(side="left")
        ctk.CTkLabel(row, text="→ <指纹>.txt · markers.txt · navmesh.bin · navedit.txt", font=FONT_S,
                     text_color="#8a8f96", anchor="w").pack(side="left", padx=(8, 0))
        # 危险操作贴右边，和「重置」隔开：重置=清内容（草稿还在）；
        # 清理这张图… = 弹窗，五类一次勾选。
        self.btn_clean_map = ctk.CTkButton(
            row, text="清理这张图…", width=104, height=28, font=FONT_S,
            fg_color="#8a1c1c", hover_color="#a32424", command=self.clean_map)
        self.btn_clean_map.pack(side="right")
        # 旧截图脚本 / 自检还在按这个名字找按钮，别名先留着
        self.btn_delete_draft = self.btn_clean_map

        # 单项清理：五类各一个按钮，按钮下一行写清这一类里是什么、删了会怎样
        ctk.CTkLabel(box, text="单项清理（只动这一类，其余原样；删掉的文件先进 archive\\ 回收站）",
                     font=FONT_S, text_color="#8a8f96", anchor="w",
                     justify="left", wraplength=620).pack(fill="x", padx=12, pady=(10, 0))
        grid = ctk.CTkFrame(box, fg_color="transparent")
        grid.pack(fill="x", padx=8)
        grid.grid_columnconfigure(0, weight=1, uniform="clean")
        grid.grid_columnconfigure(1, weight=1, uniform="clean")

        def clean_cell(r, c, text, color, hover, cmd, attr, count_text, desc, span=1):
            cell = ctk.CTkFrame(grid, corner_radius=7, fg_color="#262626",
                                border_width=1, border_color="#333")
            cell.grid(row=r, column=c, columnspan=span, sticky="nsew", padx=4, pady=3)
            btn = ctk.CTkButton(cell, text=text, width=132, height=28, font=FONT_S,
                                fg_color=color, hover_color=hover, command=cmd)
            btn.pack(anchor="w", padx=10, pady=(8, 2))
            cnt = ctk.CTkLabel(cell, text=count_text, font=FONT_S, text_color="#c9d1d9",
                               anchor="w", justify="left", wraplength=410)
            cnt.pack(fill="x", padx=10)
            ctk.CTkLabel(cell, text=desc, font=("Microsoft YaHei UI", 11),
                         text_color="#8a8f96", anchor="w", justify="left",
                         wraplength=410).pack(fill="x", padx=10, pady=(2, 8))
            setattr(self, attr, btn)
            return cnt

        self.lbl_clean_draft = clean_cell(
            0, 0, "清理路点草稿", "#8a1c1c", "#a32424", self.clean_draft, "btn_clean_draft",
            "—",
            "点 / 边 / 跳链的改动，连录制、调参备份；草稿元数据一起走，"
            "删完这张图回到「还没有草稿」。")
        self.lbl_clean_meta = clean_cell(
            0, 1, "清理草稿元数据", "#8a4b1e", "#a55d26", self.clean_meta, "btn_clean_meta",
            "—",
            "manifest.json（建法 / 指纹 / 创建时间）+ nogen.txt（空图标记）+ _建法-*.txt（建法标记）。"
            "只删这些，路线文件还留着。")
        self.lbl_markers = clean_cell(
            1, 0, "清理本图标记", "#4a3a1f", "#5c4826", self.clear_markers, "btn_clean_markers",
            "本图标记：无",
            "守卫区 / 守卫点 / 蹲守点 / 标签 / 出生点，外加守卫区视野、逃跑点、红蓝箱；"
            "成品目录那份标记一起清。")
        self.lbl_clean_navmesh = clean_cell(
            1, 1, "清理可走面", "#24506b", "#2d6285", self.clean_navmesh_btn, "btn_clean_navmesh",
            "—",
            "面图 edit\\output\\navmesh.bin + 补块 edit\\output\\navedit.txt（含备份；挖面已经直接改 bin）；"
            "删掉先归档，再把 native\\navmesh.bin 复制回来退回原生。")
        self.lbl_misc = clean_cell(
            2, 0, "清理其他残留", "#3d4d6b", "#4a5f85", self.clean_misc_btn, "btn_clean_misc",
            "—",
            "合并归档 _backup\\bake\\、走图采样 input\\walk_graph、备份 _backup\\；"
            "草稿 / 可走面 / 标记原件都不动。")
        self.lbl_finalize = clean_cell(
            3, 0, "合并补块并归档（定稿）", "#1f5a3a", "#276b47", self.finalize_navmesh_btn,
            "btn_finalize_navmesh",
            "—",
            "定稿用：把 edit\\output\\navedit.txt 的补块焊进 edit\\output\\navmesh.bin，再把 navedit 挪进 "
            "archive\\navmesh_trash\\；分发只带 bin，合并前自动备份旧 bin。", span=2)
        # 旧名兼容（自检 / 截图脚本按 btn_clear_markers 找）
        self.btn_clear_markers = self.btn_clean_markers
        # 详细状态在顶部「编辑中：…」那行；卡片里只留按钮，窗口矮时不会把按钮挤到下面。

        hint = self.missing_maps_hint()
        if hint:
            ctk.CTkLabel(box, text=hint, font=FONT_S, text_color="#8a8f96",
                         anchor="w", justify="left",
                         wraplength=620).pack(fill="x", padx=12, pady=(4, 0))

        self.wp_meta = ctk.CTkLabel(box, text="", font=("Consolas", 11),
                                    text_color="#9aa0a6", anchor="w",
                                    justify="left", wraplength=620)
        self.wp_meta.pack(fill="x", padx=12, pady=(6, 0))
        ctk.CTkLabel(
            box,
            text="草稿目录：data\\maps\\<序号_场景名中文名>\\edit\\：output\\ 游戏读、input\\ 原料、_backup\\ 备份。\n"
                 "两种底图：空白地图（grow，原生点全禁用、从 0 画）/ 原版基础 + 新增（keep，原版路线照常走；"
                 "可删点、移点、加点）。\n"
                 "建法也写进 edit\\_建法-*.txt 的文件名（_建法-空白地图(grow) / _建法-原版加新增(keep) / "
                 "_建法-增量(inc)），"
                 "在资源管理器里看文件名就知道，不用点开 manifest.json。\n"
                 "「单项清理」五个按钮各清一类，删前弹确认框。\n"
                 "「清理这张图…」是弹窗，五类一次勾选，也可以只清其中几类。\n"
                 "用户自己复制出来的「edit - 副本」一类目录不算残留，页面不扫也不清。\n"
                 "删掉的都进 archive\\<类>_trash\\，误清能挪回；点图 map.json 和成品 final\\ 不动。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(2, 6))
        ctk.CTkLabel(
            box,
            text=("进游戏现场编辑：F2 打开路点菜单（长按 T 备用）；1-9 直选，小键盘 8/2 上下、5 确认、0 返回。\n"
                  "菜单打开时 W/A/S/D/空格仍可移动；选完 A 可走到 B 再按小键盘 5 连边。\n"
                  "按 F2 / 小键盘前先点一下游戏画面，让游戏窗口拿到焦点（控制台在前台时游戏收不到键）。\n"
                  "空白底图=原生点全禁用；必须整图连通：孤立点、出生点、蹲守标记都可能让 Bot 取不到路。"),
            font=("Consolas", 11), text_color="#8a8f96", anchor="w",
            justify="left", wraplength=620).pack(fill="x", padx=12, pady=(0, 10))

        box = self.wp_card(frames["发布到成品"], "发布这张图", "编辑中 → 成品（只读）")
        ctk.CTkLabel(
            box,
            text="发布 = 把本图 edit\\output\\ 里的 <指纹>.txt、可走面 navmesh.bin、补块 navedit.txt、"
                 "标记 markers.txt 一起复制到 final\\（没有的文件跳过）。\n"
                 "成品里同图那份会被覆盖；覆盖前旧文件自动进 archive\\final_prev\\（每图最近 5 份，界面不出现）。\n"
                 "成品文件自动只读；发完切到「成品」页，开始游戏就是它。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(6, 4))
        self.lbl_publish = ctk.CTkLabel(box, text="", font=FONT_S, text_color="#8a8f96",
                                        anchor="w", justify="left", wraplength=620)
        self.lbl_publish.pack(fill="x", padx=12, pady=(0, 4))
        prow = ctk.CTkFrame(box, fg_color="transparent")
        prow.pack(fill="x", padx=12, pady=(2, 10))
        self.btn_promote = ctk.CTkButton(
            prow, text="发布这张图到成品", font=FONT_S, height=30,
            fg_color="#2f9e44", hover_color="#37b24d", command=self.do_promote)
        self.btn_promote.pack(side="left")
        ctk.CTkLabel(prow, text="成品目录 final\\（每张图一份）",
                     font=FONT_S, text_color="#9aa0a6").pack(side="left", padx=(10, 0))
        # 目录搬过、控制台又没重启时，草稿状态可能是旧的；这个按钮当场重算一次
        ctk.CTkButton(prow, text="重算状态", width=80, height=28, font=FONT_S,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=self.refresh_draft_panel).pack(side="right")

        self.build_map_overview(frames["全部图"])

    def build_map_overview(self, parent):
        r"""「全部图」子页：11 张图一屏，建法 / 改动 / 成品 / 更新时间，点一行切过去。

        这一页和 edit\_建法-*.txt 是同一份信息的两个出口：控制台里看全部，
        资源管理器里看单张图（文件名就写着建法）。
        """
        box = self.wp_card(parent, "全部图", "点一行 = 选到那张图")
        ctk.CTkLabel(
            box,
            text=("建法同时写在 edit\\_建法-*.txt 的文件名里（_建法-空白地图(grow) / "
                  "_建法-原版加新增(keep) / _建法-增量(inc)），资源管理器里不用点开文件。\n"
                  "空白地图 = 原生点全禁用，从 0 画；原版 + 新增 = 原生点保留，只追加 / 删 / 移。"),
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(2, 4))
        self.ov_rows = {}
        holder = ctk.CTkFrame(box, fg_color="transparent")
        holder.pack(fill="x", padx=8, pady=(2, 6))
        for lv, _lab, _fp in sorted(self.maps, key=lambda m: map_folder(m[0], m[2])):
            btn = ctk.CTkButton(holder, text="", height=26, font=FONT_S,
                                anchor="w", fg_color="transparent", hover_color="#2e2e2e",
                                border_width=1, border_color="#3a3f47", corner_radius=6,
                                command=lambda l=lv: self.pick_map(l))
            btn.pack(fill="x", padx=4, pady=1)
            self.ov_rows[lv] = btn
        self.refresh_map_overview()

    def refresh_map_overview(self):
        r"""「全部图」那一列数字：每张图的建法、改动数、成品、更新时间。"""
        if not getattr(self, "ov_rows", None):
            return
        cur_lv = ""
        try:
            cur_lv = self.current_map()[0]
        except Exception:                 # noqa: BLE001  自检 / 半初始化时没有 opt_map
            pass
        fmap = (final_stats() or {}).get("maps") or {}
        for lv, lab, fp in self.maps:
            btn = self.ov_rows.get(lv)
            if btn is None:
                continue
            folder = map_folder(lv, fp)
            man = pack_manifest(folder)
            if draft_present(folder):
                kind = ND.draft_kind(pack_dir(folder))
                kind_text = {"grow": "空白地图", "keep": "原版 + 新增"}.get(kind, "增量")
                summ = pack_summary(folder, pack_target_fp(folder))
                ops = "%d 点 / %d 边" % (summ["nadd"] + summ["ndel"],
                                         summ["eadd"] + summ["edel"])
                color = {"grow": "#9cc3ff", "keep": "#f7cd74"}.get(kind, "#c9d1d9")
            else:
                kind_text, ops, color = "无草稿", "—", "#8a8f96"
            fmeta = fmap.get(fp or runtime_fp(lv, fp)) or {}
            fin = ("成品 " + str(fmeta.get("published") or "")[:10]) if fmeta else "未发"
            upd = str(man.get("updated") or man.get("created") or "")
            upd = upd[5:16] if upd else "—"
            no = folder.split("_", 1)[0] if folder else ""
            btn.configure(
                text="%s%s  %s · %s · %s · %s · %s" % (
                    "▶ " if lv == cur_lv else "   ", no, lab, kind_text, ops, fin, upd),
                text_color=color,
                fg_color="#2a2f36" if lv == cur_lv else "transparent")

    def pick_map(self, lv):
        r"""「全部图」点一行：把地图下拉切到那张图，其余状态跟着刷。"""
        for disp, (l, _lab, _fp) in self.map_disp.items():
            if l == lv:
                self.opt_map.set(disp)
                break
        self.on_pack_change()

    def build_final_page(self, page):
        self._final_built = True
        r"""「成品」页：当前图已发布状态 + 草稿↔成品对比（没有版本下拉）。"""
        frames, show = self.build_sub_tabs(page, ["成品", "草稿 ↔ 成品"])
        self._final_tab = "成品"

        def final_tabs(name):
            r"""切成品页标签；切到对比时把之前攒下的刷新补上。"""
            self._final_tab = name
            show(name)
            if name.startswith("草稿") and getattr(self, "_cmp_dirty", False):
                self.refresh_compare(force=True)

        self.page_final_tabs = final_tabs

        box = self.wp_card(frames["成品"], "成品（已发布）", "每张图一份，只读")
        self.lbl_final = ctk.CTkLabel(box, text="", font=("Consolas", 11),
                                      text_color="#9aa0a6", anchor="w",
                                      justify="left", wraplength=620)
        self.lbl_final.pack(fill="x", padx=12, pady=(6, 4))
        self.lbl_final_all = ctk.CTkLabel(box, text="", font=FONT_S, text_color="#8a8f96",
                                          anchor="w", justify="left", wraplength=620)
        self.lbl_final_all.pack(fill="x", padx=12, pady=(0, 4))
        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(2, 4))
        ctk.CTkButton(row, text="打开成品目录", width=110, height=28, font=FONT_S,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=self.open_final_dir).pack(side="left", padx=(0, 6))
        ctk.CTkLabel(row, text="→ final\\<指纹>.txt · navmesh.bin", font=FONT_S,
                     text_color="#8a8f96", anchor="w").pack(side="left", padx=(0, 8))
        self.btn_revoke_final = ctk.CTkButton(
            row, text="撤销这张图的发布", width=130, height=28, font=FONT_S,
            fg_color="#8a1c1c", hover_color="#a32424", command=self.revoke_final)
        self.btn_revoke_final.pack(side="left")
        ctk.CTkLabel(
            box,
            text="成品只读：游戏里改得动，但存不进去（文件带只读属性）。\n"
                 "一张图只有一份成品；发布新草稿会覆盖同图那份，旧文件自动进 archive\\final_prev\\（最近 5 份）。\n"
                 "启动成品 = 所有已发布图一起加载（UCF_PACK_DIR=data\\maps + UCF_NAV_SEARCH=1 + UCF_NAV_SUB=final），其余图走原生。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=620).pack(fill="x", padx=12, pady=(2, 8))
        self.refresh_final_combo()

        self.build_compare_card(frames["草稿 ↔ 成品"])

    # ---- 用户身份：「成品」页（只读）------------------------------------
    def build_user_final_tab(self, tab):
        r"""用户身份「成品」页：只看已发布路线，不给发布 / 撤销 / 对比入口。

        用户拿到的是「地图 + 成品」，没有草稿；这一页只回答两件事：
        成品里有哪些图、开始游戏会不会加载它们。
        """
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        box = self.wp_card(body, "成品路线", "只读 · 开始游戏时自动加载")
        self.lbl_user_final = ctk.CTkLabel(
            box, text="", font=("Microsoft YaHei UI", 12, "bold"),
            anchor="w", justify="left", wraplength=650)
        self.lbl_user_final.pack(fill="x", padx=12, pady=(6, 2))
        self.lbl_user_final_note = ctk.CTkLabel(
            box, text="", font=FONT_S, text_color="#9aa0a6",
            anchor="w", justify="left", wraplength=650)
        self.lbl_user_final_note.pack(fill="x", padx=12, pady=(0, 6))
        row = ctk.CTkFrame(box, fg_color="transparent")
        row.pack(fill="x", padx=12, pady=(2, 4))
        ctk.CTkButton(row, text="刷新", width=64, height=28, font=FONT_S,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=self.refresh_user_final).pack(side="left")
        ctk.CTkButton(row, text="打开成品目录", width=110, height=28, font=FONT_S,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=self.open_final_dir).pack(side="left", padx=(6, 0))
        ctk.CTkLabel(row, text="→ final\\<指纹>.txt · navmesh.bin", font=FONT_S,
                     text_color="#8a8f96", anchor="w").pack(side="left", padx=(8, 0))
        self.user_final_list = ctk.CTkFrame(box, fg_color="transparent")
        self.user_final_list.pack(fill="x", padx=12, pady=(4, 8))
        ctk.CTkLabel(
            box,
            text="成品是只读的：游戏里改得动，但存不进去。\n"
                 "这里只列出已经发布的路线；没有列出的图走原版路线。\n"
                 "底部「开始游戏 · 成品」一次加载全部已发布图。",
            font=FONT_S, text_color="#9aa0a6", anchor="w", justify="left",
            wraplength=650).pack(fill="x", padx=12, pady=(2, 8))
        self.refresh_user_final()

    def refresh_user_final(self):
        r"""用户「成品」页：统计 + 每张图一行；没有成品时直接说清楚。"""
        lst = getattr(self, "user_final_list", None)
        if lst is None:
            return
        try:
            st = final_stats()
        except Exception as exc:                     # noqa: BLE001
            self.lbl_user_final.configure(text="成品读不了：%s" % exc, text_color="#e03131")
            return
        for w in lst.winfo_children():
            w.destroy()
        meta = st.get("maps") or {}
        if not meta:
            self.lbl_user_final.configure(text="成品里还没有路线。", text_color="#f7cd74")
            self.lbl_user_final_note.configure(
                text="开始游戏会走原版；等发布者更新成品包后再打开这一页。",
                text_color="#9aa0a6")
            self.refresh_game_button()
            return
        total_n = sum(int(m.get("node") or 0) for m in meta.values())
        total_e = sum(int(m.get("edge") or 0) for m in meta.values())
        latest = str(st.get("latest") or "-")[:16]
        self.lbl_user_final.configure(
            text="已发布 %d 张图 · %d 点 / %d 边 · 最近 %s" % (
                len(meta), total_n, total_e, latest),
            text_color="#8ab4f8")
        self.lbl_user_final_note.configure(
            text="开始游戏时自动加载这些图；没有列出的图走原版路线。",
            text_color="#9aa0a6")
        head = ctk.CTkFrame(lst, fg_color="#2b3138", corner_radius=4)
        head.pack(fill="x", pady=(0, 1))
        for text, width in (("地图", 240), ("点数 / 边数", 120),
                            ("发布时间", 140), ("sha", 90)):
            ctk.CTkLabel(head, text=text, width=width, anchor="w",
                         font=("Microsoft YaHei UI", 11, "bold"),
                         text_color="#c9cdd2").pack(side="left", padx=8, pady=5)
        for idx, (fp, m) in enumerate(sorted(meta.items(), key=lambda kv: (
                str(kv[1].get("level") or ""), str(kv[1].get("label") or ""), kv[0]))):
            bg = "#262626" if idx % 2 == 0 else "#1f1f1f"
            row = ctk.CTkFrame(lst, fg_color=bg, corner_radius=0)
            row.pack(fill="x", pady=(0, 1))
            label = str(m.get("label") or m.get("level") or fp)
            level = str(m.get("level") or "")
            sub = ("%s · %s" % (label, level)) if level and level != label else label
            ctk.CTkLabel(row, text=_cut(sub, 34), width=240, anchor="w",
                         font=("Microsoft YaHei UI", 11, "bold"),
                         text_color="#e6e6e6").pack(side="left", padx=8, pady=4)
            ctk.CTkLabel(row, text="%d / %d" % (
                int(m.get("node") or 0), int(m.get("edge") or 0)),
                width=120, anchor="w", font=("Consolas", 10),
                text_color="#c9cdd2").pack(side="left", padx=8, pady=4)
            when = str(m.get("published") or m.get("mtime") or "-")[:16]
            ctk.CTkLabel(row, text=when, width=140, anchor="w",
                         font=("Consolas", 10),
                         text_color="#868e96").pack(side="left", padx=8, pady=4)
            sha = str(m.get("sha256") or "-")[:8]
            ctk.CTkLabel(row, text=sha, width=90, anchor="w",
                         font=("Consolas", 10),
                         text_color="#868e96").pack(side="left", padx=8, pady=4)
        self.refresh_game_button()

    def refresh_wp_tab(self):
        if not hasattr(self, "wp_meta"):
            return
        self.refresh_wp_status()

    # ---- 版本对比面板：编辑中的每个包 ↔ 选中的成品版本（颜色 = 状态）------
    # ---- 版本对比表：编辑中 ↔ 成品 左右并排，最后一列给结论（2026-11-21 改成表格）
    def build_compare_card(self, parent):
        r"""成品页「版本对比」：一张表，左边编辑中、右边成品，最后一列结论。"""
        box = self.wp_card(parent, "草稿 ↔ 成品",
                           "sha256 相同 = 同一个文件，玩起来一样")
        head = ctk.CTkFrame(box, fg_color="transparent")
        head.pack(fill="x", padx=12, pady=(4, 0))
        self.lbl_cmp = ctk.CTkLabel(head, text="", font=FONT_S, text_color="#9aa0a6",
                                    anchor="w", justify="left", wraplength=430)
        self.lbl_cmp.pack(side="left")
        ctk.CTkButton(head, text="刷新", width=56, height=26, font=FONT_S,
                      fg_color="#3a3f47", hover_color="#4a5058",
                      command=self.refresh_compare).pack(side="right")
        self.cmp_body = ctk.CTkFrame(box, fg_color="#3a3f47", corner_radius=6)
        self.cmp_body.pack(fill="x", padx=10, pady=(6, 2))
        leg = ctk.CTkFrame(box, fg_color="transparent")
        leg.pack(fill="x", padx=12, pady=(2, 8))
        for key in ("same", "diff", "only_pack", "only_final", "fp_bad"):
            ctk.CTkLabel(leg, text=CMP_TEXT[key], font=("Consolas", 11),
                         text_color=CMP_COLOR[key]).pack(side="left", padx=(0, 10))
        self._cmp_dirty = True
        self.refresh_compare(force=True)

    def compare_groups(self):
        r"""[(fp, 左=编辑中, 右=成品条目, 状态)]：每张有草稿的图一组，外加只在成品的图。"""
        fmaps = dict(final_stats().get("maps") or {})
        known = {fp: (lv, lab) for lv, lab, fp in self.maps if fp}
        for lv, lab, fp0 in self.maps:          # 纯面图：草稿文件名/成品都是运行期指纹 n0-…
            if not fp0:
                known[runtime_fp(lv, fp0)] = (lv, lab)
        rows, used = [], set()
        for pid in load_packs():
            fp = pack_target_fp(pid)
            p = pack_txt(pid, fp)
            if not p:
                continue
            summ = pack_summary(pid, fp)
            mtime = "-"
            if summ.get("mtime"):
                mtime = time.strftime("%Y-%m-%d %H:%M", time.localtime(summ["mtime"]))
            raw_name = self.folder_label(pid) if hasattr(self, "folder_label") else pid
            left = {"name": raw_name, "fp": fp,
                    "mtime": mtime, "node": summ.get("nadd", 0) + summ.get("ndel", 0),
                    "edge": summ.get("eadd", 0) + summ.get("edel", 0),
                    "sha": file_sha256(p)}
            right = fmaps.get(fp)
            used.add(fp)
            if fp not in known:
                st = "fp_bad"
            elif not right:
                st = "only_pack"
            elif right.get("sha256") and right["sha256"] == left["sha"]:
                st = "same"
            else:
                st = "diff"
            rows.append((fp, left, right, st))
        for fp, m in sorted(fmaps.items()):
            if fp not in used:
                rows.append((fp, None, m, "only_final"))
        return known, rows

    # ---- 对比表的小零件 ---------------------------------------------------
    def _cmp_cell(self, row, col, fg):
        r"""一个格子：靠 1px 缝隙当网格线（父框底色 #3a3f47）。"""
        cell = ctk.CTkFrame(self.cmp_body, corner_radius=0, fg_color=fg)
        cell.grid(row=row, column=col, sticky="nsew",
                  padx=(0, 0 if col == 3 else 1), pady=(0, 1))
        return cell

    def _cmp_side(self, row, col, fg, meta, missing):
        r"""左/右半边的一格：第一行包名，第二行 时间 · 点/边 · sha。"""
        cell = self._cmp_cell(row, col, fg)
        if not meta:
            ctk.CTkLabel(cell, text="—", font=("Consolas", 11),
                         text_color="#6c7278", anchor="w").pack(fill="x", padx=8, pady=(4, 0))
            ctk.CTkLabel(cell, text=missing, font=("Microsoft YaHei UI", 10),
                         text_color="#6c7278", anchor="w").pack(fill="x", padx=8, pady=(0, 4))
            return
        name = str(meta.get("name") or meta.get("from_pack") or "-").split("/")[-1]
        when = str(meta.get("mtime") or meta.get("published") or "-")
        if len(when) >= 16 and when[:4].isdigit():
            when = when[5:16]
        node = int(meta.get("node") or 0)
        edge = int(meta.get("edge") or 0)
        sha = str(meta.get("sha256") or meta.get("sha") or "-")[:8]
        ctk.CTkLabel(cell, text=_cut(name, 30), font=("Consolas", 11),
                     text_color="#e6e6e6", anchor="w").pack(fill="x", padx=8, pady=(4, 0))
        ctk.CTkLabel(cell, text="%s · %d/%d · %s" % (when, node, edge, sha),
                     font=("Consolas", 10), text_color="#868e96",
                     anchor="w").pack(fill="x", padx=8, pady=(0, 4))

    def refresh_compare(self, force=False):
        r"""重建对比表（切包 / 换成品版本 / 发布完都会调）。

        表在别的页签/别的页时只记一笔（_cmp_dirty），等它真被看见再画，
        免得每次切档都白建 20 个控件。
        """
        if not hasattr(self, "cmp_body"):
            return
        if not force and not self.cmp_body.winfo_ismapped():
            self._cmp_dirty = True
            return
        self._cmp_dirty = False
        try:
            for w in self.cmp_body.winfo_children():
                w.destroy()
            known, rows = self.compare_groups()
        except Exception as exc:                     # noqa: BLE001
            self.lbl_cmp.configure(text="对比读不了：%s" % exc, text_color="#e03131")
            return
        cnt = {}
        for _fp, _l, _r, st in rows:
            cnt[st] = cnt.get(st, 0) + 1
        if not rows:
            self.lbl_cmp.configure(text="还没有草稿，成品里也没有图 —— 没得比。",
                                   text_color="#f59f00")
        else:
            self.lbl_cmp.configure(
                text="%d 组：%s" % (
                    len(rows),
                    " · ".join("%s %d" % (CMP_TEXT[k], cnt[k])
                               for k in ("same", "diff", "only_pack", "only_final", "fp_bad")
                               if cnt.get(k))),
                text_color="#9aa0a6")
        if not rows:
            ctk.CTkLabel(self.cmp_body, text="还没有草稿，成品里也没有图 —— 没得比。",
                         font=FONT_S, text_color="#868e96", anchor="w").grid(
                row=0, column=0, columnspan=4, sticky="w", padx=10, pady=8)
            return
        # 列宽：地图 / 编辑中 / 成品 / 结论
        self.cmp_body.grid_columnconfigure(0, minsize=104, weight=0)
        self.cmp_body.grid_columnconfigure(1, minsize=240, weight=1)
        self.cmp_body.grid_columnconfigure(2, minsize=240, weight=1)
        self.cmp_body.grid_columnconfigure(3, minsize=96, weight=0)
        for col, text in enumerate(("地图", "编辑中（packs）", "成品", "结论")):
            cell = self._cmp_cell(0, col, "#2b3138")
            ctk.CTkLabel(cell, text=text, font=("Microsoft YaHei UI", 11, "bold"),
                         text_color="#c9cdd2", anchor="w").pack(
                fill="x", padx=8, pady=(6, 0) if col == 2 else 6)

        for idx, (fp, left, right, st) in enumerate(rows[:14]):
            bg = "#262626" if idx % 2 == 0 else "#1f1f1f"
            lv, lab = known.get(fp, ("", ""))
            if not lab and right:
                lab = str(right.get("label") or "")
                lv = lv or str(right.get("level") or "")
            cell = self._cmp_cell(idx + 1, 0, bg)
            ctk.CTkLabel(cell, text=lab or "未知地图",
                         font=("Microsoft YaHei UI", 11, "bold"),
                         text_color="#e6e6e6", anchor="w").pack(fill="x", padx=8, pady=(4, 0))
            ctk.CTkLabel(cell, text=lv or "-", font=("Consolas", 10),
                         text_color="#868e96", anchor="w").pack(fill="x", padx=8, pady=(0, 4))
            self._cmp_side(idx + 1, 1, bg, left, "没有这个草稿")
            self._cmp_side(idx + 1, 2, bg, right,
                           "草稿作废，没发布过" if st == "fp_bad" else "还没发布")
            cell = self._cmp_cell(idx + 1, 3, bg)
            ctk.CTkLabel(cell, text=CMP_SHORT.get(st, st),
                         font=("Microsoft YaHei UI", 11, "bold"),
                         text_color=CMP_COLOR.get(st, "#868e96"),
                         anchor="w").pack(fill="x", padx=8, pady=(12, 0))
        if len(rows) > 14:
            ctk.CTkLabel(self.cmp_body, text="…还有 %d 组没显示" % (len(rows) - 14),
                         font=FONT_S, text_color="#868e96",
                         anchor="w").grid(row=15, column=0, columnspan=4,
                                          sticky="w", padx=10, pady=6)

    def refresh_wp_status(self):
        if not hasattr(self, "wp_meta"):
            return
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        if not fp:
            has = self.draft_exists()
            self.wp_meta.configure(
                text="指纹 %s · 纯面图（原生没有 PointGraph，只有可走面 %s）· %s"
                     % (runtime_fp(lv, fp) if has else "—", _navmesh_name(lv),
                        "草稿有：插件进图补一张 0 点图再套草稿" if has else "草稿无"))
            self.refresh_draft_panel()
            return
        doc, _path = find_map_doc(fp)
        counts = (doc or {}).get("counts") or {}
        nodes = int(counts.get("nodes") or 0)
        edges = int(counts.get("edges") or 0)
        has_draft = self.draft_exists()
        fmap = (final_stats().get("maps") or {}).get(fp) or {}
        self.wp_meta.configure(
            text="指纹 %s · 原生 %d 点 / %d 边 · %s · %s" % (
                fp or "—", nodes, edges,
                "草稿有" if has_draft else "草稿无",
                ("成品已发布 %s" % (fmap.get("published") or "")[:16]) if fmap else "成品未发布"))
        self.refresh_draft_panel()

    def draft_kind_text(self):
        r"""当前草稿的建法文字：空白地图 / 原版 + 新增 / 增量。

        和 edit\_建法-*.txt、「全部图」读同一套判断（navdata.draft_kind）：
        manifest 优先，没有 manifest 就看草稿头那一行。没有草稿返回空串。
        """
        folder = self.current_folder() if hasattr(self, "opt_map") else ""
        if not folder or not self.draft_exists():
            return ""
        kind = ND.draft_kind(self.draft_dir())
        return {"grow": "空白地图", "keep": "原版 + 新增"}.get(kind, "增量")

    def refresh_draft_panel(self):
        r"""本图草稿状态：名称/建法/改动数/创建日期，按钮跟着有/无草稿变。"""
        if not hasattr(self, "lbl_draft"):
            return
        lv, lab, fp = self.current_map() if hasattr(self, "opt_map") else ("", "", "")
        self.btn_start_draft.configure(command=self.start_or_open_draft)
        exists = self.draft_exists()
        try:
            # 建法标记（edit\_建法-*.txt）：老草稿补一个、换建法改名、没草稿清掉
            ND.sync_draft_mark(self.draft_dir())
        except Exception:                 # noqa: BLE001  标记只给人看，写不了不影响编辑
            pass
        cst = self.clean_state()          # 各档计数：主按钮和单项按钮都读它
        if exists:
            man = self.draft_manifest()
            mode = self.draft_kind_text() or "增量"
            nd, ed = self.draft_counts()
            self.lbl_draft.configure(
                text="%s · %s · %d 点 / %d 边 · 创建于 %s" % (
                    man.get("name") or (lab or lv), mode, nd, ed,
                    (man.get("created") or "-")[:16]),
                text_color="#c9d1d9")
            try:
                # 有草稿时主按钮就是「打开草稿目录」，灰色那个收起来（两个同样的按钮没意义）
                self.btn_start_draft.configure(text="打开草稿目录")
                self.btn_open_draft.pack_forget()
                self.btn_clean_map.configure(state="normal", fg_color="#8a1c1c")
            except Exception:                 # noqa: BLE001
                pass
        else:
            self.lbl_draft.configure(
                text="%s 还没有草稿。点「开始编辑这张图」，从成品继续 / 空白地图 / 原版+新增 三选一。" % (lab or lv),
                text_color="#f7cd74")
            try:
                self.btn_start_draft.configure(text="开始编辑这张图")
                if not self.btn_open_draft.winfo_manager():
                    self.btn_open_draft.pack(side="left")
                # 没有草稿也可能有标记 / 可走面 / 残留可清：按各档实际内容决定亮不亮
                has_any = self.clean_has_any(cst)
                self.btn_clean_map.configure(state="normal" if has_any else "disabled",
                                             fg_color="#8a1c1c" if has_any else "#3a3f47")
            except Exception:                 # noqa: BLE001
                pass
        # 单项清理：计数行 + 按钮亮灭，跟着当前图实时算（没有草稿也要更新）
        try:
            d, m = cst["draft"], cst["meta"]
            nm, mk, pt = cst["navmesh"], cst["markers"], cst["patch"]
            mc = cst["misc"]
            self.lbl_clean_draft.configure(
                text=("%d 点 / %d 边 · %d 个文件 · %s" % (
                    d["node"], d["edge"], len(d["files"]), _size_text(d["bytes"])))
                if d["files"] else "这张图还没有草稿")
            self.lbl_clean_meta.configure(
                text=("manifest.json / nogen.txt · %d 个文件 · %s" % (
                    len(m["files"]), _size_text(m["bytes"]))) if m["files"] else "无")
            nm_bits = []
            if nm["bytes"]:
                nm_bits.append("navmesh.bin " + _size_text(nm["bytes"]))
            if pt["add"]:
                nm_bits.append("补块 %d 块" % pt["add"])
            if pt["backups"]:
                nm_bits.append("备份 %d 份" % len(pt["backups"]))
            if pt["navcut_bytes"]:
                nm_bits.append("旧 navcut.txt")
            self.lbl_clean_navmesh.configure(
                text=(" · ".join(nm_bits) or "无")
                + (" · 可退回原生" if (nm["bytes"] and nm["native_bytes"]) else ""))
            mc_bits = []
            if mc["bake_bytes"]:
                mc_bits.append("合并归档 " + _size_text(mc["bake_bytes"]))
            if mc["walk_bytes"]:
                mc_bits.append("走图采样 " + _size_text(mc["walk_bytes"]))
            if mc["marker_bak_bytes"]:
                mc_bits.append("标记备份 %d 份" % len(mc["marker_baks"]))
            self.lbl_misc.configure(text=" · ".join(mc_bits) or "无")
            self.lbl_finalize.configure(
                text=("待合并 %d 块补块" % pt["add"]) if pt["add"] else "没有待合并的补块")
            self.lbl_markers.configure(
                text="本图标记：" + (_marker_text(mk["kinds"]) or "无"))
            for btn, has in ((self.btn_clean_draft, bool(d["files"])),
                             (self.btn_clean_meta, bool(m["files"])),
                             (self.btn_clean_markers, bool(mk["kinds"] or mk["final_bytes"])),
                             (self.btn_clean_navmesh,
                              bool(nm["bytes"] or pt["add"] or pt["cut"] or pt["navcut_bytes"])),
                             (self.btn_clean_misc,
                              bool(mc["bake_bytes"] or mc["walk_bytes"]
                                   or mc["marker_bak_bytes"])),
                             (self.btn_finalize_navmesh, bool(pt["add"]))):
                btn.configure(state="normal" if has else "disabled")
        except Exception:                 # noqa: BLE001
            pass
        face = self.is_face_map()
        fmap = (final_stats().get("maps") or {}).get(fp) or {}
        try:
            self.btn_promote.configure(state="normal" if (exists and not face) else "disabled",
                                       fg_color="#2f9e44" if (exists and not face) else "#3a3f47")
        except Exception:                     # noqa: BLE001
            pass
        if hasattr(self, "lbl_publish"):
            if face:
                self.lbl_publish.configure(
                    text="纯面图：插件进图现场补点图，只能停在「编辑中」。"
                         "成品档按指纹找文件，三张 0 点图（飓风危城 / 胜利广场 / 死亡擂台）指纹相同会互相覆盖。",
                    text_color="#f7cd74")
            elif not exists:
                self.lbl_publish.configure(
                    text="这张图还没有草稿，发布不了。先到「本图草稿」点「开始编辑这张图」。",
                    text_color="#f7cd74")
            elif fmap:
                self.lbl_publish.configure(
                    text="成品里已有这张图（%d 点 / %d 边，%s 发布）；发布会覆盖，旧文件自动留快照。" % (
                        fmap.get("node", 0), fmap.get("edge", 0),
                        (fmap.get("published") or fmap.get("mtime") or "-")[:16]),
                    text_color="#f7cd74")
            else:
                self.lbl_publish.configure(text="成品里还没有这张图，发布是第一次。",
                                           text_color="#8a8f96")
        self.refresh_map_overview()
        # 2026-12-13：建 / 删草稿后，「路线制作」顶上那条的「有没有草稿」跟着变
        self.refresh_pick_strip()
