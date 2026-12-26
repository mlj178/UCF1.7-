#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""回归守卫：飓风危城的成品路线必须等到可走面就绪后再安装。

2026-12-26 16:04 用户身份实测日志：
  naved: navmesh not ready after 40 ticks; install point route without surface link
根因是目录解析互等：nav_zero_grow_ready() 已把成品路径写进 g_nedPath，但
nav_map_dir() 仍要等安装阶段才写的 g_mapDirName；路线又在等面网节点就绪。
结果 nm_load_tick() 十秒都找不到目录，路线超时先装后，面网才加载，39 条
nodelink 和抬点整段错过（历史正常日志建出 33 条、6 条坐标不合规，抬 1 点）。

这里做两层检查：
  A. 从 src/ed_nmrect.c 原样抽出 nm_route_map_folder() / nav_map_dir()，用
     mingw gcc 编译，实际跑目录解析（若本机没有 gcc 则跳过 C 部分）。
  B. 静态检查路线等待、超时后的补做链路和换图清理仍然存在。

跑法：python app/tests/test_storm_navmesh_timing.py
"""
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
FAIL = []
GCC_CANDIDATES = (r"D:\Program Files\mingw32\bin\gcc.exe", "gcc")

MAIN = r"""
#include <windows.h>
#include <stdio.h>
#include <string.h>

char g_nedPath[MAX_PATH];
char g_packRoot[MAX_PATH];
char g_packName[160];
char g_mapDirName[160];
char g_navSub[48];
int  g_navSearch;

%s

