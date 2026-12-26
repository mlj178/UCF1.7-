#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：旧版/非标准公共场景名册的自动备份与重建（0.3.1）。

跑法：python app/tests/test_deploy_repair.py

场景：老用户游戏目录里留着 0.2/开发版或其他工具改过的 globalgamemanagers，
其哈希不在当前已知名单内。0.3 初版判冲突拒绝；0.3.1 把这种派生文件判为
「可重建」：先原样备份，再直接用内置名册基线重建；其他未知文件仍按冲突拦下。
"""
import contextlib
import hashlib
import io
import json
import os
import sys
import tempfile
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
APP = os.path.dirname(HERE)
for _p in (os.path.join(APP, "core"), os.path.join(APP, "tabs", "deploy")):
    if _p not in sys.path:
        sys.path.insert(0, _p)

import deploy_mod as D  # noqa: E402

FAIL = []


def check(cond, msg):
    print(("  [OK] " if cond else "  [X]  ") + msg)
    if not cond:
        FAIL.append(msg)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def write(path, data):
    os.makedirs(os.path.dirname(str(path)), exist_ok=True)
    with open(str(path), "wb") as f:
        f.write(data)


ORIG = b"ORIGINAL-12-SCENES-BASELINE"
OLD = b"OLD-PATCHED-13-SCENES-FROM-PREVIOUS-VERSION"
UNKNOWN = bytes(range(256)) * 37 + b"\x00legacy-or-third-party-roster\xff"
DESIRED = b"CANONICAL-14-SCENES-12-ORIGINAL-PLUS-205-AND-035"
REL = "UnityCrossFire_Data/globalgamemanagers"


def roster_step(desired_file, game):
    return D._item("roster", desired_file, game, REL,
                   "公共场景名册：12 条原版 + 2 条启用地图贡献", "roster",
                   orig_sha256=sha(ORIG), pack="roster-compose", enabled=True,
                   allow_missing=True, replaceable_sha256=[sha(OLD)], rebuildable=True)


def main():
    with tempfile.TemporaryDirectory(prefix="ucf_repair_") as td:
        tmp = Path(td)
        desired_file = tmp / "source" / "globalgamemanagers"
        write(desired_file, DESIRED)
        D.BACKUP_ROOT = tmp / "backup"
        D.MANIFEST_DIR = tmp / "runtime" / "deploy"

        print("== 1) 分类：只放行可重建派生文件 ==")
        cases = [(ORIG, "原版", "干净原版"), (OLD, "原版", "已知旧版"), (DESIRED, "一致", "目标新版"),
                 (UNKNOWN, "可重建", "认不出的旧名册/第三方名册/损坏名册")]
        for data, want, label in cases:
            g = tmp / "classify" / str(len(label))
            write(g / REL, data)
            got = D.classify_item(g, roster_step(desired_file, g))
            check(got == want, "%s -> %s（实际 %s）" % (label, want, got))
        g_conf = tmp / "classify_conflict"
        write(g_conf / "UnityCrossFire_Data" / "other.bin", UNKNOWN)
        other = D._item("gamepatch", desired_file, g_conf, "UnityCrossFire_Data/other.bin",
                        "普通补丁", "gamepatch", sha256=sha(DESIRED), orig_sha256=sha(ORIG),
                        allow_missing=True)
        check("rebuildable" not in other or other["rebuildable"] is False, "普通补丁不带可重建豁免")
        check(D.classify_item(g_conf, other) == "冲突", "普通文件的未知版本仍然是冲突")

        print("== 2) 未知旧名册：一键部署直接备份并重建 ==")
        game = tmp / "game_old"
        write(game / REL, UNKNOWN)
        step = roster_step(desired_file, game)
        steps = [step]
        summary = D.plan_summary(game, steps)
        check(summary["ready"] == 1 and summary["conflict"] == 0 and summary["ok"] == 0,
              "计划汇总：可重建计入待部署，不再算冲突")
        check(D.all_current(game, steps) is False, "尚未写入前 all_current=False，首次向导允许一键部署")
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            rc = D.run_deploy(game, steps)
        out = buf.getvalue()
        check(rc == 0, "遇到未知旧名册 run_deploy 返回 0（实际 %s）" % rc)
        check((game / REL).read_bytes() == DESIRED, "游戏目录已重建为期望的 14 条名册字节")
        check("检测到旧版或非标准内容" in out and "自动重建" in out and "无需手动处理" in out,
              "部署输出说明自动备份并重建，不需要用户手工处理")
        check("重建 UnityCrossFire_Data/globalgamemanagers" in out, "输出把该文件标成重建")
        backups = list(D.BACKUP_ROOT.rglob("globalgamemanagers"))
        check(len(backups) == 1 and backups[0].read_bytes() == UNKNOWN,
              "覆盖前的未知旧名册已原样备份（逐字节一致）")
        manifest = json.loads((D.MANIFEST_DIR / (D.game_id(game) + ".json")).read_text(encoding="utf-8"))
        ritem = next(it for it in manifest["items"] if it.get("kind") == "roster")
        check(ritem.get("backup") and (Path(manifest["backup_dir"]) / ritem["backup"]).read_bytes() == UNKNOWN,
              "部署清单登记了旧名册备份位置，可追溯")
        check(D.classify_item(game, step) == "一致" and D.all_current(game, steps) is True,
              "部署完成后状态为一致，不再反复重建")
        n_before = len(list(D.BACKUP_ROOT.rglob("globalgamemanagers")))
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            rc2 = D.run_deploy(game, steps)
        check(rc2 == 0 and "无需改动" in buf.getvalue(), "重复部署幂等，不再改写或新增备份")
        check(len(list(D.BACKUP_ROOT.rglob("globalgamemanagers"))) == n_before, "第二次部署未新增备份")

        print("== 3) 后面任一步失败：旧名册回滚，不留半套 ==")
        game2 = tmp / "game_rollback"
        write(game2 / REL, UNKNOWN)
        later_src = tmp / "source" / "later.bin"
        write(later_src, b"LATER-STEP")
        later_rel = "UnityCrossFire_Data/later.bin"
        later = D._item("gamepatch", later_src, game2, later_rel, "模拟后续写入", "gamepatch",
                        sha256=sha(b"LATER-STEP"), allow_missing=True)
        steps2 = [roster_step(desired_file, game2), later]
        real_copy = D.shutil.copy2

        def flaky_copy(src, dst, *args, **kwargs):
            if Path(dst) == (game2 / later_rel):
                raise OSError("模拟后续文件写入失败")
            return real_copy(src, dst, *args, **kwargs)

        buf = io.StringIO()
        D.shutil.copy2 = flaky_copy
        try:
            with contextlib.redirect_stdout(buf):
                rc3 = D.run_deploy(game2, steps2)
        finally:
            D.shutil.copy2 = real_copy
        out = buf.getvalue()
        check(rc3 == 3, "后续写入失败时 run_deploy 返回 3（实际 %s）" % rc3)
        check("已回滚本次写入" in out, "输出说明已回滚")
        check((game2 / REL).read_bytes() == UNKNOWN, "已覆盖的名册回滚为原来那份未知旧文件，逐字节一致")
        check(not (game2 / later_rel).exists(), "失败的那一步没有留下残缺文件")
        check(len(list(D.BACKUP_ROOT.rglob("globalgamemanagers"))) == n_before + 1, "回滚场景的备份副件仍保留")

        print("== 4) 其他冲突仍零写入（不能被名册自愈顺带放宽） ==")
        game3 = tmp / "game_other_conflict"
        write(game3 / REL, UNKNOWN)
        write(game3 / "UnityCrossFire_Data" / "other.bin", b"THIRD-PARTY-UNKNOWN")
        # 普通补丁的目标指向 game3 的另一个文件，保留它原有的冲突保护
        other3 = D._item("gamepatch", desired_file, game3, "UnityCrossFire_Data/other.bin",
                         "普通第三方文件", "gamepatch", sha256=sha(DESIRED), orig_sha256=sha(ORIG),
                         allow_missing=True)
        steps3 = [roster_step(desired_file, game3), other3]
        buf = io.StringIO()
        with contextlib.redirect_stdout(buf):
            rc4 = D.run_deploy(game3, steps3)
        check(rc4 == 2, "普通文件冲突仍中止（实际 %s）" % rc4)
        check((game3 / REL).read_bytes() == UNKNOWN, "存在其他冲突时连名册也不写，零写入")
        check("other.bin" in buf.getvalue() and "冲突" in buf.getvalue(), "报错指向真正冲突的普通文件")

        print("== 5) 界面接线 ==")
        root = HERE
        while not os.path.isfile(os.path.join(root, ".ucfroot")) and os.path.dirname(root) != root:
            root = os.path.dirname(root)
        ui = open(os.path.join(root, "app", "tabs", "deploy", "deploy_tab.py"), encoding="utf-8").read()
        wiz = open(os.path.join(root, "app", "tabs", "deploy", "first_run.py"), encoding="utf-8").read()
        check('"可重建": "#f59f00"' in ui, "部署状态页给可重建单独配色")
        check("自动原样备份旧文件" in wiz and "不需要手动处理" in wiz, "首次向导提前告知会自动备份重建")

    if FAIL:
        print("\n!! %d 项没过" % len(FAIL))
        return 1
    print("\nOK: 未知旧名册自动备份重建 / 幂等 / 失败回滚 / 其他冲突仍拦截 全部通过")
    return 0


if __name__ == "__main__":
    sys.exit(main())
