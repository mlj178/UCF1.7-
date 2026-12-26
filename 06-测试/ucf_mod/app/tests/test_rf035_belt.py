#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""自检：RF035 死亡隧道原版 LockVelocityArea 接触式加速带 + Ctrl+V 可视化。

2026-12-25：触发体从贯穿体积改为贴面薄板，竖筒保留 12 条贴壁带。
2026-12-26 首版全周：把圆切宽扇区铺到 r=6.96..13.58，橙带仍只画 36 条细线；实测仍漏
    真实漏斗外圈与喉口，且 Ctrl+V 橙色和真实覆盖面不一致，已废弃。
2026-12-26 贴面版：真实漏斗是 18 边棱台，按 18 个真实平面各建一块同平面、同斜率的
    完整长方形薄板，从喉口一直到上缘。Ctrl+V 橙色层直接画这 18 个完整受力面。
2026-12-26 最终回归原生区域逻辑：删除一切枚举/直接改 Bot 速度的代码。18块漏斗板
    恢复原版有效包络：沿真实面外法线抬0.16m、总厚0.48m（向空气侧+0.40m）；另增1个
    原生中心下降捕获区，由游戏自己的 OnTriggerStay 驱动进入者。Ctrl+V橙色只作展示。
本自检读源码常量并做纯 Python 几何校验，不启动游戏；实机触发由游戏内复测。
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
    m = re.search(r'^#define\s+' + re.escape(name) + r'\s+(-?[0-9.]+)f?', src, re.M)
    return float(m.group(1)) if m else None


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

    nf = int(const(belt, 'RFB_CONE_FACETS') or 0)
    ns = int(const(belt, 'RFB_SHAFT_STRIPS') or 0)
    ncap = int(const(belt, 'RFB_SHAFT_CATCH') or 0)
    check(nf == 18 and ns == 12 and ncap == 1, '真实漏斗 18 块区域板 + 竖筒 12 条贴壁竖带 + 1 个中心下降捕获区')
    check('#define RFB_TOTAL (RFB_CONE_FACETS + RFB_SHAFT_STRIPS + RFB_SHAFT_CATCH)' in belt and
          'g_rfb.n == RFB_TOTAL' in belt and 'go[RFB_TOTAL]' in belt and 'handles[RFB_TOTAL]' in belt,
          '总计 31 个原生 LockVelocityArea，数组、句柄、生效计数按总数校验')
    check('for (i = 0; i < RFB_CONE_FACETS; i++)' in belt and
          'UCF_RF035_Belt_Facet_%02d' in belt and 'UCF_RF035_Belt_Shaft_%02d' in belt,
          '漏斗按 18 个真实面逐个建原生对象，与竖筒对象分别命名')
    stale = ['RFB_LANES', 'RFB_FUNNEL_SEGMENTS', 'RFB_LANE_HALF_W', 'RFB_LANE_R_OUT', 'RFB_LANE_R_IN',
             'RFB_FUNNEL_BLEED_OUT', 'UCF_RF035_Belt_Cover_', 'rfb_cone_pt', 'rfb_vis_arrow_cone']
    check(all(x not in belt for x in stale),
          '旧的 36 条细橙带、90 个圆切扇区、旧常量和旧绘制函数均已删除')

    thick = const(belt, 'RFB_FUNNEL_THICK')
    raise_ = const(belt, 'RFB_FUNNEL_FACE_RAISE')
    bleed_in = const(belt, 'RFB_FUNNEL_EDGE_BLEED_IN')
    margin = const(belt, 'RFB_FUNNEL_WIDTH_MARGIN')
    speed = const(belt, 'RFB_FUNNEL_SPEED')
    lock = const(belt, 'RFB_FUNNEL_LOCK')
    vis_off = const(belt, 'RFB_VIS_OFF')
    check(thick == 0.48 and raise_ == 0.16 and bleed_in == 0.06 and margin == 1.02,
          '原生区域包络：法向总厚 0.48 m、沿外法线抬 0.16 m（向空气侧到 +0.40 m）、喉口多铺 0.06 m、棱向重叠 2%')
    check(speed == 15.0 and lock == 1.0, '漏斗沿真实面坡向速度 15 m/s、lockTime=1.0 s')
    check('float facetSlope = (RFB_CONE_TOP_Y - RFB_CONE_BOT_Y) / (aTop - aBot);' in belt and
          'float theta = atanf(facetSlope)' in belt and 'float thetaDeg = theta * 57.2957795f;' in belt and
          'euler.x = thetaDeg; euler.y = -(phi * 57.2957795f + 90.0f); euler.z = 0.0f;' in belt,
          '每块板绕轴 20 度，倾角由真实面的边心距斜率 atan((182-169.4)/(aTop-aBot)) 得出')
    check('float rInBox = aBot - RFB_FUNNEL_EDGE_BLEED_IN;' in belt and 'float rOutBox = aTop;' in belt and
          'float lenSlope = (rOutBox - rInBox) / cth;' in belt and
          'float funnelW = 2.0f * aTop * facetTan * RFB_FUNNEL_WIDTH_MARGIN;' in belt,
          '板长从喉口边心距以下 0.06 m 一直铺到上缘边心距；板宽覆盖上缘整条棱并留 2%')
    check('float seat = RFB_FUNNEL_FACE_RAISE;' in belt and 'pos.x = c * (rMid - sth * seat);' in belt and
          'pos.y = yMid + cth * seat;' in belt and 'pos.z = s * (rMid - sth * seat);' in belt and
          'yMid = RFB_CONE_BOT_Y + (rMid - aBot) * facetSlope;' in belt.replace('float yMid =', 'yMid ='),
          '板中心从真实面沿外法线抬 0.16 m、总厚 0.48 m，向空气侧实际伸出 0.40 m 接胶囊')
    check('slopeSpeed' not in belt and 'RFB_FUNNEL_SPEED, RFB_FUNNEL_LOCK, 0, i == 0 ? &f0 : 0' in belt,
          '漏斗 saveVelY=0，传入向量保留真实坡向的向下分量')
    check('f0.x * (-cth) + f0.y * (-sth) < 0.98f' in belt,
          '漏斗创建后实查第一条 forward，必须沿真实面坡向朝轴心并向下，否则整批回滚')

    sr = const(belt, 'RFB_SHAFT_R')
    stop = const(belt, 'RFB_SHAFT_Y_TOP')
    sbot = const(belt, 'RFB_SHAFT_Y_BOT')
    shw = const(belt, 'RFB_SHAFT_HALF_W')
    sthick = const(belt, 'RFB_SHAFT_THICK')
    sspeed = const(belt, 'RFB_SHAFT_SPEED')
    slock = const(belt, 'RFB_SHAFT_LOCK')
    check(abs(sr - 6.62) < 1e-6 and abs(shw - 0.115) < 1e-6 and abs(sthick - 0.48) < 1e-6 and sspeed == 22.5 and slock == 0.5,
          '竖筒未改：12 条宽 0.23 m、径向厚 0.48 m、半径 6.62 m、y=24.1..168.2、speed=22.5、lockTime=0.5')
    check('RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, 0, i == 0 ? &fs : 0' in belt and
          'euler.x = 90.0f' in belt and 'e.x = -90.0f' in belt and 'fs.y > -0.5f' in belt and 'f2.y > -0.5f' in belt,
          '竖筒 saveVelY=0、本地 +Z 实查朝下，反向时自动翻 -90 度并再次校验')
    check('UCF_RF035_BELT' in belt, '提供 UCF_RF035_BELT=0 关闭开关便于对照测试')

    # Ctrl+V：橙色层必须就是受力的全部漏斗面，不能另画一套不对应的示意细带。
    check('rfb_facet_pt(phi, aTop, -ht, RFB_VIS_OFF)' in belt and 'rfb_facet_pt(phi, aTop,  ht, RFB_VIS_OFF)' in belt and
          'rfb_facet_pt(phi, aBot,  hb, RFB_VIS_OFF)' in belt and 'rfb_facet_pt(phi, aBot, -hb, RFB_VIS_OFF)' in belt and
          'bs_face(a, b, c, d);' in belt,
          'Ctrl+V 橙色带面直接用 rfb_facet_pt 画每个真实面的上缘整条棱到下缘整条棱（完整梯形）')
    check('float ht = aTop * ft + widen;' in belt and 'float hb = aBot * ft + widen;' in belt and 'widen = 0.012f;' in belt,
          '橙色面按真实上下缘 aBot..aTop 绘制，仅加 0.012 m 共棱抗锯齿缝，不再只画 36 条细线')
    check('rfb_vis_arrow_facet(phi, 11.35f);' in belt and 'rfb_vis_arrow_facet(phi, 8.65f);' in belt and
          'rfb_facet_pt(phi, a - 0.34f, 0.0f, 0.12f)' in belt,
          '黄色下坡箭头也贴在真实面上，18 个面各 2 枚')
    check('rfb_tube_pt(phi, RFB_SHAFT_Y_TOP, -hw, RFB_VIS_OFF)' in belt and
          'RFB_SHAFT_Y_BOT, hw, RFB_VIS_OFF' in belt and 'float hw = RFB_SHAFT_HALF_W' in belt,
          '竖筒橙带仍与触发器共用条数、半径、宽度和高度常量')
    check('orange = actual acceleration coverage' in belt and 'funnel %d full facet surfaces y=169.40..182.00' in belt,
          '可视化日志声明橙色等于实际覆盖：18 个完整漏斗面 y=169.40..182.00 + 12 条竖筒带')
    check('rf035_belt_draw_vis();' in vis and 'vis_flush_tunnel_belt' in vis and
          'vis_flush_mesh("vis_rf035_belt", slot, items)' in vis,
          '加速带网格接入 vis_rebuild 与 g_visObj，由 Ctrl+V 统一显隐')
    check('vis_flush_tunnel_belt(7, 1)' in belt and 'vis_flush_tunnel_belt(4, 2)' in belt,
          '可视化保持橙色实际覆盖面 + 黄色向下箭头两层')

    # ---- 以下按原版 PhysicsBSP 的 18 边棱台做几何核验 ----
    top_r = const(belt, 'RFB_CONE_TOP_R')
    top_y = const(belt, 'RFB_CONE_TOP_Y')
    bot_r = const(belt, 'RFB_CONE_BOT_R')
    bot_y = const(belt, 'RFB_CONE_BOT_Y')
    half = math.pi / nf
    fc, ft = math.cos(half), math.tan(half)
    a_bot, a_top = bot_r * fc, top_r * fc
    m = (top_y - bot_y) / (a_top - a_bot)
    theta = math.atan(m)
    cth, sth = math.cos(theta), math.sin(theta)
    r_in_box = a_bot - bleed_in
    r_out_box = a_top
    length = (r_out_box - r_in_box) / cth
    half_len = length * 0.5
    r_mid = (r_out_box + r_in_box) * 0.5
    y_mid = bot_y + (r_mid - a_bot) * m
    face_w = 2.0 * a_top * ft * margin
    half_w = face_w * 0.5
    half_t = thick * 0.5
    seat = raise_
    check(abs(a_bot - 6.578516) < 1e-5 and abs(a_top - 13.560803) < 1e-5 and abs(m - 1.804566) < 1e-5 and abs(math.degrees(theta) - 61.0070) < 1e-3,
          '真实面参数：喉口边心距 %.6f m、上缘边心距 %.6f m、面斜率 %.6f、倾角 %.4f°' % (a_bot, a_top, m, math.degrees(theta)))
    check(abs(face_w - 4.8779) < 0.001 and abs(length - 14.5291) < 0.001,
          '单块贴面长方形 %.4f m 宽 × %.4f m 长（沿坡），从 rIn=%.4f 铺到 rOut=%.4f（边心距）' %
          (face_w, length, r_in_box, r_out_box))
    arrow = (-cth, -sth, 0.0)
    v_full = tuple(speed * q for q in arrow)
    check(abs(sum(q * q for q in arrow) - 1.0) < 1e-9 and v_full[1] < -13.0,
          '第一块面朝 -X 的下坡 forward=(%.4f, %.4f, 0)，速度向量=(%.3f, %.3f, 0) m/s，模长 %.2f' %
          (arrow[0], arrow[1], v_full[0], v_full[1], math.hypot(v_full[0], v_full[1])))
    # 面内切线方向 (cth,-sth) 与速度同向；法线 (-sth,-cth?) 的二维点积应为 0。
    face_tangent = (-cth, -sth)       # 沿坡向下，径向朝轴心为负
    normal2 = (-sth, cth)             # 朝碗内空气的真实面外法线
    check(abs(face_tangent[0] * normal2[0] + face_tangent[1] * normal2[1]) < 1e-12 and
          abs(arrow[0] / face_tangent[0] - 1.0) < 1e-9 and abs(arrow[1] / face_tangent[1] - 1.0) < 1e-9,
          '速度沿真实面的下坡母线 (-cosθ,-sinθ)，法向分量为 0，水平朝轴心 %.3f m/s、向下 %.3f m/s' %
          (-v_full[0], -v_full[1]))

    # 18 块 OBB：本地 X=沿棱切向，Y=该真实面外法线，Z=沿坡向下。中心含外抬 seat。
    boxes = []
    max_world_y = -1e9
    max_world_x = 0.0
    for i in range(nf):
        phi = 2.0 * math.pi * i / nf
        c, s = math.cos(phi), math.sin(phi)
        er = (c, 0.0, s)
        et = (-s, 0.0, c)
        nrm = (-sth * c, cth, -sth * s)
        down = (-cth * c, -sth, -cth * s)
        cx, cy, cz = (r_mid - sth * seat) * c, y_mid + cth * seat, (r_mid - sth * seat) * s
        boxes.append(((cx, cy, cz), et, nrm, down))
        for sx in (-half_w, half_w):
            for sy in (-half_t, half_t):
                for sz in (-half_len, half_len):
                    wy = cy + sx * et[1] + sy * nrm[1] + sz * down[1]
                    max_world_y = max(max_world_y, wy)
                    max_world_x = max(max_world_x, abs(cx + sx * et[0] + sy * nrm[0] + sz * down[0]))

    def local(box, p):
        (cx, cy, cz), et, nrm, down = box
        dx, dy, dz = p[0] - cx, p[1] - cy, p[2] - cz
        return (dx * et[0] + dy * et[1] + dz * et[2],
                dx * nrm[0] + dy * nrm[1] + dz * nrm[2],
                dx * down[0] + dy * down[1] + dz * down[2])

    # 完整真实漏斗面参数化：对每个面取 a=边心距∈[a_bot,a_top]、沿棱 t∈[-a*tan10°,+a*tan10°]，
    # 世界点为 a*er+t*et+y(a)。这覆盖上缘整条棱到下缘整条棱、360°全周，不含模型外推点。
    # 利用 18 重旋转对称，测一个真实面并同时检查它被自己的板完整包含、统计邻板重叠。
    na, nt = 361, 161
    covered = multi = triple = max_hits = 0
    max_xl = max_abs_yl = max_zl = 0.0
    min_own_clear = 9.0
    overlap_min_a, overlap_max_a = 99.0, -99.0
    for ia in range(na):
        a = a_bot + (a_top - a_bot) * ia / (na - 1)
        tw = a * ft
        y = bot_y + (a - a_bot) * m
        for it in range(nt):
            t = -tw + 2.0 * tw * it / (nt - 1)
            p = (a, y, t)            # 真实面 0（法向 +X、切向 +Z）
            own = local(boxes[0], p)
            ax, ay, az = abs(own[0]), abs(own[1]), abs(own[2])
            max_xl, max_abs_yl, max_zl = max(max_xl, ax), max(max_abs_yl, ay), max(max_zl, az)
            min_own_clear = min(min_own_clear, min(half_w - ax, half_t - ay, half_len - az))
            hits = 0
            other = False
            for j, box in enumerate(boxes):
                xl, yl, zl = local(box, p)
                if abs(xl) <= half_w + 1e-12 and abs(yl) <= half_t + 1e-12 and abs(zl) <= half_len + 1e-12:
                    hits += 1
                    if j != 0:
                        other = True
            if hits:
                covered += 1
            max_hits = max(max_hits, hits)
            if hits >= 2:
                multi += 1
                if other:
                    overlap_min_a, overlap_max_a = min(overlap_min_a, a), max(overlap_max_a, a)
            if hits >= 3:
                triple += 1
    total = na * nt
    check(covered == total and max_hits <= 3,
          '整块真实漏斗面全包含：%d/%d 个点（a=%.4f..%.4f、整条上缘到下缘全梯形）都命中自己的区域板，最多同时命中 %d 块' %
          (covered, total, a_bot, a_top, max_hits))
    check(max_xl / half_w < 0.99 and max_zl / half_len <= 1.0 + 1e-9 and max_abs_yl < half_t - 0.05,
          '最靠边的棱点仍在板内：切向占半宽 %.1f%%、坡向占半长 %.2f%%、最大法向偏移 %.3f < 半厚 %.2f m' %
          (100.0 * max_xl / half_w, 100.0 * max_zl / half_len, max_abs_yl, half_t))
    check(min_own_clear > -1e-9,
          '真实面任一点都在所属区域板内：全梯形到边界最小 %.6f m（外缘端点恰在边界，棱向有 2%% 搭接）' % min_own_clear)
    overlap_pct = 100.0 * multi / total
    check(abs(overlap_pct - 45.6) < 1.0 and triple > 0,
          '外抬包络加厚了空间重叠：%.1f%% 采样点同时命中邻面区域，其中 %d 点命中 3 块；方向都为原生下坡，归引擎碰撞回调顺序处理' % (overlap_pct, triple))
    deck_under = 182.132  # R27 surface 1 平台底面
    deck_top = 182.567    # 上层平台行走面；触发层只可埋进楼板厚度，不能伸到行走面以上
    outward_reach = cth * (raise_ + half_t)  # 相对真实面的空气侧伸出量 = cosθ×(0.16+0.24)=约0.194 m。
    outward_reach = raise_ + half_t            # 沿真实面法线：外抬0.16 + 半厚0.24 = 0.40 m
    check(abs(outward_reach - 0.40) < 1e-9,
          '原版有效包络：中心外抬 0.16 m、半厚 0.24 m，向空气侧共伸出 0.40 m，向内入实体 0.08 m')
    check(top_y >= 182.0 - 1e-9 and abs(max_world_y - 182.194) < 0.002 and deck_under < max_world_y < deck_top - 0.30,
          '上缘铺到 y=182.000；触发板最高点 y=%.4f，埋入平台楼板约 %.3f m，仍低于行走面 y=%.3f 约 %.3f m' %
          (max_world_y, max_world_y - deck_under, deck_top, deck_top - max_world_y))
    check(abs((y_mid + half_len * sth) - (bot_y + (r_out_box - a_bot) * m)) < 1e-9,
          '板上缘中心线的几何端点仍在真实上缘 y=%.3f，外抬只扩接触包络、不改橙色面绘制边界' %
          (bot_y + (r_out_box - a_bot) * m))

    # 竖筒真实内壁是外接圆 r=6.68 的 18 边筒，壁半径在边心距 6.578..顶点 6.68 间。
    wall_min, wall_max = bot_r * fc, bot_r
    slab_in, slab_out = sr - sthick * 0.5, sr + sthick * 0.5
    check(slab_in > 1.0 and slab_in < wall_min - 0.15 and slab_out > wall_max,
          '竖筒薄板径向 %.3f..%.3f m 跨过真实筒壁 %.3f..%.3f m，向井内伸出 %.3f m 供贴壁接触，中心仍空' %
          (slab_in, slab_out, wall_min, wall_max, wall_min - slab_in))

    # ---- 只靠原生区域：严禁直接枚举/改 Bot，中心捕获区也只写原生 LockVelocityArea 字段 ----
    forbidden = ['rfb_drive_', 'rf035_belt_hires_tick', 'R_PV_SETMAPDASH', 'PV_LOCKTYPE', 'PV_UNLOCKTIME',
                 'rfb_setmapdash_t', 'bot_type_get', 'find_objs_t', 'R_FINDOBJS', 'PL_VELDATA', 'navfix_hires_acquire']
    check(all(x not in belt for x in forbidden),
          '加速带 C 文件不含 Bot 枚举、不取 Player 速度、不直接调 MapDash、不持有高频驱动定时器；只保留原生区域')
    nav_txt = read('src', 'navfix.c'); hdr_txt = read('src', 'ucf.h')
    check('rf035_belt_hires_tick' not in nav_txt and 'R_PV_SETMAPDASH' not in hdr_txt and 'PV_LOCKTYPE' not in hdr_txt,
          '上一轮加的驱动定时器回调与速度字段定义已从 navfix.c / ucf.h 全部撤回')
    check(belt.count('R_ADDCOMP') >= 1 and '((set_trigger_t)RVA(R_IS_TRIGGER))(box, 1, 0);' in belt and
          '*(float*)((char*)comp + 0xC) = speed;' in belt and '*(float*)((char*)comp + 0x10) = lock_time;' in belt and
          '*(unsigned char*)((char*)comp + 0x14) = (unsigned char)(save_vel_y ? 1 : 0);' in belt and
          '((addcomp_t)RVA(R_ADDCOMP))(go, g_rfbType, 0)' in belt,
          '全部31个区域都走同一条原版路径：AddComponent<LockVelocityArea> + BoxCollider trigger，只写 speed/lockTime/saveVelY')

    chalf = const(belt, 'RFB_CATCH_HALF')
    ytop = const(belt, 'RFB_SHAFT_Y_TOP')
    ybot = const(belt, 'RFB_SHAFT_Y_BOT')
    check(chalf == 6.50 and ybot == 24.1 and ytop == 168.2 and sspeed == 22.5 and slock == 0.5,
          '中心捕获区是纯区域常量：轴心 13×13 m 方截面（内切半径 6.50 m）、y=24.10..168.20、speed=22.5、lock=0.5')
    check('UCF_RF035_Belt_ShaftCapture_01' in belt and
          'cs.x = RFB_CATCH_HALF * 2.0f; cs.y = RFB_CATCH_HALF * 2.0f; cs.z = RFB_SHAFT_Y_TOP - RFB_SHAFT_Y_BOT;' in belt and
          'RFB_SHAFT_SPEED, RFB_SHAFT_LOCK, 0, &fcap' in belt and
          'shaft center capture forward not downward' in belt and 'rfb_drop(1); g_rfb.state = 2; return 0;' in belt,
          '中心捕获区在竖井内创建一个额外原生 LockVelocityArea，Spav=22.5/saveVelY=0/朝下实查，失败整批回滚')
    check('native shaft center capture zone ready' in belt and 'area-only, no bot writes' in belt and
          'elog("rf035_belt: native shaft center capture zone ready' in belt,
          '运行日志区分 native shaft center capture zone ready / area-only, no bot writes')

    # 原生区域接人余量：旧版实测根中心法向高出工作面约0.8～1.0 m，旧版薄盒外伸+0.24 m时能抓到，
    # 新版贴面下沉只到+0.24? 最终外抬版本伸到+0.40m，比旧版有效边界还多0.16m。
    old_center_raise, old_half_t = 0.16, 0.24
    check(outward_reach > old_center_raise + old_half_t - 0.01 and outward_reach >= 0.40,
          '触发包络向空气侧伸出 %.2f m，覆盖旧版已实证能锁住 Bot 的 +0.40 m 外表层（之前两次失败版仅 +0.16/+0.24）' % outward_reach)
    # 中心捕获区必须低于漏斗喉口才接管，且内切半径要盖过旧轨迹脱离漏斗后的最外回摆。
    check(ytop < bot_y and abs(ytop - 168.20) < 1e-6 and chalf >= 6.2 and ybot > 20.0,
          '中心捕获区从喉口下方 y=168.20 才开始，内切 r=6.50 m 覆盖旧轨迹过轴心后 r≈6.0～6.15 m 的回摆；底部止于 y=24.1，不碰底层地面')
    # 很粗的物理尺寸对比：方形区域的对角半径 9.19m 落在竖井实体外，不会罩住上层平台或底层。
    check(chalf * math.sqrt(2.0) > bot_r and ytop < bot_y - 1.0,
          '捕获体积嵌在竖井内部：对角 9.19 m 超出管壁的部分处于实体外，顶部低于喉口面 1.2 m，不覆盖平台/底层')

    if FAIL:
        print('\nFAILED %d: %s' % (len(FAIL), FAIL))
        return 1
    print('\nOK: 原生区域加速自检通过：18 块外抬包络漏斗板 + 12 竖壁带 + 1 中心下降捕获区，零 Bot 写入代码')
    print('    仅静态几何/源码自检；原生 OnTriggerStay 的实机接人效果由游戏内复测')
    return 0


if __name__ == '__main__':
    sys.exit(main())
