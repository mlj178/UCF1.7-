#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Regression guard for the 2026-12-26 finished-map load optimization.

Measured before fix (Desert205, ucf_perf.log):
  ~1.25 s idle waiting for five zero-node heartbeats, then a 331 ms main-thread tick
  (route edges alone 284 ms). Fix: background preparse, immediate use for a
  plugin-created PointGraph, and one batched Connection[] allocation per node.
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
    nav = read(os.path.join("src", "ed_nav.c"))
    core = read(os.path.join("src", "ed_core.c"))
    print("[1] Finished route text is parsed on a worker before map entry")
    check("nav_precache_worker" in nav and "CreateThread(0, 0, nav_precache_worker" in nav,
          "background precache worker exists")
    check("nav_precache_start();" in core, "editor_start launches precache after pack_init")
    worker = body(nav, "static DWORD WINAPI nav_precache_worker", "void nav_precache_start")
    check("ucf_user_mode()" in worker and "_stricmp(subname, \"final\")" in worker,
          "precache targets read-only user-mode final routes only")
    check("InterlockedExchangePointer" in worker, "cache is published only after fully built")
    check("nav_precache_parse(route, p)" in worker, "worker parses into private heap records")
    hit = body(nav, "static void nav_edit_load(const char* path) {", "while (fgets(line, sizeof(line), f))")
    check("nav_precache_find(path)" in hit and "memcpy(g_ned, pre->ed" in hit,
          "main thread copies pre-parsed NAVED records on cache hit")
    check("precache.miss" in hit and "fopen(path, \"r\")" in hit,
          "cache miss or developer run keeps original synchronous parser")
    check("precache.hit" in hit and "precache.done" in nav and "precache.ready" in nav,
          "perf log exposes hit/miss and worker preparation time")
    print("[2] Synthetic finished map no longer sleeps for five heartbeats")
    tick = body(nav, "void nav_edit_tick(void) {", "\n}\n")
    ready = body(tick, "if (n <= 0) {", "if (n != g_nedWaitN)")
    check("ucf_user_mode() && g_pgSynthetic" in ready and "g_nedWaitN = n;" in ready,
          "plugin-created PointGraph with matched grow route is ready immediately")
    check("has_mesh && cfg_bool(\"nm_path\", 1) && !navfix_our_navmesh_ready()" in ready,
          "ANY map shipping a navmesh (Storm has native zero-node graph) waits for navmesh ready")
    check("else if (has_mesh && navfix_our_navmesh_ready())" in ready,
          "map with ready navmesh is released immediately even when PointGraph is not synthetic")
    check("else if (++g_nedZeroTicks < 5) return;" in ready,
          "native zero-node graphs without navmesh keep five-tick protection")
    check("g_nedZeroTicks < 40" in ready, "navmesh failure has a bounded timeout fallback")
    check("nav_final_has_navmesh" in nav and 'navmesh_auto.bin' in nav,
          "navmesh presence is checked against the matched final map folder")
    check("nav.fast_ready" in ready, "fast path is visible in perf log")
    print("[3] Pure grow edges use indexed planning and one managed array per node")
    batch = body(nav, "static int nav_apply_edges_grow_batch(P g, int n) {", "return failed ? 0 : ok;")
    check("nav_mm_mix" in nav and "kx[q] == key[k][0]" in batch, "endpoint lookup by exact millimetre hash")
    check("ids[k] = nav_find(g, pts[k], 0.35f)" in batch, "non-exact endpoints fall back to original nearest search")
    check("nav_batch_add(&adj[ia], ib, cost)" in batch and "nav_batch_del(&adj[ia], ib)" in batch,
          "directed add/delete semantics preserved in native adjacency builder")
    check("x_array_new(g_connCls, (unsigned)adj[i].n)" in batch and "nav_conn_bind(nd, nc)" in batch,
          "one Connection[] allocated and rooted per node, not once per edge")
    grow = body(nav, "static int nav_apply_grow(P g) {", "int nav_add_live(P g")
    check("!keep && g_growSwapped && made > 0 && nav_count(g) == made" in grow
          and "nav_apply_edges_grow_batch(g, made)" in grow,
          "batch path used only for initial pure-grow graphs")
    check("ops = nav_apply_edges_ex(g, 0);" in grow, "original per-edge path remains as fallback")
    check("edges.batch.plan" in nav and "edges.batch.install" in nav and "edges.batch.done" in nav,
          "perf log splits planning and managed-array installation")
    print()
    if FAIL:
        print("FAILED %d check(s)" % len(FAIL))
        return 1
    print("OK: finished-map loading is prepared early, installed immediately and batched")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
