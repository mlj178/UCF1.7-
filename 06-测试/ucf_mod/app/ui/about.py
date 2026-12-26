#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""用户身份的「关于」页：版本 / 更新日期 / QQ 群 / B站主页与源代码入口。

2026-12-26（0.3）：仿照修改器 2.8 的「关于」页，只进用户身份的平铺页签；
开发者身份仍是 TAB_GROUPS 里的 9 页。两个链接按钮上下排列，地址与修改器 2.8 一致。
QQ 群只做只读文字展示，不提供复制控件。
"""

import webbrowser

import customtkinter as ctk

from ui.consts import APP_TITLE, APP_VERSION


ABOUT_QQ_GROUPS = ("1095388251", "1130970312")
ABOUT_UPDATED = "2026年12月26日"
ABOUT_BILIBILI_URL = "https://space.bilibili.com/481324794"
ABOUT_SOURCE_URL = "https://github.com/mlj178/UCF1.7-"


def open_bilibili():
    r"""用系统默认浏览器打开作者的 B站主页（地址同修改器 2.8）。"""
    return webbrowser.open(ABOUT_BILIBILI_URL)


def open_source_code():
    r"""用系统默认浏览器打开源代码仓库（地址同修改器 2.8）。"""
    return webbrowser.open(ABOUT_SOURCE_URL)


class AboutTab:
    # ---- 用户身份：「关于」页（只读）-----------------------------------
    def build_about_tab(self, tab):
        body = ctk.CTkScrollableFrame(tab, corner_radius=0, fg_color="transparent")
        body.pack(fill="both", expand=True, padx=2, pady=2)
        panel = ctk.CTkFrame(body, corner_radius=12, fg_color="#22252b")
        panel.pack(fill="x", padx=10, pady=(8, 10))
        inner = ctk.CTkFrame(panel, fg_color="transparent")
        inner.pack(fill="x", padx=16, pady=(18, 18))

        ctk.CTkLabel(inner, text="%s v%s" % (APP_TITLE, APP_VERSION),
                     font=("Microsoft YaHei UI", 18, "bold")).pack(pady=(0, 10))
        ctk.CTkLabel(inner, text="更新日期：%s" % ABOUT_UPDATED,
                     font=("Microsoft YaHei UI", 13)).pack(pady=2)

        ctk.CTkLabel(inner, text="QQ群：%s" % ABOUT_QQ_GROUPS[0],
                     font=("Microsoft YaHei UI", 13)).pack(pady=(6, 2))
        ctk.CTkLabel(inner, text="QQ群：%s" % ABOUT_QQ_GROUPS[1],
                     font=("Microsoft YaHei UI", 13)).pack(pady=2)

        # 两个入口各占一行，沿用修改器 2.8 的上下排列。
        ctk.CTkButton(inner, text="🔗 B站主页", width=220, height=36,
                      font=("Microsoft YaHei UI", 12), fg_color="#2f6fdb", hover_color="#255bb4",
                      command=open_bilibili).pack(pady=(16, 4))
        ctk.CTkButton(inner, text="🔗 源代码", width=220, height=36,
                      font=("Microsoft YaHei UI", 12), fg_color="#2f6fdb", hover_color="#255bb4",
                      command=open_source_code).pack(pady=(4, 2))
