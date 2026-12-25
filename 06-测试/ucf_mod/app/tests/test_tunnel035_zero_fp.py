#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：死亡隧道035（level13）的 0 原生点图指纹与控制台登记的 n0-…0350 对齐。

2026-12-25 用户报：编辑中选死亡隧道，F2 路点菜单加普通路点弹
「加不了点：本图没有空槽位，也没有可写的点图草稿（测试包是别的图的）」。

根因链（日志 + 源码）：
  1) 迁移图原生只有 NavMeshGraph，没有 PointGraph；插件进图现场补一张 0 点图。
  2) 控制台给这张图登记的指纹是 n0-0000000000000350，grow 草稿写在
     edit\output\n0-0000000000000350.txt，启动时 UCF_FP 也是 …0350。
  3) nav_fp() 只对空图按点坐标异或，得 n0-…0000；nav_zero_grow_ready() 去找
     …0000.txt 找不到，nav_edit_tick 一直停在等 0 点图稳定的分支，草稿没载入。
  4) g_nedGrow=0，菜单加点走 nav_add_node 借原生空槽位；0 个原生点可借 → 拒绝。

修法：nav_fp() 在按节点算指纹之前先认本图（SP_BL 入口层出生点 y≈184.41 m），
直接返回登记指纹 …0350；认图扫描整个数组，出生点标记改过数组也能认出原生点。

跑法：python app/tests/test_tunnel035_zero_fp.py
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = HERE
while not os.path.isfile(os.path.join(ROOT, '.ucfroot')) and os.path.dirname(ROOT) != ROOT:
    ROOT = os.path.dirname(ROOT)

FAIL = []


def check(cond, what):
    print(('  OK   ' if cond else '  !!   ') + what)
    if not cond:
        FAIL.append(what)


def read(*parts):
    with open(os.path.join(ROOT, *parts), 'r', encoding='utf-8', errors='replace') as f:
        return f.read()


def main():
    nav = read('src', 'ed_nav.c')
    fp_at = nav.find('static void nav_fp(char* out, int cap) {')
    check(fp_at > 0, 'ed_nav.c 能找到 nav_fp()')
    fp = nav[fp_at:fp_at + 1400]
    m = re.search(r'static int nav_is_knife035\(void\) \{.*?\n\}', nav, re.S)
    check(bool(m), 'ed_nav.c 有 nav_is_knife035() 认图函数')
    body = m.group(0) if m else ''
    check('g_mmInstField' in body and '(char*)mm + 0x10' in body,
          '认图读 MapManager 实例的 SP_BL（+0x10）')
    check('for (i = 0; i < n; i++)' in body and '0x10 + i * 16' in body,
          '扫整个 SP_BL 数组，不假设原生点一定在 [0]')
    check('y > 184.0f && y < 184.8f' in body, '认图按入口层 y≈184.41 m 区分别的地图')
    hit = re.search(r'if \(nav_is_knife035\(\)\) \{ snprintf\(out, \(size_t\)cap, "(n0-[0-9a-f]{16})"\); return; \}', fp)
    check(bool(hit) and hit.group(1) == 'n0-0000000000000350', 'nav_fp() 给死亡隧道035 返回登记指纹 n0-…0350')
    check(fp.find('nav_is_knife035()') < fp.find('if (g_growSwapped && g_growArr)'),
          '认图在按节点/换出数组算指纹之前，grow 保存后不会退回 …0000')
    check('if (nav_is_desert205()) { snprintf(out, (size_t)cap, "n0-0000000000000205"); return; }' in fp,
          '沙漠灰205 的登记指纹保留')

    doc = json.loads(read('data', 'maps', '13_KnifeDownTD035死亡隧道035', 'edit', 'map.json'))
    check(doc['map']['fingerprint'] == 'n0-0000000000000350', '地图数据登记指纹 = n0-…0350')
    check(doc['map']['level'] == 'level13' and doc['map']['scene'] == 'KnifeDownTD035', '登记的是 level13 / KnifeDownTD035')

    mp = os.path.join(os.path.dirname(ROOT), 'CF原版2026', '死亡隧道-KNIFE_DOWNTD-RF035', 'work', 'unity', 'input', 'map_points.json')
    if os.path.isfile(mp):
        pts = json.load(open(mp, encoding='utf-8'))['spawn_points']
        bl = [p for p in pts if p['index'] % 2 == 1]            # 奇数源点写进 SP_BL
        ok = all(-16.0 < p['position'][0] < 16.0 and 184.0 < p['position'][1] < 184.8 and -16.0 < p['position'][2] < 16.0 for p in bl)
        check(len(bl) == 8 and ok, '迁移写入 SP_BL 的 8 个出生点全部落在认图范围内')
    else:
        print('  --   迁移输入 map_points.json 不在，跳过出生点范围核对')

    if FAIL:
        print('\nFAILED %d: %s' % (len(FAIL), FAIL))
        return 1
    print('\nOK: 死亡隧道035 空点图指纹 …0350 与 grow 草稿/登记文件一致')
    return 0


if __name__ == '__main__':
    sys.exit(main())
