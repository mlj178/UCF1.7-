#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""把每张图文件夹根下散着的「编辑中」文件收进 <图>\edit\。

    python app/tools/_oneoff/migrate_edit_sub.py            # 默认 dry-run：只打印要搬什么
    python app/tools/_oneoff/migrate_edit_sub.py --apply     # 真搬：逐文件比 sha256
    python app/tools/_oneoff/migrate_edit_sub.py --undo      # 按上一次日志原路退回

搬成什么样（2026-11-29「三档各一个子目录」）：

    data\maps\01_TransportShip运输船\map.json                -> ...\edit\map.json
    data\maps\01_TransportShip运输船\navmesh.bin             -> ...\edit\navmesh.bin
    data\maps\01_TransportShip运输船\markers.txt             -> ...\edit\markers.txt
    data\maps\01_TransportShip运输船\manifest.json           -> ...\edit\manifest.json
    data\maps\01_TransportShip运输船\nogen.txt               -> ...\edit\nogen.txt
    data\maps\01_TransportShip运输船\<指纹>.txt               -> ...\edit\<指纹>.txt
    data\maps\01_TransportShip运输船\导出\                    -> ...\edit\导出\

native\（备份）、final\（成品）、edit\（已经是新布局）原地不动；
_inbox / _archive / 00_公共 不是图文件夹，不碰。

