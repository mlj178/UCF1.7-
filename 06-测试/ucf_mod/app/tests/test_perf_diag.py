#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Static guard for the opt-in performance diagnostics (2026-12-26).

The diagnostic DLL is built with -DUCF_PERF_ALWAYS=1 via build.ps1 -PerfDiag.
Production builds keep the probes dormant unless UCF_PERF_LOG=1 is set.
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


def main():
    perf = read(os.path.join("src", "ucf_perf.c"))
    cfg_h = read(os.path.join("src", "cfg.h"))
    plugin = read(os.path.join("src", "plugin.c"))
    build = read(os.path.join("app", "tools", "build.ps1"))
    print("[1] Dedicated log is opt-in and independent of normal user logging")
    check("UCF_PERF_LOG" in perf and "UCF_PERF_ALWAYS" in perf, "env switch + diagnostic build switch")
    check("ucf_perf.log" in perf and 'fopen(g_perfPath, "a")' in perf, "separate append-only perf log")
    check("UCF_PERF_DIR" in perf and "UCFMod" in perf and "LOCALAPPDATA" in perf, "installed user fallback under LocalAppData")
    check("fclose(f);" in perf, "every completed line is flushed before returning")
    check("perf_env1" not in perf and "正式构建：编译期永久关闭" in perf and "g_perfOn = 0;" in perf,
          "normal production build is permanently off at compile time, no env switch or file creation")
    check("ucf_perf_init(gDir);" in plugin and 'ucf_perf_session("boot");' in plugin, "DllMain starts session")
    check("ucf_perf_init(" in cfg_h, "public declarations live in cfg.h")
    check("'ucf_perf.c'" in build and "-DUCF_PERF_ALWAYS=1" in build and "[switch]$PerfDiag" in build,
          "build.ps1 has isolated diagnostic switch")
    print("[2] Main-thread suspects carry timestamps and stage durations")
    navfix = read(os.path.join("src", "navfix.c"))
    core = read(os.path.join("src", "ed_core.c"))
    nav = read(os.path.join("src", "ed_nav.c"))
    fx = read(os.path.join("src", "rf035_fx.c"))
    vis = read(os.path.join("src", "ed_vis.c"))
    markers = read(os.path.join("src", "ed_markers.c"))
    sample = read(os.path.join("src", "ed_sample.c"))
    for src, token, label in (
        (navfix, "hb.enter", "heartbeat arrival + gap"),
        (navfix, "tick.parts", "scene/editor/rf split"),
        (navfix, "msg.inject", "WM_UCF_INJECT plugin_tick duration"),
        (core, "user.tick", "user tick split"),
        (nav, "grow.addnodes.progress", "AddNode progress"),
        (nav, "grow.edges.done", "edge apply duration"),
        (nav, "grow.refresh", "Rebuild duration"),
        (nav, "nav.lift_surface", "lift-to-surface duration"),
        (nav, "nav.floodfill", "floodfill duration"),
        (nav, "nav.install.done", "route install total"),
        (fx, "rf.lights.progress", "lights progress"),
        (fx, "rf.belt.end", "belt init duration"),
        (fx, "rf.spawn.end", "RF init duration"),
        (vis, "nm.init_nodes", "navmesh initialize nodes duration"),
        (vis, "nm.scan ms=", "navmesh scan duration"),
        (markers, "climb.scan", "climb object scan duration"),
        (sample, "crouchjump.scan", "crouch jump scan duration"),
        (sample, "crouchwalk.scan", "crouch walk scan duration"),
    ):
        check(token in src, label)
    print()
    if FAIL:
        print("FAILED %d check(s)" % len(FAIL))
        return 1
    print("OK: performance diagnostics cover startup, heartbeat and main-thread stages")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
