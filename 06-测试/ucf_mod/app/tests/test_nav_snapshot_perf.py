#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Regression guard: entering a native map must not run quadratic diagnostics.

2026-12-26 ucf_perf.log on TransportShip (786 native nodes):
  nav.base_snapshot = 13,492.620 ms; whole main-thread tick = 13,619.026 ms.
  nav_conn_stats enumerated ~308,505 node pairs only to print a log line.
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


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ""
    j = src.find(end, i + len(start))
    return src[i:j] if j >= 0 else src[i:]


def main():
    nav = read(os.path.join("src", "ed_nav.c"))
    take = section(nav, "static void nav_base_take(P g) {", "\n}\n")
    restore = section(nav, "int nav_base_restore(P g) {", "\n}\n")
    tick = section(nav, "void nav_edit_tick(void) {", "\n}\n")
    print("[1] Hot-path health statistics are gone")
    check("static void nav_conn_stats" not in nav and "nav_conn_stats(g" not in nav,
          "ed_nav.c no longer defines or calls nav_conn_stats")
    check(bool(take) and "nav_conn_has" not in take, "base snapshot does not compare node pairs")
    check(bool(take) and "calloc" in take and "memcpy" in take, "base snapshot still copies native nodes/connections")
    check(bool(take) and "base snapshot taken (%d nodes)" in take, "snapshot emits only the cheap node count log")
    check(bool(restore) and "nav_conn_has" not in restore and "pairs=" not in restore,
          "base restore does not recount every pair")
    print("[2] User role leaves untouched native maps alone")
    check(bool(tick) and "if (ucf_user_mode() && !g_nedPath[0])" in tick,
          "no matched final route + user role + no test pack takes bypass")
    bypass_start = tick.find("if (ucf_user_mode() && !g_nedPath[0])")
    bypass_end = tick.find("if (!nav_file_is_grow(g_nedPath))", bypass_start)
    bypass = tick[bypass_start:bypass_end] if bypass_start >= 0 and bypass_end > bypass_start else ""
    check("g_nedApplied = 1;" in bypass and "nav.bypass" in bypass, "bypass marks installed once and leaves a perf trace")
    check("nav_base_take" in tick and "nav_base_take(g)" in tick[bypass_end:],
          "fallback snapshot remains after the bypass for the paths that need it")
    check("if (!ucf_user_mode()) nav_base_take(g);" in tick, "mismatched test-pack skip does not snapshot for user role")
    print("[3] Packed grow maps and developer tools remain available")
    check("if (g_nedGrow && g_packName[0])" in nav, "grow route branch remains")
    check("if (!ucf_user_mode()) nav_base_take(g);" in tick, "developer/test-pack snapshot path preserved")
    check("nav_apply_all(g)" in tick and "g_nedApplied = 1;" in tick, "route apply still runs for matched maps")
    print()
    if FAIL:
        print("FAILED %d check(s)" % len(FAIL))
        return 1
    print("OK: native-map snapshot stall is removed from the hot path")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
