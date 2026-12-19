#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从原版 level11 骨架生成新版 level12 场景：只改等长字段，不重排序列化文件。"""
import argparse
import json
import math
import struct
from pathlib import Path
import UnityPy

NEW_FILE_ID = 3  # level11 的 externals[2]（sharedassets11.assets）改名 sharedassets12.assets 后的 raw 文件号


def quat_to_mat(q):
    x, y, z, w = q['x'], q['y'], q['z'], q['w']
    return [
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ]


def trs_to_affine(v):
    p, q, s = v['m_LocalPosition'], v['m_LocalRotation'], v['m_LocalScale']
    r = quat_to_mat(q)
    m = [[r[i][j] * [s['x'], s['y'], s['z']][j] for j in range(3)] for i in range(3)]
    return [m[0][0], m[0][1], m[0][2], p['x'], m[1][0], m[1][1], m[1][2], p['y'], m[2][0], m[2][1], m[2][2], p['z']]


def mat_mul(a, b):
    out = [0.0] * 12
    for i in range(3):
        for j in range(3):
            out[i * 4 + j] = sum(a[i * 4 + k] * b[k * 4 + j] for k in range(3))
        out[i * 4 + 3] = sum(a[i * 4 + k] * b[k * 4 + 3] for k in range(3)) + a[i * 4 + 3]
    return out


def mat_inv(a):
    m = [a[0:3], a[4:7], a[8:11]]
    det = (m[0][0] * (m[1][1] * m[2][2] - m[1][2] * m[2][1])
           - m[0][1] * (m[1][0] * m[2][2] - m[1][2] * m[2][0])
           + m[0][2] * (m[1][0] * m[2][1] - m[1][1] * m[2][0]))
    if abs(det) < 1e-12:
        raise RuntimeError('singular parent transform')
    inv = [[0.0] * 3 for _ in range(3)]
    inv[0][0] = (m[1][1] * m[2][2] - m[1][2] * m[2][1]) / det
    inv[0][1] = (m[0][2] * m[2][1] - m[0][1] * m[2][2]) / det
    inv[0][2] = (m[0][1] * m[1][2] - m[0][2] * m[1][1]) / det
    inv[1][0] = (m[1][2] * m[2][0] - m[1][0] * m[2][2]) / det
    inv[1][1] = (m[0][0] * m[2][2] - m[0][2] * m[2][0]) / det
    inv[1][2] = (m[0][2] * m[1][0] - m[0][0] * m[1][2]) / det
    inv[2][0] = (m[1][0] * m[2][1] - m[1][1] * m[2][0]) / det
    inv[2][1] = (m[0][1] * m[2][0] - m[0][0] * m[2][1]) / det
    inv[2][2] = (m[0][0] * m[1][1] - m[0][1] * m[1][0]) / det
    tx, ty, tz = a[3], a[7], a[11]
    it = [-sum(inv[i][k] * [tx, ty, tz][k] for k in range(3)) for i in range(3)]
    return [inv[0][0], inv[0][1], inv[0][2], it[0], inv[1][0], inv[1][1], inv[1][2], it[1], inv[2][0], inv[2][1], inv[2][2], it[2]]


