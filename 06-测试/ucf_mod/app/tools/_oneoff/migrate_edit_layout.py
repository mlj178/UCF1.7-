#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""一次性：把每张图的 edit\ 整理成 output / input / _backup 三层（2026-12-15）。

    <图>\edit\output\     <指纹>.txt / markers.txt / navmesh.bin / navedit.txt / nogen.txt
    <图>\edit\input\      walk_graph_<指纹>.txt + walk_graph\（seg_*、.last_install.json）
    <图>\edit\_backup\    edit\（*.bak-*）、bake\、walk_graph\（*.bak-*、.live-bak-*）
    <图>\edit\             map.json / manifest.json / _建法-*.txt（身份与底图，不动）

先把整张 edit\ 备份到 data\maps\_archive\migrate_edit_layout_<时间>\<图>\edit\，再挪。
已经是新布局（有 output\ 且根下没有运行时文件）的图跳过，可重复跑。

跑法：python app/tools/_oneoff/migrate_edit_layout.py [--dry]
"""
import io
import os
import re
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
APP = os.path.join(ROOT, "app")
if APP not in sys.path:
    sys.path.insert(0, APP)
from core import ucf_paths as P  # noqa: E402

MAPS = P.MAPS
ROUTE_RE = re.compile(r"^n\d+-[0-9a-fA-F]{16}\.txt$")
ROUTE_BAK_RE = re.compile(r"^n\d+-[0-9a-fA-F]{16}\.txt\.bak-")
WALK_BAK_RE = re.compile(r"walk_graph_.*\.(bak|live-bak)-")

RUNTIME_FILES = ("markers.txt", "navmesh.bin", "navedit.txt", "nogen.txt")
BACKUP_FIXED = ("markers.txt.bak-", "navedit.txt.bak-", "navcut.txt.bak-")


def plan_map(edit):
    """返回 [(src, dst_rel)]，src 绝对路径，dst_rel 相对 edit\。"""
    moves = []
    odd = []
    names = sorted(os.listdir(edit))
    for fn in names:
        src = os.path.join(edit, fn)
        if os.path.isfile(src):
            if ROUTE_RE.match(fn):
                moves.append((src, os.path.join(P.OUT_SUB, fn)))
            elif fn in RUNTIME_FILES:
                moves.append((src, os.path.join(P.OUT_SUB, fn)))
            elif fn.startswith("walk_graph_") and fn.endswith(".txt"):
                moves.append((src, os.path.join(P.INPUT_SUB, fn)))
            elif ROUTE_BAK_RE.match(fn) or fn.startswith(BACKUP_FIXED):
                moves.append((src, os.path.join(P.BACKUP_SUB, "edit", fn)))
            elif fn.startswith("walk_graph_") and WALK_BAK_RE.search(fn):
                moves.append((src, os.path.join(P.BACKUP_SUB, "walk_graph", fn)))
        elif os.path.isdir(src):
            if fn == "bake":
                moves.append((src, os.path.join(P.BACKUP_SUB, "bake")))
            elif fn == "walk_graph":
                wd = os.path.join(P.INPUT_SUB, "walk_graph")
                for wfn in sorted(os.listdir(src)):
                    wp = os.path.join(src, wfn)
                    if os.path.isfile(wp) and WALK_BAK_RE.search(wfn):
                        moves.append((wp, os.path.join(P.BACKUP_SUB, "walk_graph", wfn)))
                    elif os.path.isfile(wp):
                        moves.append((wp, os.path.join(wd, wfn)))
                    else:
                        odd.append(wp)
    # 目录本身单独记录，由调用方清理空目录
    return moves, odd


def move_one(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if os.path.isdir(dst) and not os.listdir(dst) and os.path.isdir(src):
        os.rmdir(dst)                    # 空壳占位目录：挪目录时先腾掉
    if os.path.exists(dst):
        raise OSError("目标已存在：%s" % dst)
    shutil.move(src, dst)


def migrate_map(name, stamp, dry):
    base = os.path.join(MAPS, name)
    edit = os.path.join(base, P.EDIT_SUB)
    if not os.path.isdir(edit):
        return None
    if os.path.isdir(os.path.join(edit, P.OUT_SUB)) and not any(
            os.path.isfile(os.path.join(edit, f)) and
            (ROUTE_RE.match(f) or f in RUNTIME_FILES) for f in os.listdir(edit)):
        return ("skip", 0, 0, "")
    moves, odd = plan_map(edit)
    if dry:
        print("[%s] 待挪 %d 项，空目录/未识别 %d 项" % (name, len(moves), len(odd)))
        for src, rel in moves:
            print("   %s -> %s" % (os.path.relpath(src, edit), rel))
        return ("dry", len(moves), 0, " ".join(odd))
    # 1) 整张 edit 备份
    bdst = os.path.join(P.ARCHIVE, "migrate_edit_layout_%s" % stamp, name, P.EDIT_SUB)
    os.makedirs(os.path.dirname(bdst), exist_ok=True)
    shutil.copytree(edit, bdst)
    # 2) 新目录
    for sub in (P.OUT_SUB, os.path.join(P.INPUT_SUB, "walk_graph"),
                os.path.join(P.BACKUP_SUB, "edit"), os.path.join(P.BACKUP_SUB, "walk_graph")):
        os.makedirs(os.path.join(edit, sub), exist_ok=True)
    # 3) 挪
    n = 0
    for src, rel in moves:
        move_one(src, os.path.join(edit, rel))
        n += 1
    # 4) 清空出来的旧目录
    for d in ("bake", "walk_graph"):
        p = os.path.join(edit, d)
        if os.path.isdir(p) and not os.listdir(p):
            os.rmdir(p)
    return ("moved", n, len(odd), "；".join(odd))


def main():
    try:
        sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")
    except Exception:
        pass
    dry = "--dry" in sys.argv
    stamp = time.strftime("%Y%m%d_%H%M%S")
    print("== 迁移 edit\\ → output / input / _backup%s ==" % ("（dry run）" if dry else ""))
    for name in sorted(os.listdir(MAPS)):
        if name.startswith(("_", ".")) or name == P.COMMON:
            continue
        if not os.path.isdir(os.path.join(MAPS, name)):
            continue
        r = migrate_map(name, stamp, dry)
        if r is None:
            continue
        status, n, oddn, info = r
        if status == "skip":
            print("[%s] 已经是新布局，跳过" % name)
        elif status == "dry":
            print("%s 共 %d 项" % (info, n))
        else:
            print("[%s] 已挪 %d 项（备份在 %s\\%s）" % (
                name, n, os.path.relpath(os.path.join(P.ARCHIVE, "migrate_edit_layout_%s" % stamp), P.PROJ),
                name))
            if info:
                print("   未识别/未挪：%s" % info)
    return 0


if __name__ == "__main__":
    sys.exit(main())
