#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：RF035 死亡隧道原生 LockVelocityArea 贴面加速带 + Ctrl+V 可视化（2026-12-25）。

复用的原版机制来自生化酒店 level8：LockVelocityArea.OnTriggerStay -> PlayerVelocity.SetMapDash。
2026-12-25 轨迹复查后，触发体从贯穿体积改为与可见橙带/黄箭头同边界的贴面薄板。
本自检只读源码常量并做纯 Python 几何校验，不需要启动游戏。
"""
import math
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


def read(*p):
    with open(os.path.join(ROOT, *p), 'r', encoding='utf-8', errors='replace') as f:
        return f.read()


def const(src, name):
    m = re.search(r'^#define\s+' + re.escape(name) + r'\s+([0-9.]+)f?', src, re.M)
    return float(m.group(1)) if m else None


def wrap(a):
    return (a + math.pi) % (2.0 * math.pi) - math.pi


def main():
    belt = read('src', 'rf035_belt.c')
    fx = read('src', 'rf035_fx.c')
    vis = read('src', 'ed_vis.c')
    bld = read('app', 'tools', 'build.ps1')
    check("'rf035_belt.c'" in bld, '构建脚本已编入 rf035_belt.c')
    check('rf035_belt_scene_reset' in fx and 'rf035_belt_tick(1)' in fx, 'rf035_fx 进图检测后启用加速带、换图释放句柄')
    check('find_cls("", "LockVelocityArea")' in belt and 'R_ADDCOMP' in belt and 'R_IS_TRIGGER' in belt,
          '运行期 AddComponent 原生 LockVelocityArea + 把 BoxCollider 设成触发器')
    check('(char*)comp + 0xC' in belt and '(char*)comp + 0x10' in belt and '(char*)comp + 0x14' in belt,
          '写原生字段 speed@0xC / lockTime@0x10 / saveVelY@0x14')
    check('R_DESTROY' in belt and 'x_gchandle_free' in belt, '失败回滚和切图释放句柄')

    n = int(const(belt, 'RFB_LANES') or 0)
    ns = int(const(belt, 'RFB_SHAFT_STRIPS') or 0)
    check(n == 36 and ns == 12, '漏斗 36 条径向带 + 竖筒 12 条贴壁竖带')
    check('#define RFB_TOTAL (RFB_LANES + RFB_SHAFT_STRIPS)' in belt and
          'g_rfb.n == RFB_TOTAL' in belt and 'go[RFB_TOTAL]' in belt,
          '总计 48 个原生 LockVelocityArea 条带，数组与生效计数按总数校验')
    check('UCF_RF035_Belt_Lane_%02d' in belt and 'UCF_RF035_Belt_Shaft_%02d' in belt,
          '每条漏斗带、每条竖筒带各有独立原生触发对象')
    check('RFB_SHAFT_HALF_W  6.00f' not in belt and 'RFB_SHAFT_TOP' not in belt and 'RFB_SHAFT_BOT' not in belt,
          '旧的 12x12 m 竖井中心大盒与旧高度边界已删除')

    r_out = const(belt, 'RFB_LANE_R_OUT')
    r_in = const(belt, 'RFB_LANE_R_IN')
    hw = const(belt, 'RFB_LANE_HALF_W')
    thick = const(belt, 'RFB_LANE_THICK')
    raise_ = const(belt, 'RFB_LANE_RAISE')
    vis_off = const(belt, 'RFB_VIS_OFF')
    speed = const(belt, 'RFB_LANE_SPEED')
    lock = const(belt, 'RFB_LANE_LOCK')
    check(abs(r_out - 13.42) < 1e-6 and abs(r_in - 7.04) < 1e-6 and abs(hw - 0.19) < 1e-6,
          '漏斗触发条带的径向 r=7.04..13.42、半宽 0.19 m 与绘制橙带共用同一组常量')
    check(abs(thick - 0.48) < 1e-6 and abs(raise_ - 0.16) < 1e-6 and vis_off == 0.06,
          '漏斗触发器是沿法线抬 0.16 m、总厚 0.48 m 的薄板，不再从 y168.25 贯穿到 183')
    check(speed == 15.0 and lock == 1.0, '漏斗沿箭头坡向速度 15 m/s、lockTime=1.0 s')
    check('slopeSpeed' not in belt and
          'RFB_LANE_SPEED, RFB_LANE_LOCK, 0, i == 0 ? &f0 : 0' in belt,
          '漏斗 saveVelY=0，传入的原生向量保留 forward.y 向下分量，不再只写水平速度')
    check('f0.x * (-cth) + f0.y * (-sth) < 0.98f' in belt,
          '漏斗创建后实查 forward，必须沿锥面向下并朝轴心，否则整批回滚')

    sr = const(belt, 'RFB_SHAFT_R')
    stop = const(belt, 'RFB_SHAFT_Y_TOP')
    sbot = const(belt, 'RFB_SHAFT_Y_BOT')
    shw = const(belt, 'RFB_SHAFT_HALF_W')
    sthick = const(belt, 'RFB_SHAFT_THICK')
    sspeed = const(belt, 'RFB_SHAFT_SPEED')
    slock = const(belt, 'RFB_SHAFT_LOCK')
    check(abs(sr - 6.62) < 1e-6 and abs(shw - 0.115) < 1e-6 and abs(sthick - 0.48) < 1e-6,
          '竖筒触发器每段宽 0.23 m、径向厚 0.48 m，中心半径 6.62 m 贴在管内壁')
    check(abs(stop - 168.2) < 1e-6 and abs(sbot - 24.1) < 1e-6,
          '竖筒触发高度 y=24.1..168.2 与可视橙带相同，不覆盖井道中央空气')
    check(sspeed == 22.5 and slock == 0.5, '竖筒出口段 speed=22.5、lockTime=0.5')
    check('RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, 0, i == 0 ? &fs : 0' in belt,
          '竖筒段 saveVelY=0，只有贴到竖带才把速度向下锁定')
    check('euler.x = 90.0f' in belt and 'e.x = -90.0f' in belt and 'fs.y > -0.5f' in belt and 'f2.y > -0.5f' in belt,
          '竖筒薄板本地 +Z 实查朝下，反向时自动翻 -90 度并再次校验')
    check('UCF_RF035_BELT' in belt, '提供 UCF_RF035_BELT=0 关闭开关便于对照测试')

    check('rfb_cone_pt(phi, RFB_LANE_R_OUT, -hw, RFB_VIS_OFF)' in belt and
          'RFB_LANE_R_IN, hw, RFB_VIS_OFF' in belt and 'float hw = RFB_LANE_HALF_W' in belt,
          'Ctrl+V 橙带直接使用触发器的 R_OUT/R_IN/HALF_W/VIS_OFF，视觉与作用边界不会漂移')
    check('rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, -hw, RFB_VIS_OFF)' in belt and
          'RFB_SHAFT_Y_BOT, hw, RFB_VIS_OFF' in belt and 'float hw = RFB_SHAFT_HALF_W' in belt,
          '竖筒橙带与触发器共用条数、半径、宽度和高度常量')
    check('rf035_belt_draw_vis();' in vis and 'vis_flush_tunnel_belt' in vis and
          'vis_flush_mesh("vis_rf035_belt", slot, items)' in vis,
          '加速带网格接入 vis_rebuild 与 g_visObj，由 Ctrl+V 统一显隐')
    check('vis_flush_tunnel_belt(7, 1)' in belt and 'vis_flush_tunnel_belt(4, 2)' in belt,
          '可视化保持橙色带面 + 黄色向下箭头两层')

    # 以下用源码常量按原版 18 边 PhysicsBSP 锥面/筒壁做几何核验，不依赖游戏进程。
    top_r = const(belt, 'RFB_CONE_TOP_R')
    top_y = const(belt, 'RFB_CONE_TOP_Y')
    bot_r = const(belt, 'RFB_CONE_BOT_R')
    bot_y = const(belt, 'RFB_CONE_BOT_Y')
    slope = (top_y - bot_y) / (top_r - bot_r)
    theta = math.atan(slope)
    cth, sth = math.cos(theta), math.sin(theta)
    r_mid = (r_out + r_in) * 0.5
    y_mid = bot_y + (r_mid - bot_r) * slope
    length = (r_out - r_in) / cth
    half_t = thick * 0.5
    # 漏斗理想锥面的下坡箭头方向（phi=0 时朝 -X 并向下）与自由空间法线。
    arrow_dir = (-cth, -sth, 0.0)
    outward_n = (-sth, cth, 0.0)
    v_full = tuple(speed * q for q in arrow_dir)
    check(abs(sum(q * q for q in arrow_dir) - 1.0) < 1e-9 and abs(v_full[1] + speed * sth) < 1e-9,
          '箭头方向 forward=(-cosθ,-sinθ,0)，θ=%.3f°，传给 SetMapDash 的向量=(%.2f, %.2f, 0.00)' %
          (math.degrees(theta), v_full[0], v_full[1]))
    check(abs(sum(v_full[k] * outward_n[k] for k in range(3))) < 1e-9 and v_full[1] < -10.0,
          '漏斗锁定速度 %.2f m/s 沿坡面切向（法向分量 0），竖直向下 %.2f m/s，不再被水平甩出斜面' %
          (speed, -v_full[1]))
    legacy_h = (-15.0, 0.0, 0.0)
    legacy_normal = sum(legacy_h[k] * outward_n[k] for k in range(3))
    check(legacy_normal > 10.0,
          '旧 saveVelY=1 只剩水平速度时，沿外法线分量 +%.2f m/s，会把角色推离锥面（回归原因）' % legacy_normal)
    check(abs(sr - (bot_r - vis_off)) < 1e-6 and abs((stop - sbot) - (168.2 - 24.1)) < 1e-6,
          '竖筒盒半径/上下端与橙色竖带坐标一致')

    # 实际物理面是半径到顶点、边心距为 r*cos(10°) 的 18 边锥。对每条显示带覆盖的
    # 水平采样点求多边形面上的真实高度，再投到对应倾斜 OBB 的本地坐标。
    facet_cos = math.cos(math.radians(10.0))
    a_bot, a_top = bot_r * facet_cos, top_r * facet_cos
    m_facet = (top_y - bot_y) / (a_top - a_bot)
    centers = [math.radians(-80.0 + 20.0 * k) for k in range(18)]
    max_abs_yl = max_abs_xl = max_abs_zl = 0.0
    min_slack_y = min_slack_x = min_slack_z = 9.0
    vis_max_abs_yl = 0.0
    max_world_y = -1e9
    for i in range(n):
        phi = 2.0 * math.pi * i / n
        c, s = math.cos(phi), math.sin(phi)
        er = (c, 0.0, s)
        et = (-s, 0.0, c)
        nrm = (-sth * c, cth, -sth * s)
        down = (-cth * c, -sth, -cth * s)
        cx = (r_mid - sth * raise_) * c
        cy = y_mid + cth * raise_
        cz = (r_mid - sth * raise_) * s
        for sx in (-hw, hw):
            for sy in (-half_t, half_t):
                for sz in (-length * 0.5, length * 0.5):
                    wy = cy + sy * nrm[1] + sz * down[1]
                    max_world_y = max(max_world_y, wy)
        for ri in range(21):
            r = r_in + (r_out - r_in) * ri / 20.0
            for ti in range(21):
                t = -hw + 2.0 * hw * ti / 20.0
                px, pz = r * er[0] + t * et[0], r * er[2] + t * et[2]
                ang = math.atan2(pz, px)
                cc = min(centers, key=lambda q: abs(wrap(ang - q)))
                delta = abs(wrap(ang - cc))
                a = math.hypot(px, pz) * math.cos(delta)
                py = bot_y + (a - a_bot) * m_facet
                dx, dy, dz = px - cx, py - cy, pz - cz
                xl = dx * et[0] + dz * et[2]
                yl = dx * nrm[0] + dy * nrm[1] + dz * nrm[2]
                zl = dx * down[0] + dy * down[1] + dz * down[2]
                max_abs_yl = max(max_abs_yl, abs(yl))
                if 0 < ri < 20 and 0 < ti < 20:
                    max_abs_xl = max(max_abs_xl, abs(xl))
                    max_abs_zl = max(max_abs_zl, abs(zl))
                    min_slack_y = min(min_slack_y, half_t - abs(yl))
                    min_slack_x = min(min_slack_x, hw - abs(xl))
                    min_slack_z = min(min_slack_z, length * 0.5 - abs(zl))
        # 可视化橙带（理想锥面上方 vis_off）的横向边缘也必须落在这个接触盒内。
        rr = r_out - (slope / math.sqrt(1.0 + slope * slope)) * vis_off
        ny = 1.0 / math.sqrt(1.0 + slope * slope)
        for ti in range(21):
            t = -hw + 2.0 * hw * ti / 20.0
            py = top_y - (top_r - r_out) * slope + ny * vis_off
            px, pz = rr * c - s * t, rr * s + c * t
            dx, dy, dz = px - cx, py - cy, pz - cz
            yl = dx * nrm[0] + dy * nrm[1] + dz * nrm[2]
            vis_max_abs_yl = max(vis_max_abs_yl, abs(yl))

    check(max_abs_yl < half_t - 0.05,
          '36 条斜坡薄板都包住真实 18 边锥面采样点（法向最大偏移 %.3f < 半厚 %.2f m）' % (max_abs_yl, half_t))
    check(min_slack_y > 0.05 and min_slack_x > 0.015 and min_slack_z > 0.05,
          '带面内部采样有接触余量：法向 %.3f m / 切向 %.3f m / 坡向 %.3f m' %
          (min_slack_y, min_slack_x, min_slack_z))
    check(vis_max_abs_yl < half_t - 0.05,
          'Ctrl+V 橙带中心面也在对应触发盒厚度内（法向偏移 %.3f < 半厚 %.2f m）' % (vis_max_abs_yl, half_t))
    deck_under = 182.132  # R27 surface 1 平台底面
    check(max_world_y < 182.0 and deck_under - max_world_y > 0.50,
          '漏斗薄板最高点 y=%.3f，离上层平台底面 y=%.3f 有 %.3f m，不再误抓平台上的人' %
          (max_world_y, deck_under, deck_under - max_world_y))

    # 竖筒真实内壁是外接圆 r=6.68 的 18 边筒，壁半径在边心距 6.578..顶点 6.68 间。
    wall_min, wall_max = bot_r * facet_cos, bot_r
    slab_in, slab_out = sr - sthick * 0.5, sr + sthick * 0.5
    check(slab_in > 1.0 and slab_in < wall_min - 0.15 and slab_out > wall_max,
          '竖筒薄板径向 %.3f..%.3f m 跨过真实筒壁 %.3f..%.3f m，向井内伸出 %.3f m 供贴壁接触，中心仍空' %
          (slab_in, slab_out, wall_min, wall_max, wall_min - slab_in))

    old_cone_section = 3.00 * 14.75
    new_cone_section = (2.0 * hw) * thick
    old_shaft_section = 12.0 * 12.0
    new_shaft_section = ns * (2.0 * shw) * sthick
    check(new_cone_section / old_cone_section < 0.01 and new_shaft_section / old_shaft_section < 0.01,
          '截面面积较旧厚柱体收缩到 1%% 以内：漏斗 %.2f%%，竖筒 12 条合计 %.2f%%' %
          (new_cone_section / old_cone_section * 100.0, new_shaft_section / old_shaft_section * 100.0))

    if FAIL:
        print('\nFAILED %d: %s' % (len(FAIL), FAIL))
        return 1
    print('\nOK: 隧道加速带贴面范围、坡向速度向量、接触余量、平台避让与 Ctrl+V 接线自检通过（实机手感由用户验证）')
    return 0


if __name__ == '__main__':
    sys.exit(main())
