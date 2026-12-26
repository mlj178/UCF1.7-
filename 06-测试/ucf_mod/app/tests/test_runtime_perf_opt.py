#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Regression guard for 2026-12-26 runtime performance work items 2-5.

2) crouch-walk must not enumerate bots on maps with zero crouch-walk nodes.
3) crouch-jump / crouch-walk / climb share one Bot snapshot per main-thread tick.
4) user-mode maps proven to have no walk surface are not probed every tick.
5) finished markers.txt is read ahead into memory; engine objects still created on main.
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, ".ucfroot")) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)
FAIL = []


def check(cond, what):
    print(("  OK   " if cond else "  !!   ") + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(ROOT, rel), "r", encoding="utf-8", errors="replace") as f:
        return f.read()


def body(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + len(start))
    return src[i:j] if j >= 0 else src[i:]


def main():
    probe = read(os.path.join("src", "ed_probe.c"))
    sample = read(os.path.join("src", "ed_sample.c"))
    markers = read(os.path.join("src", "ed_markers.c"))
    nav = read(os.path.join("src", "ed_nav.c"))
    vis = read(os.path.join("src", "ed_vis.c"))
    core = read(os.path.join("src", "ed_core.c"))
    head = read(os.path.join("src", "ucf.h"))

    print("[2] Empty crouch-walk table skips all Bot scanning")
    walk = body(sample, "void crouch_walk_tick(void) {", "/* IL2CPP 数组取第 idx")
    check("if (!cw_count()) return;" in walk, "crouch_walk_tick returns before throttle/FindObjects when g_cwN=0")
    check(walk.find("if (!cw_count()) return;") < walk.find("bots_shared_bots"), "guard precedes shared Bot lookup")
    check("int cw_count(void) { return g_cwN; }" in nav, "ed_nav exposes live crouch-walk table count")

    print("[3] One Bot snapshot per main tick, shared by three runtime features")
    shared = body(probe, "void bots_shared_reset(void)", "static void diag_gn")
    check("P* bots_shared_bots(int* out_n)" in shared and "g_botSharedValid" in shared,
          "ed_probe owns tick-local native Bot pointer cache")
    check("FindObjects" not in shared and "R_FINDOBJS" in shared and "BOT_SHARED_MAX" in shared,
          "shared cache performs the raw IL2CPP lookup once and stores up to64 pointers")
    check("P*   bots_shared_bots(int* out_n);" in head and "void bots_shared_reset(void);" in head,
          "shared snapshot API declared in ucf.h")
    check("bots_shared_reset();" in body(core, "void editor_tick(void) {", "if (ucf_user_mode())"),
          "editor_tick resets snapshot once per main-thread heartbeat")
    jump = body(sample, "void crouch_jump_tick(void) {", "void crouch_walk_tick(void) {")
    check("bots_shared_bots(&n)" in jump and "R_FINDOBJS" not in jump, "crouch-jump reuses shared list, no own enumeration")
    check("bots_shared_bots(&n)" in walk and "R_FINDOBJS" not in walk, "crouch-walk reuses shared list")
    climb = body(markers, "void climb_tick(void) {", "void climb_adjust(")
    check("P* bots = bots_shared_bots(&n);" in climb, "climb scan reuses shared Bot list")
    check(climb.count("R_FINDOBJS") == 1 and "g_plType" in climb, "climb keeps its once-per-500ms Player object lookup")
    check("g_climbScanAt || now - g_climbScanAt >= 500" in climb, "climb scan cadence unchanged")
    check("climb_process_one(g_climbBots[i]" in climb, "climb per-bot processing unchanged")

    print("[4] Missing walk surface: probe once in user mode")
    nm = body(vis, "void nm_load_tick(void) {", "\n}\n")
    check("if (stage >= 2) return;" in nm, "finished/failed/not-applicable stage exits before directory and file probes")
    missing = body(nm, "if (nn <= 0) {", "elog(\"nm: %s 没有 navmesh.bin")
    check("if (ucf_user_mode())" in missing and "stage = 2;" in missing, "user mode records definitive no-surface result once")
    check("return;" in missing, "no-surface path returns immediately")
    check("开发者/编辑中仍每拍重试" in nm, "developer/edit mode intentionally keeps retry")

    print("[5] Markers text read ahead; engine creation stays on main thread")
    cache = body(nav, "typedef struct NAVPRECACHE", "/* 与 nav_edit_load 的原始")
    check("nav_precache_read_raw" in cache and "rawLen" in cache and "nav_precache_raw" in cache,
          "existing background cache also stores raw marker text")
    worker = body(nav, "static DWORD WINAPI nav_precache_worker", "void nav_precache_start")
    check("snprintf(route, sizeof route, \"%s\\\\markers.txt\", sub)" in worker and "nav_precache_read_raw(route" in worker,
          "worker reads markers.txt for each final map before gameplay")
    load = body(markers, "int load_file(void) {", "elog(\"loaded %d markers")
    check("nav_precache_raw(g_file, &mlen)" in load and "from_mem" in load, "load_file consumes preloaded marker text")
    check("f = fopen(g_file, \"r\");" in load, "cache miss keeps original disk fallback")
    check("make_area_aid(" in load and "make_crouch(" in load and "make_climb(" in load,
          "marker engine objects are still created in original order on main thread")
    print()
    if FAIL:
        print("FAILED %d check(s)" % len(FAIL))
        return 1
    print("OK: runtime performance items 2-5 are present and preserve feature logic")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
