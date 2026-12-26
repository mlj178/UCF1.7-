#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""静态自检：发布到成品时 markers.txt 跟着走；0 点图只允许登记的三张交付图。

2026-12-11：
- final_store_publish 以前只搬路线 + 可走面，成品靠 edit/markers.txt 兜底；
  现在把 edit/markers.txt 复制成 final/markers.txt（只读），并进 final_prev 备份、
  撤销时一起删。
- Storm / 胜利广场 / 死亡擂台共用 n0- 指纹；发布目标按草稿所在图目录计算，
且只允许 level9（飓风危城）发布 0 点图，防止互相覆盖。
2026-12-26（0.3）：放行已完成的 level12 沙漠灰205、level13 死亡隧道035；
三张交付图的发布都按各自图目录落 final，胜利广场 / 死亡擂台仍不许发布。

跑法：python app/tests/test_publish_markers.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)


def read(*parts):
    with open(os.path.join(ROOT, *parts), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def main():
    nav = read("app", "core", "navdata.py")
    packs = read("app", "ui", "packs.py")
    way = read("app", "tabs", "waypoint.py")

    assert "def _final_target(pdir, fp)" in nav, "缺按图目录计算的发布目标"
    assert "return os.path.join(P.final_dir(os.path.basename(map_dir)), fp" in nav, \
        "发布目标又回去按全局指纹找图了"
    assert "dst = _final_target(pdir, fp)" in nav, "final_store_publish 没用按图目标"
    assert 'mdst = os.path.join(map_dir, "markers.txt")' in nav, "成品没算 markers 路径"
    assert "shutil.copyfile(mk, mtmp)" in nav, "发布没复制 edit/markers.txt"
    assert "make_readonly(mdst)" in nav, "final/markers.txt 没设只读"
    assert "stamp + \".markers.txt\"" in nav, "旧 final/markers.txt 没进 final_prev"
    assert 'os.path.join(os.path.dirname(p), "markers.txt")' in nav, \
        "撤销发布没删 final/markers.txt"
    assert 'PUBLISHABLE_ZERO_FP_LEVELS = ("level9", "level12", "level13")' in nav, \
        "0 点图可发布名单应是飓风危城 / 沙漠灰205 / 死亡隧道035"
    assert 'fp.startswith("n0-") and level not in PUBLISHABLE_ZERO_FP_LEVELS' in nav, \
        "final_store_publish 没按名单拦 0 点图"
    assert 'fp.startswith("n0-") and lv not in PUBLISHABLE_ZERO_FP_LEVELS' in nav, \
        "pack promote 没按名单拦 0 点图"
    assert 'def final_store_map(fp, folder=""):' in nav, "final_store_map 没带 folder"
    assert 'def final_store_has(fp, folder=""):' in nav, "final_store_has 没带 folder"
    assert 'fp.startswith("n0-"):' in nav and "_store_index_read()" in nav, \
        "0 点图没按 index 的 from 兜底"

    assert 'fp.startswith("n0-") and lv not in ND.PUBLISHABLE_ZERO_FP_LEVELS' in packs, \
        "发布按钮没按同一份名单拦 0 点图"
    assert "ND.final_store_has(fp, folder)" in packs, "发布确认没按图查成品"
    assert "ND.final_store_has(fp, self.current_folder())" in packs, \
        "成品状态/撤销没按当前图查"
    assert "ND.final_store_map(fp, folder)" in packs, "从成品继续改没按图取文件"
    assert "markers.txt 一起复制" in way, "发布页说明没写 markers"

    print("OK: 发布带 markers.txt；0 点图只允许飓风危城 / 沙漠灰205 / 死亡隧道035，发布目标按图目录")
    return 0


if __name__ == "__main__":
    sys.exit(main())