static int failures = 0;
static void expect(int cond, const char* what) {
  if (cond) printf("  OK   %%s\n", what);
  else { printf("  !!   %%s\n", what); failures++; }
}
int main(int argc, char** argv) {
  char out[200], route[MAX_PATH];
  if (argc < 2) return 2;
  snprintf(g_packRoot, sizeof g_packRoot, "%%s", argv[1]);
  strcpy(g_navSub, "final");
  strcpy(g_packName, "99_OldMapStale");
  strcpy(g_mapDirName, "99_OldMapStale");
  g_navSearch = 1;
  snprintf(route, sizeof route, "%%s\\10_Nano30_Storm\\final\\n0-0000000000000000.txt", argv[1]);

  puts("[C1] user mode resolves final folder from the matched route path");
  strcpy(g_nedPath, route);
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 1 && strcmp(out, "10_Nano30_Storm\\final") == 0,
         "g_nedPath is enough before g_mapDirName is written");
  expect(strstr(out, "OldMapStale") == NULL, "stale g_mapDirName of the previous map is ignored");

  puts("[C2] new scene with no matched route yet must not touch the previous map");
  g_nedPath[0] = 0;
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 0 && out[0] == 0,
         "empty g_nedPath returns 0 even when g_mapDirName/g_packName still hold the old map");
  strcpy(g_nedPath, "D:\\elsewhere\\10_Nano30_Storm\\final\\n0-0000000000000000.txt");
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 0 && out[0] == 0,
         "route path outside g_packRoot is rejected");
  snprintf(route, sizeof route, "%%s2\\10_Nano30_Storm\\final\\n0-0000000000000000.txt", argv[1]);
  strcpy(g_nedPath, route);
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 0, "prefix-only sibling root is rejected");

  puts("[C3] path normalization and fallbacks");
  snprintf(g_packRoot, sizeof g_packRoot, "%%s\\", argv[1]);
  snprintf(route, sizeof route, "%%s\\10_Nano30_Storm\\final\\n0-0000000000000000.txt", argv[1]);
  strcpy(g_nedPath, route);
  g_navSub[0] = 0;
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 1 && strcmp(out, "10_Nano30_Storm\\final") == 0,
         "trailing separator in pack root and empty navSub still resolve final");
  strcpy(g_navSub, "final");
  snprintf(g_packRoot, sizeof g_packRoot, "%%s", argv[1]);
  snprintf(route, sizeof route, "%%s\\10_NoMesh\\final\\n0-0000000000000000.txt", argv[1]);
  strcpy(g_nedPath, route);
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 1 && strcmp(out, "10_NoMesh\\edit\\output") == 0,
         "final without navmesh still falls back to edit/output");
  g_navSearch = 0;
  strcpy(g_packName, "13_KnifeDownTD035\\edit\\output");
  out[0] = 0;
  expect(nav_map_dir(out, sizeof out) == 1 && strcmp(out, g_packName) == 0,
         "developer edit mode keeps using g_packName");

  printf("\n%%s\n", failures ? "FAIL" : "PASS");
  return failures ? 1 : 0;
}
"""


def check(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + len(start))
    return src[i:j] if j >= 0 else src[i:]


def find_gcc():
    for c in GCC_CANDIDATES:
        if os.path.isabs(c):
            if os.path.isfile(c):
                return c
        else:
            p = shutil.which(c)
            if p:
                return p
    return ""


def c_checks(gcc):
    rect = read(os.path.join("src", "ed_nmrect.c"))
    a = rect.find("static int nm_route_map_folder(")
    b = rect.find("static int nr_path(", a)
    if a < 0 or b <= a:
        check(False, "ed_nmrect.c 里找到 nm_route_map_folder / nav_map_dir 源码")
        return
    funcs = rect[a:b].rstrip()
    tmp = tempfile.mkdtemp(prefix="ucf_storm_navdir_")
    try:
        maps = os.path.join(tmp, "data", "maps")
        os.makedirs(os.path.join(maps, "10_Nano30_Storm", "final"))
        os.makedirs(os.path.join(maps, "99_OldMapStale", "final"))
        for rel in ("10_Nano30_Storm/final/navmesh.bin",
                    "10_Nano30_Storm/final/n0-0000000000000000.txt",
                    "99_OldMapStale/final/navmesh.bin"):
            with open(os.path.join(maps, *rel.split("/")), "wb") as f:
                f.write(b"fixture")
        src = os.path.join(tmp, "navdir_test.c")
        exe = os.path.join(tmp, "navdir_test.exe")
        with open(src, "w", encoding="utf-8", newline="\n") as f:
            f.write(MAIN % funcs)
        r = subprocess.run([gcc, "-O1", "-o", exe, src], capture_output=True)
        if r.returncode != 0:
            check(False, "目录解析 C 测试编译失败: " + (r.stderr or b"").decode("utf-8", "replace")[:600])
            return
        r = subprocess.run([exe, maps], capture_output=True)
        out = (r.stdout or b"").decode("utf-8", "replace")
        print(out.rstrip())
        check(r.returncode == 0, "C 侧目录解析用例全部通过")
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    nav = read(os.path.join("src", "ed_nav.c"))
    rect = read(os.path.join("src", "ed_nmrect.c"))
    core = read(os.path.join("src", "ed_core.c"))

    print("[1] 面网目录先于路线安装可用，不再与等待互锁")
    mapdir = section(rect, "int nav_map_dir(char* out, size_t cap) {", "\n}\n")
    check(bool(mapdir) and "g_mapDirName" not in mapdir,
          "找到 nav_map_dir，成品档目录解析不再引用 g_mapDirName")
    check("if (!nm_route_map_folder(map, sizeof map)) return 0;" in mapdir,
          "成品档目录由 g_nedPath 当前路线反推，不读安装阶段才写的 g_mapDirName")
    check("if (!g_mapDirName[0]) return 0;" not in mapdir,
          "旧的 g_mapDirName 空值前置判断已移除")
    check("nm_route_map_folder" in rect and "g_nedPath" in rect and "g_packRoot" in rect,
          "目录反推只读当前路线与包根")
    zero = section(nav, "static int nav_zero_grow_ready(void) {", "/* 当前成品目录是否附带")
    check("nav_find_fp_file(g_packRoot, g_navSub, g_nedFp, g_nedPath" in zero,
          "nav_zero_grow_ready 在路线等待之前就写定 g_nedPath")
    scene = section(core, "void editor_on_scene(void* astar) {", "\n}\n")
    check(scene.count("g_nedPath[0] = 0;") >= 2, "换图入口清空上一张图的路线路径")
    user_tick = section(core, "static void editor_user_tick(void) {", "\n}\n")
    i_nm, i_nav = user_tick.find("nm_load_tick();"), user_tick.find("nav_edit_tick();")
    check(0 <= i_nm < i_nav, "同一拍先推进面网加载，再决定路线是否放行")

    print("[2] 路线等到面网节点就绪才安装")
    tick = section(nav, "void nav_edit_tick(void) {", "\n}\n")
    ready = section(tick, "if (n <= 0) {", "if (n != g_nedWaitN)")
    check("if (has_mesh && cfg_bool(\"nm_path\", 1) && !navfix_our_navmesh_ready())" in ready,
          "带可走面的成品路线在面网未就绪时继续等待")
    gate = tick.find("has_mesh && cfg_bool(\"nm_path\", 1) && !navfix_our_navmesh_ready()")
    check(0 <= gate < tick.find("ops = nav_apply_all(g);"),
          "等待位于后续解析、安装之前")
    check("else if (has_mesh && navfix_our_navmesh_ready())" in ready and "fast_ready = 1;" in ready,
          "面网就绪当拍放行，不额外等五拍")
    check("ucf_perf_log(\"nav.wait_navmesh ticks=%d ready=0\"" in nav,
          "等待有性能诊断出口")

    print("[3] 超时先装点图也会在面网就绪后补做接面网与抬点")
    late = section(nav, "static void nav_surface_late_tick(P g) {", "\n}\n")
    check(bool(late), "存在一次性面网补做入口")
    check("if (!g_nedLateSurface || !g || !g_nedApplied) return;" in late and
          "if (!navfix_our_navmesh_ready()) return;" in late,
          "只在路线已装且面网刚就绪时继续")
    check("links = nav_apply_nodelinks(g);" in late and "lifted = nav_lift_points_to_surface(g);" in late,
          "补做复用同一条接面网与抬点实现，不另写一套匹配规则")
    check("nav_floodfill(\"late-surface\");" in late and "bot_rebind_after_apply();" in late,
          "补做后重算连通分量并让 Bot 重新找路")
    check("g_nedLateSurface = 0;" in late.split("if (!navfix_our_navmesh_ready()) return;", 1)[-1],
          "尝试一次后清标记，不形成逐拍重试/重复建 NodeLink")
    check("g_nedLateSurface = nav_final_has_navmesh() && cfg_bool(\"nm_path\", 1) && !navfix_our_navmesh_ready();" in nav,
          "安装完成时记录：本应加载面网却尚未就绪")
    tick_lines = [ln.strip() for ln in tick.splitlines() if ln.strip()]
    check(bool(tick_lines) and tick_lines[-1] == "nav_surface_late_tick(g);",
          "已安装路线的后续拍检查补做条件")
    check(tick.count("g_nedLateSurface = 0;") >= 3, "换图、无点图、重新安装时清掉上一张图的补做标记")

    print("[4] 实际编译运行目录解析")
    gcc = find_gcc()
    if not gcc:
        print("  SKIP 没找到 gcc，跳过 C 侧运行")
    else:
        c_checks(gcc)

    print()
    if FAIL:
        print("FAILED %d check(s)" % len(FAIL))
        return 1
    print("OK: Storm final directory is visible to navmesh loader before route install; timeout repairs surface")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