def affine_to_trs(a):
    sx = math.sqrt(a[0] * a[0] + a[4] * a[4] + a[8] * a[8])
    sy = math.sqrt(a[1] * a[1] + a[5] * a[5] + a[9] * a[9])
    sz = math.sqrt(a[2] * a[2] + a[6] * a[6] + a[10] * a[10])
    r = [[a[0] / sx, a[1] / sy, a[2] / sz],
         [a[4] / sx, a[5] / sy, a[6] / sz],
         [a[8] / sx, a[9] / sy, a[10] / sz]]
    trace = r[0][0] + r[1][1] + r[2][2]
    if trace > 0:
        s = math.sqrt(trace + 1.0) * 2
        w = 0.25 * s; x = (r[2][1] - r[1][2]) / s; y = (r[0][2] - r[2][0]) / s; z = (r[1][0] - r[0][1]) / s
    elif r[0][0] > r[1][1] and r[0][0] > r[2][2]:
        s = math.sqrt(1.0 + r[0][0] - r[1][1] - r[2][2]) * 2
        w = (r[2][1] - r[1][2]) / s; x = 0.25 * s; y = (r[0][1] + r[1][0]) / s; z = (r[0][2] + r[2][0]) / s
    elif r[1][1] > r[2][2]:
        s = math.sqrt(1.0 + r[1][1] - r[0][0] - r[2][2]) * 2
        w = (r[0][2] - r[2][0]) / s; x = (r[0][1] + r[1][0]) / s; y = 0.25 * s; z = (r[1][2] + r[2][1]) / s
    else:
        s = math.sqrt(1.0 + r[2][2] - r[0][0] - r[1][1]) * 2
        w = (r[1][0] - r[0][1]) / s; x = (r[0][2] + r[2][0]) / s; y = (r[1][2] + r[2][1]) / s; z = 0.25 * s
    return {'m_LocalPosition': {'x': a[3], 'y': a[7], 'z': a[11]},
            'm_LocalRotation': {'x': x, 'y': y, 'z': z, 'w': w},
            'm_LocalScale': {'x': sx, 'y': sy, 'z': sz}}


