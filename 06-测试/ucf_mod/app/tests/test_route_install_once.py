#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""自检：路线只在进图时安装一次，运行期不做周期全量核对/自动重套（2026-12-26）。

背景：沙漠灰205 成品路线 3216 点 / 6172 条边，旧 nav_edit_tick 每 16 个 4 Hz 心跳
调一次 nav_needs_apply，grow 分支每条边两次线性 nav_find、每次扫全图节点，
单次约 3970 万次距离比较，主线程停顿约 120 ms，形成每约 4 秒一次的卡顿。

跑法：python app/tests/test_route_install_once.py
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
UCF_ROOT = HERE
while not os.path.isfile(os.path.join(UCF_ROOT, '.ucfroot')) and os.path.dirname(UCF_ROOT) != UCF_ROOT:
    UCF_ROOT = os.path.dirname(UCF_ROOT)

FAIL = []


def check(cond, what):
    print(('  OK   ' if cond else '  !!   ') + what)
    if not cond:
        FAIL.append(what)


def read(rel):
    with open(os.path.join(UCF_ROOT, rel), 'r', encoding='utf-8', errors='replace') as f:
        return f.read()


def section(src, start, end):
    i = src.find(start)
    if i < 0:
        return ''
    j = src.find(end, i + len(start))
    return src[i:j] if j >= 0 else src[i:]


def main():
    ed_nav = read(os.path.join('src', 'ed_nav.c'))
    ed_core = read(os.path.join('src', 'ed_core.c'))
    ed_state = read(os.path.join('src', 'ed_state.c'))
    ucf_h = read(os.path.join('src', 'ucf.h'))

    print('[1] 运行期深核对及重套分支已移除')
    for sym in ('nav_needs_apply', 'nav_exp_add', 'nav_exp_record', 'nav_exp_check',
                'g_navExp', 'nav_has_at'):
        check(sym not in ed_nav, 'ed_nav.c 不再引用 %s' % sym)
    tick = section(ed_nav, 'void nav_edit_tick(void) {', '\n}\n')
    check(bool(tick), '找到 nav_edit_tick 函数体')
    check('nav_needs_apply' not in tick and 'probe % 16' not in tick,
          'nav_edit_tick 没有周期探针')
    check('re-applied' not in tick and '"re-apply"' not in tick,
          'nav_edit_tick 没有自动重套路径')
    check(tick.count('nav_apply_all(g)') == 1 and 'g_nedApplied = 1' in tick,
          'nav_edit_tick 只保留初次套用这一处 nav_apply_all')
    check('NAV_EXP_MAX' not in ucf_h and 'NAVEXP' not in ucf_h,
          'ucf.h 清掉期望边表的死定义')

    print('[2] 进图一次安装仍完整')
    check('if (!g_nedApplied) {' in tick, '保留未套用时的进图安装分支')
    check('if (g != g_nedGraph) {' in tick and 'g_nedApplied = 0;' in tick,
          '换图/PointGraph 对象更换会重置套用状态')
    check('ops = nav_apply_all(g);' in tick, '进图安装仍调用 nav_apply_all')
    check('g_nedApplied = 1;' in tick and tick.rfind('g_nedApplied = 1;') > tick.rfind('ops = nav_apply_all(g);'),
          '安装成功后置 g_nedApplied=1，后续 tick 不重装')
    check('static int nav_apply_all(P g);' in ed_nav and 'static int nav_apply_grow(P g)' in ed_nav,
          '套用链 nav_apply_all -> nav_apply_grow 仍在')

    print('[3] 普通用户身份也走进图安装，但不跑深核对')
    user_tick = section(ed_core, 'static void editor_user_tick(void) {', '\n}\n')
    check('nav_edit_tick();' in user_tick, 'editor_user_tick 仍调用 nav_edit_tick（负责进图安装）')
    expect_doc = '只记基线' in section(ed_state, 'int g_nedExpect;', '\n')
    check(expect_doc, 'g_nedExpect 注释明确当前只记基线、不做运行期检测')

    print()
    if FAIL:
        print('FAILED %d check(s):' % len(FAIL))
        for f in FAIL:
            print('  - ' + f)
        raise SystemExit(1)
    print('OK: route is installed once per map entry; periodic deep check/reapply is gone')


if __name__ == '__main__':
    main()