日志写在 data\maps\_archive\migrate_edit_<时间>.json，--undo 照着它反向搬。
"""
import argparse
import hashlib
import json
import os
import shutil
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, ".ucfroot")) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)      # 项目根：靠 .ucfroot 标记，本文件搬到哪都对

MAPS = os.path.join(UCF_ROOT, "data", "maps")
COMMON = "00_公共"
EDIT = "edit"
KEEP = {EDIT, "native", "final"}             # 三档目录：不再往下搬
SKIP_NAMES = {".gitkeep"}


# ---------------------------------------------------------------- 小工具
def sha(p):
    h = hashlib.sha256()
    with open(p, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def make_writable(p):
    try:
        os.chmod(p, os.stat(p).st_mode | 0o200)
    except OSError:
        pass


def map_folders():
    r"""data\maps 下的图文件夹（跳过 00_公共 / _inbox / _archive 这类下划线目录）。"""
    out = []
    try:
        names = sorted(os.listdir(MAPS))
    except OSError:
        return out
    for name in names:
        if name.startswith((".", "_")) or name == COMMON:
            continue
        d = os.path.join(MAPS, name)
        if os.path.isdir(d):
            out.append(name)
    return out


def loose_entries(folder):
    r"""图文件夹根下还没收进 edit\ 的项（文件和子目录都算，三档目录除外）。"""
    d = os.path.join(MAPS, folder)
    out = []
    try:
        names = sorted(os.listdir(d))
    except OSError:
        return out
    for name in names:
        if name in KEEP or name in SKIP_NAMES:
            continue
        out.append(name)
    return out


def plan():
    r"""[{folder, name, src, dst, kind, sha, size}] —— 一次搬一项（文件或整个子目录）。"""
    items = []
    for folder in map_folders():
        for name in loose_entries(folder):
            src = os.path.join(MAPS, folder, name)
            dst = os.path.join(MAPS, folder, EDIT, name)
            row = {"folder": folder, "name": name,
                   "src": os.path.relpath(src, MAPS), "dst": os.path.relpath(dst, MAPS),
                   "kind": "dir" if os.path.isdir(src) else "file"}
            if row["kind"] == "file":
                row["sha"] = sha(src)
                row["size"] = os.path.getsize(src)
            items.append(row)
    return items


def conflict(item):
    r"""目标已存在且内容不一样 → 返回原因；可以搬则返回空串。"""
    dst = os.path.join(MAPS, item["dst"])
    src = os.path.join(MAPS, item["src"])
    if not os.path.exists(dst):
        return ""
    if item["kind"] == "file" and os.path.isfile(dst):
        if sha(dst) == item["sha"]:
            return "dup"                     # 内容相同：删源即可，不算冲突
        return "目标同名文件内容不同"
    if item["kind"] == "dir" and os.path.isdir(dst):
        return "目标同名目录已存在"
    return "目标同名项类型不同"


def do_apply(items, log_path):
    moved, dup, skipped = [], [], []
    for item in items:
        src = os.path.join(MAPS, item["src"])
        dst = os.path.join(MAPS, item["dst"])
        why = conflict(item)
        if why == "dup":
            make_writable(src)
            if item["kind"] == "file":
                os.remove(src)
            else:
                shutil.rmtree(src)
            dup.append(item)
            print("  = %-52s 目标已有同内容，删掉源" % item["src"])
            continue
        if why:
            skipped.append(dict(item, why=why))
            print("  ! %-52s 跳过：%s" % (item["src"], why))
            continue
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.move(src, dst)
        if item["kind"] == "file" and sha(dst) != item["sha"]:
            print("  ! %-52s 搬完 sha256 不一致，请检查" % item["src"])
        moved.append(item)
        print("  -> %-50s %s" % (item["src"], item["dst"]))
    log = {"at": time.strftime("%Y-%m-%d %H:%M:%S"), "maps": MAPS,
           "moved": moved, "dup": dup, "skipped": skipped}
    os.makedirs(os.path.dirname(log_path), exist_ok=True)
    with open(log_path, "w", encoding="utf-8") as f:
        json.dump(log, f, ensure_ascii=False, indent=2)
    print("")
    print("搬了 %d 项，重复删源 %d 项，跳过 %d 项；日志 %s" % (
        len(moved), len(dup), len(skipped), log_path))
    return 0 if not skipped else 1


def find_last_log():
    d = os.path.join(MAPS, "_archive")
    try:
        names = sorted(n for n in os.listdir(d) if n.startswith("migrate_edit_") and n.endswith(".json"))
    except OSError:
        return ""
    return os.path.join(d, names[-1]) if names else ""


def do_undo(log_path):
    with open(log_path, "r", encoding="utf-8") as f:
        log = json.load(f)
    back = 0
    for item in log.get("moved") or []:
        src = os.path.join(MAPS, item["dst"])      # 现在在 edit\ 里
        dst = os.path.join(MAPS, item["src"])      # 搬回根下
        if not os.path.exists(src):
            print("  - %-50s 已经不在了，跳过" % item["dst"])
            continue
        if os.path.exists(dst):
            print("  ! %-50s 根下已有同名项，跳过" % item["src"])
            continue
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        shutil.move(src, dst)
        back += 1
        print("  <- %-50s %s" % item["dst"], item["src"])
    # edit\ 空了就删掉，别留空壳
    for folder in map_folders():
        ed = os.path.join(MAPS, folder, EDIT)
        try:
            if os.path.isdir(ed) and not os.listdir(ed):
                os.rmdir(ed)
                print("  空目录已删：%s\\%s" % (folder, EDIT))
        except OSError:
            pass
    print("")
    print("退回 %d 项（%s）" % (back, log_path))
    return 0


def main():
    ap = argparse.ArgumentParser(description="把图文件夹根下的编辑中数据收进 edit\\")
    ap.add_argument("--apply", action="store_true", help="真搬（默认只打印）")
    ap.add_argument("--undo", action="store_true", help="按上一次日志原路退回")
    ap.add_argument("--log", default="", help="--undo 时可指定日志路径")
    args = ap.parse_args()

    if args.undo:
        log = args.log or find_last_log()
        if not log or not os.path.isfile(log):
            sys.exit("找不到迁移日志（data\\maps\\_archive\\migrate_edit_*.json）")
        return do_undo(log)

    items = plan()
    if not items:
        print("没有要搬的：所有图文件夹根下只剩 native\\ / final\\ / edit\\。")
        return 0
    by_folder = {}
    for item in items:
        by_folder.setdefault(item["folder"], []).append(item)
    for folder in sorted(by_folder):
        print("%s\\  (%d 项)" % (folder, len(by_folder[folder])))
        for item in by_folder[folder]:
            print("  %-52s %s" % (item["name"], "目录" if item["kind"] == "dir" else item["sha"][:12]))
    print("")
    if not args.apply:
        print("dry-run：什么都没动。确认无误加 --apply。")
        return 0
    log_path = os.path.join(MAPS, "_archive",
                            "migrate_edit_%s.json" % time.strftime("%Y%m%d-%H%M%S"))
    return do_apply(items, log_path)


if __name__ == "__main__":
    sys.exit(main())