def set_local_trs(t, trs):
    for k in ('m_LocalPosition', 'm_LocalRotation', 'm_LocalScale'):
        t[k] = trs[k]


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--game-data', type=Path, required=True)
    ap.add_argument('--sharedassets12', type=Path, required=True)
    ap.add_argument('--map-points', type=Path, required=True)
    ap.add_argument('--out-scene', type=Path, required=True)
    ap.add_argument('--assets-map', type=Path, default=None)
    args = ap.parse_args()
    orig = bytearray((args.game_data / 'level11').read_bytes())
    out = bytearray(orig)
    # 我们的共享资源 pathID
    envA = UnityPy.load(str(args.sharedassets12))
    sfA = None
    for k, v in envA.files.items():
        if hasattr(v, 'objects'):
            sfA = v
            break
    mats = {}; meshes = {}; texs = {}
    for pid, o in sfA.objects.items():
        if o.type.name == 'Texture2D':
            try: texs[o.peek_name() or ''] = pid
            except Exception: pass
        elif o.type.name == 'Material':
            mats[o.read_typetree().get('m_Name', '')] = pid
        elif o.type.name == 'Mesh':
            meshes[o.read_typetree().get('m_Name', '')] = pid
    groups = []
    for name, pid in mats.items():
        if name.startswith('MAT_'):
            key = name[4:]
            mesh_name = 'MESH_' + key
            if mesh_name not in meshes:
                raise RuntimeError('missing mesh ' + mesh_name)
            groups.append((key, meshes[mesh_name], pid))
    groups.sort(key=lambda x: x[0])
    # 四类碰撞网格与对应 UCF TagManager 自定义 tag：Stone=20002, Metal=20001, Wood=20003, Dirt=20000
    CARRIERS = [('STONE', 20002), ('METAL', 20001), ('WOOD', 20003), ('DIRT', 20000)]
    collision_pids = {}
    for cname, _tag in CARRIERS:
        key = 'MESH_RF205_COLLISION_' + cname
        if key not in meshes:
            raise RuntimeError('missing categorized collision mesh ' + key)
        collision_pids[cname] = meshes[key]
    sky_pid = mats.get('RF205_SKYBOX')
    if sky_pid is None:
        raise RuntimeError('missing skybox material')
    minimap_pid = texs.get('RF205_MINIMAP')
    if minimap_pid is None:
        raise RuntimeError('RF205_MINIMAP texture missing in sharedassets12: ' + str(sorted(texs)))
    dome_mesh_pid = meshes.get('MESH_RF205_SKYDOME')
    dome_mat_pid = mats.get('RF205_SKYDOME_MAT')
    if dome_mesh_pid is None or dome_mat_pid is None:
        raise RuntimeError('ellipsoid skydome mesh/material missing in sharedassets12')
    print('groups', len(groups), 'collisions', collision_pids, 'skybox', sky_pid, 'minimap_tex', minimap_pid, 'dome_mesh', dome_mesh_pid, 'dome_mat', dome_mat_pid)
    # 加载原版 level11 只读分析
    env = UnityPy.load(str(args.game_data / 'level11'))
    sf = None
    for k, v in env.files.items():
        if hasattr(v, 'objects'):
            sf = v
            break
    objs = sf.objects
    ext_paths = [e.path for e in sf.externals]
    if ext_paths[2] != 'sharedassets11.assets':
        raise RuntimeError('unexpected level11 external[2]: ' + ext_paths[2])
    type_of = {pid: o.type.name for pid, o in objs.items()}
    go_name = {}; go_tree = {}
    for pid, o in objs.items():
        if o.type.name == 'GameObject':
            t = o.read_typetree(); go_name[pid] = t.get('m_Name', '')
            go_tree[pid] = [c['component']['m_PathID'] for c in t.get('m_Component', []) if c['component'].get('m_FileID', 0) == 0]
    transforms = {}
    for pid, o in objs.items():
        if o.type.name == 'Transform':
            transforms[pid] = o.read_typetree()
    world_cache = {}
    def world_of(tpid, stack=None):
        if tpid in world_cache:
            return world_cache[tpid]
        t = transforms[tpid]
        local = trs_to_affine(t)
        f = t['m_Father']['m_PathID']
        if f and f in transforms:
            w = mat_mul(world_of(f), local)
        else:
            w = local
        world_cache[tpid] = w
        return w
    for tid in transforms:
        world_of(tid)
    info = []
    for pid, o in objs.items():
        if o.type.name != 'MeshRenderer':
            continue
        t = o.read_typetree(); gopid = t['m_GameObject']['m_PathID']
        comps = go_tree.get(gopid, [])
        info.append({'mr': pid, 'go': gopid,
                     'tr': next((c for c in comps if type_of.get(c) == 'Transform'), None),
                     'mf': next((c for c in comps if type_of.get(c) == 'MeshFilter'), None),
                     'mc': next((c for c in comps if type_of.get(c) == 'MeshCollider'), None)})
    info.sort(key=lambda r: (0 if r['mc'] else 1, r['go']))
    print('renderers', len(info), 'with collider', sum(1 for r in info if r['mc']))
    if len(groups) > len(info):
        raise RuntimeError('not enough renderer slots')
    def apply_obj(o, t):
        before = o.get_raw_data(); start = o.byte_start
        if len(orig) < start + len(before):
            raise RuntimeError('object range outside file')
        after = o.save_typetree(t)
        if len(after) != len(before):
            raise RuntimeError('object size changed pid=%d %d -> %d' % (o.path_id, len(before), len(after)))
        out[start:start + len(after)] = after
    # 1) 禁用原有 BoxCollider / MeshCollider / 非网格渲染器
    for pid, o in objs.items():
        if o.type.name == 'BoxCollider':
            t = o.read_typetree(); t['m_Enabled'] = False; apply_obj(o, t)
        elif o.type.name == 'MeshCollider':
            t = o.read_typetree(); t['m_Enabled'] = False; t['m_Mesh'] = {'m_FileID': 0, 'm_PathID': 0}; apply_obj(o, t)
        elif o.type.name in ('ParticleSystemRenderer', 'TrailRenderer', 'LineRenderer', 'SpriteRenderer', 'SkinnedMeshRenderer'):
            t = o.read_typetree()
            if 'm_Enabled' in t:
                t['m_Enabled'] = False
            apply_obj(o, t)
    # 2) 替换渲染槽
    used = info[:len(groups)]
    # 2026-12-19：额外启用第一个备用渲染槽(index44)承载真实椭球天空罩；其余备用槽照旧禁用。
    dome_r = info[len(groups)]
    unused = info[len(groups)+1:]
    if not dome_r['mf'] or not dome_r['mr'] or not dome_r['tr']:
        raise RuntimeError('skydome carrier slot incomplete')
    for i, (r, (key, mpid, matid)) in enumerate(zip(used, groups)):
        t = objs[r['mf']].read_typetree(); t['m_Mesh'] = {'m_FileID': NEW_FILE_ID, 'm_PathID': mpid}; apply_obj(objs[r['mf']], t)
        t = objs[r['mr']].read_typetree()
        old_mats = t.get('m_Materials', [])
        if not old_mats:
            raise RuntimeError('renderer %d has empty material array' % r['mr'])
        t['m_Materials'] = [{'m_FileID': NEW_FILE_ID, 'm_PathID': matid} for _ in old_mats]
        t['m_Enabled'] = True
        apply_obj(objs[r['mr']], t)
        tr = objs[r['tr']]; tt = transforms[r['tr']]
        f = tt['m_Father']['m_PathID']
        parent_world = world_cache.get(f, [1,0,0,0, 0,1,0,0, 0,0,1,0]) if f else [1,0,0,0, 0,1,0,0, 0,0,1,0]
        local = mat_inv(parent_world)  # 目标世界矩阵 = 单位矩阵
        set_local_trs(tt, affine_to_trs(local))
        apply_obj(tr, tt)
    # 椭球天空罩：独立网格/材质，世界单位矩阵定位；不投影不接收阴影。
    t = objs[dome_r['mf']].read_typetree(); t['m_Mesh'] = {'m_FileID': NEW_FILE_ID, 'm_PathID': dome_mesh_pid}; apply_obj(objs[dome_r['mf']], t)
    t = objs[dome_r['mr']].read_typetree(); old_mats = t.get('m_Materials', [])
    if not old_mats: old_mats = [{}]
    t['m_Materials'] = [{'m_FileID': NEW_FILE_ID, 'm_PathID': dome_mat_pid} for _ in old_mats]
    t['m_Enabled'] = True; t['m_CastShadows'] = 0; t['m_ReceiveShadows'] = False
    if 'm_LightProbeUsage' in t: t['m_LightProbeUsage'] = 0
    if 'm_ReflectionProbeUsage' in t: t['m_ReflectionProbeUsage'] = 0
    apply_obj(objs[dome_r['mr']], t)
    tt = dict(transforms[dome_r['tr']]); f = tt['m_Father']['m_PathID']
    parent_world = world_cache.get(f, [1,0,0,0, 0,1,0,0, 0,0,1,0]) if f else [1,0,0,0, 0,1,0,0, 0,0,1,0]
    local = mat_inv(parent_world); set_local_trs(tt, affine_to_trs(local)); apply_obj(objs[dome_r['tr']], tt)
    print('skydome carrier renderer', dome_r['mr'], 'go', dome_r['go'], 'go active', objs[dome_r['go']].read_typetree().get('m_IsActive'))
    for r in unused:
        t = objs[r['mf']].read_typetree(); t['m_Mesh'] = {'m_FileID': 0, 'm_PathID': 0}; apply_obj(objs[r['mf']], t)
        t = objs[r['mr']].read_typetree()
        t['m_Enabled'] = False
        t['m_Materials'] = [{'m_FileID': 0, 'm_PathID': 0} for _ in t.get('m_Materials', [])]
        apply_obj(objs[r['mr']], t)
        tt = transforms[r['tr']]; tt['m_LocalScale'] = {'x': 0.0, 'y': 0.0, 'z': 0.0}; apply_obj(objs[r['tr']], tt)
    # 3) 前四个使用槽位复用其 MeshCollider 作为四类碰撞载体，并改各自 GameObject tag
    #    载体渲染器仍正常显示自己的材质；碰撞网格与该渲染器网格相互独立。
    if len(used) < len(CARRIERS):
        raise RuntimeError('not enough used renderers for collision categories')
    for idx, (cname, tag) in enumerate(CARRIERS):
        r = used[idx]
        if not r['mc']:
            raise RuntimeError('carrier renderer has no MeshCollider: ' + cname)
        t = objs[r['mc']].read_typetree()
        t['m_Enabled'] = True; t['m_Convex'] = False; t['m_Mesh'] = {'m_FileID': NEW_FILE_ID, 'm_PathID': collision_pids[cname]}
        apply_obj(objs[r['mc']], t)
        go = objs[r['go']]; gt = go.read_typetree()
        old_tag = gt.get('m_Tag')
        gt['m_Tag'] = tag
        apply_obj(go, gt)
        print('carrier', cname, 'collider', r['mc'], 'go', r['go'], 'tag', old_tag, '->', tag)
    # 4) MapManager 16 个出生点
    pts = json.loads(args.map_points.read_text(encoding='utf-8'))
    spawns = pts['spawn_points']
    if len(spawns) != 16:
        raise RuntimeError('need 16 spawns')
    mm_pid = None
    for pid, o in objs.items():
        if o.type.name != 'MonoBehaviour':
            continue
        raw = o.get_raw_data()
        if len(raw) < 12:
            continue
        fid, gopid = struct.unpack_from('<iq', raw, 0)
        if fid == 0 and go_name.get(gopid) == 'MapManager':
            mm_pid = pid; break
    if mm_pid is None:
        raise RuntimeError('MapManager not found')
    mm = objs[mm_pid]; raw = bytearray(mm.get_raw_data())
    if len(raw) != 392:
        raise RuntimeError('unexpected MapManager raw len %d' % len(raw))
    n1 = struct.unpack_from('<i', raw, 92)[0]; p1 = 96; p2 = p1 + n1 * 16; n2 = struct.unpack_from('<i', raw, p2)[0]; p2 += 4
    if n1 != 8 or n2 != 8:
        raise RuntimeError('unexpected spawn counts %d %d' % (n1, n2))
    team1 = [0, 2, 4, 6, 8, 10, 12, 14]; team2 = [1, 3, 5, 7, 9, 11, 13, 15]
    for i, si in enumerate(team1):
        off = p1 + i * 16; x, y, z = spawns[si]['position']; rot = struct.unpack_from('<f', raw, off + 12)[0]
        struct.pack_into('<4f', raw, off, x, y, z, rot)
    for i, si in enumerate(team2):
        off = p2 + i * 16; x, y, z = spawns[si]['position']; rot = struct.unpack_from('<f', raw, off + 12)[0]
        struct.pack_into('<4f', raw, off, x, y, z, rot)
    # 4b) 小地图与雷达标定：原 level11 尾部是 MiniMap134(死亡擂台) + origin(70,0,-31)+2.28。
    #     改成新构建的 RF205_MINIMAP 蓝灰俯视图；世界中心 (0,0,0) 对应 512x512 纹理中心，
    #     2.30 px/m 覆盖 X±99.16/Z±87.03 全图并留约 28 px 边距。
    if len(raw) < 392:
        raise RuntimeError('MapManager raw too short for minimap fields')
    struct.pack_into('<iq', raw, 364, NEW_FILE_ID, minimap_pid)
    struct.pack_into('<3f', raw, 376, 0.0, 0.0, 0.0)
    struct.pack_into('<f', raw, 388, 2.30)
    start = mm.byte_start; out[start:start + len(raw)] = raw
    # 5) SpawnVel_BL/GR 位置
    def centroid(idx):
        return [sum(spawns[i]['position'][k] for i in idx) / len(idx) for k in range(3)]
    c1 = centroid(team1); c2 = centroid(team2)
    for pid, t in transforms.items():
        nm = go_name.get(t['m_GameObject']['m_PathID'], '')
        if nm in ('SpawnVel_BL', 'SpawnVel_GR'):
            c = c1 if nm == 'SpawnVel_BL' else c2
            f = t['m_Father']['m_PathID']
            parent_world = world_cache.get(f, [1,0,0,0, 0,1,0,0, 0,0,1,0]) if f else [1,0,0,0, 0,1,0,0, 0,0,1,0]
            desired = [1,0,0,0, 0,1,0,0, 0,0,1,0]
            desired[3], desired[7], desired[11] = c
            local = mat_mul(mat_inv(parent_world), desired)
            t2 = dict(t); set_local_trs(t2, affine_to_trs(local))
            apply_obj(objs[pid], t2)
    # 6) RenderSettings 天空盒
    for pid, o in objs.items():
        if o.type.name == 'RenderSettings':
            t = o.read_typetree()
            t['m_SkyboxMaterial'] = {'m_FileID': NEW_FILE_ID, 'm_PathID': sky_pid}
            # 旧 sharedassets11 里的 Cubemap/其他对象在 sharedassets12 不存在；pathID 3/4 会错指到材质，必须置空
            t['m_GeneratedSkyboxReflection'] = {'m_FileID': 0, 'm_PathID': 0}
            t['m_AmbientMode'] = 3
            apply_obj(o, t)
            print('RenderSettings skybox ->', t['m_SkyboxMaterial'])
            break
    # 6b) LightmapSettings.m_LightProbes 原指向 sharedassets11 的 LightProbes；置空避免错指新资源
    for pid, o in objs.items():
        if o.type.name == 'LightmapSettings':
            t = o.read_typetree()
            old_lp = t.get('m_LightProbes')
            t['m_LightProbes'] = {'m_FileID': 0, 'm_PathID': 0}
            apply_obj(o, t)
            print('LightmapSettings m_LightProbes', old_lp, '-> null')
            break

    # 7) external 路径：sharedassets11.assets -> sharedassets12.assets（等长）
    oldb = b'sharedassets11.assets'; newb = b'sharedassets12.assets'
    if len(oldb) != len(newb):
        raise RuntimeError('external path length mismatch')
    cnt = bytes(out).count(oldb)
    if cnt != 1:
        print('WARN external string count', cnt)
    out = bytearray(bytes(out).replace(oldb, newb))
    args.out_scene.parent.mkdir(parents=True, exist_ok=True)
    args.out_scene.write_bytes(bytes(out))
    print('saved', args.out_scene, 'size same:', len(out) == len(orig), len(out), 'externals', ext_paths)
    # 校验重读
    env2 = UnityPy.load(str(args.out_scene))
    sf2 = None
    for k, v in env2.files.items():
        if hasattr(v, 'objects'):
            sf2 = v; break
    print('reload objects', len(sf2.objects), 'externals[2]', sf2.externals[2].path)
    used_refs = 0; badrefs = 0; box_enabled = 0; enabled_colliders = []; dome_visible = 0
    for pid, o in sf2.objects.items():
        if o.type.name == 'MeshRenderer':
            t = o.read_typetree(); ms = t.get('m_Materials', [])
            if t.get('m_Enabled') and ms and ms[0].get('m_FileID') == 3:
                if ms[0].get('m_PathID') == dome_mat_pid:
                    dome_visible += 1
                else:
                    used_refs += 1
                    if ms[0].get('m_PathID') not in mats.values(): badrefs += 1
        elif o.type.name == 'MeshCollider':
            t = o.read_typetree()
            if t.get('m_Enabled'):
                gopid = t['m_GameObject']['m_PathID']
                tag = sf2.objects[gopid].read_typetree().get('m_Tag')
                enabled_colliders.append((t['m_Mesh']['m_PathID'], tag, gopid))
        elif o.type.name == 'BoxCollider' and o.read_typetree().get('m_Enabled'):
            box_enabled += 1
    expected = sorted((collision_pids[c], tag) for c, tag in CARRIERS)
    got = sorted((mpid, tag) for mpid, tag, gopid in enabled_colliders)
    mm_ok = None
    for pid, o in sf2.objects.items():
        if o.type.name == 'MonoBehaviour':
            raw = o.get_raw_data()
            if len(raw) == 392 and go_name.get(struct.unpack_from('<iq', raw, 0)[1]) == 'MapManager':
                mtid, mpid = struct.unpack_from('<iq', raw, 364); org = struct.unpack_from('<3f', raw, 376); ppd = struct.unpack_from('<f', raw, 388)[0]
                mm_ok = (mtid, mpid), org, ppd
                break
    print('MapManager minimap', mm_ok)
    if mm_ok is None or mm_ok[0] != (NEW_FILE_ID, minimap_pid) or mm_ok[1] != (0.0, 0.0, 0.0) or abs(mm_ok[2] - 2.30) > 1e-5:
        raise RuntimeError('MapManager minimap fields verification failed')
    print('used refs', used_refs, 'bad', badrefs, 'colliders', enabled_colliders, 'BoxCollider enabled', box_enabled)
    print('ellipsoid skydome renderers enabled', dome_visible)
    if used_refs != len(groups) or badrefs or box_enabled or got != expected or dome_visible != 1:
        raise RuntimeError('scene verification failed: expected=%s got=%s' % (expected, got))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
