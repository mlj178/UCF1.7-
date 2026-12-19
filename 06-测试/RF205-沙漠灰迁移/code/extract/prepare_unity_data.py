#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 DAT 导出的 OBJ/元数据转换为 Unity 构建输入：缩放坐标、二进制网格、点位 JSON、缩放报告。"""
import argparse
import json
import os
import shutil
import struct
from pathlib import Path

SCALE = 0.01  # 1 CF 单位 = 1 cm，实测参照 UCF 1.7 运输船包围盒约 185 x 58 x 56 单位


def load_obj_objects(obj_path: Path):
    """读取我们 dat_export.py 生成的 OBJ：v/vt/usemtl/f v/vt。"""
    verts = []
    uvs = []
    materials = {}
    material_order = []
    cur = None
    for raw in obj_path.read_text(encoding='utf-8').splitlines():
        line = raw.strip()
        if not line or line.startswith('#'):
            continue
        parts = line.split()
        if parts[0] == 'v':
            verts.append((float(parts[1]), float(parts[2]), float(parts[3])))
        elif parts[0] == 'vt':
            uvs.append((float(parts[1]), float(parts[2])))
        elif parts[0] == 'usemtl':
            cur = parts[1]
            if cur not in materials:
                materials[cur] = []
                material_order.append(cur)
        elif parts[0] == 'f':
            indices = []
            for tok in parts[1:4]:
                vi, ti = tok.split('/')[:2]
                indices.append((int(vi) - 1, int(ti) - 1))
            materials[cur].append(tuple(indices))
    return verts, uvs, material_order, materials


def find_file_ci(directory: Path, stem: str):
    if not directory.exists():
        return None
    target = stem.lower()
    for p in directory.iterdir():
        if p.is_file() and p.stem.lower() == target:
            return p
    return None


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--obj', type=Path, required=True)
    ap.add_argument('--meta', type=Path, required=True)
    ap.add_argument('--textures-dir', type=Path, required=True)
    ap.add_argument('--out-dir', type=Path, required=True)
    ap.add_argument('--report', type=Path, required=True)
    ap.add_argument('--copy-to', type=Path, default=None, help='Unity 工程 Assets/RF205Input 目标目录')
    args = ap.parse_args()
    meta = json.loads(args.meta.read_text(encoding='utf-8'))
    verts, uvs, mat_order, mat_faces = load_obj_objects(args.obj)
    bounds = meta['bounds']
    mn = bounds['min']; mx = bounds['max']
    cx = (mn[0] + mx[0]) / 2.0
    cz = (mn[2] + mx[2]) / 2.0
    min_y = mn[1]
    def tx_point(p):
        return [
            round((p[0] - cx) * SCALE, 6),
            round((p[1] - min_y) * SCALE, 6),
            round((p[2] - cz) * SCALE, 6),
        ]
    out_bounds = {
        'min': [(mn[0] - cx) * SCALE, 0.0, (mn[2] - cz) * SCALE],
        'max': [(mx[0] - cx) * SCALE, (mx[1] - min_y) * SCALE, (mx[2] - cz) * SCALE],
    }
    out_bounds['size'] = [out_bounds['max'][i] - out_bounds['min'][i] for i in range(3)]
    # 贴图映射
    tex_map = {}
    png_index = {}
    for sub in ('DUST', 'Sky', 'RECOVERED_MAP2', 'MISSING_MAP2'):
        d = args.textures_dir / sub
        if d.exists():
            for p in d.iterdir():
                if p.suffix.lower() == '.png':
                    png_index[(sub, p.stem.lower())] = p
    mat_meta = {m['material']: m for m in meta['materials']}
    missing_set = set(meta.get('missing_textures', []))
    out_dir = args.out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    if args.copy_to is not None:
        args.copy_to.mkdir(parents=True, exist_ok=True)
        (args.copy_to / 'Textures').mkdir(parents=True, exist_ok=True)
    missing_names = {m.replace('\\', '/').split('/')[-1].rsplit('.', 1)[0].lower() for m in missing_set}
    # 写二进制网格，并复制贴图到 Unity 工程输入目录
    bin_path = out_dir / 'rf205_mesh.bin'
    materials_out = []
    with bin_path.open('wb') as f:
        f.write(b'RFM1')
        f.write(struct.pack('<I', len(mat_order)))
        for mat in mat_order:
            faces = mat_faces[mat]
            # 收集该材质用到的顶点与 UV
            used = {}
            new_verts = []
            new_uvs = []
            new_tris = []
            for tri in faces:
                ids = []
                for vi, ti in tri:
                    x, y, z = verts[vi]
                    u, v = uvs[ti]
                    out_p = tx_point((x, y, z))
                    key = (out_p[0], out_p[1], out_p[2], round(u, 6), round(v, 6))
                    if key not in used:
                        used[key] = len(new_verts)
                        new_verts.append((out_p[0], out_p[1], out_p[2], u, v))
                    ids.append(used[key])
                new_tris.append(tuple(ids))
            mm = mat_meta.get(mat, {})
            tex_raw = mm.get('texture', '')
            tex_norm = tex_raw.replace('\\', '/').lower()
            base_stem = tex_raw.replace('\\', '/').split('/')[-1].rsplit('.', 1)[0] if tex_raw else ''
            tex_rel = ''
            collision_only = (mat == 'collision_only')
            # ALPHA.dtx 是 16x16 全透明遮罩：不渲染，保留几何进碰撞（Dirt 分类）
            invisible = collision_only or (mat.lower() == 'alpha')
            from_placeholder = False
            if invisible or mat == 'untextured' or not tex_raw:
                tex_rel = ''
            elif tex_norm.startswith('map8/dust/'):
                src = png_index.get(('DUST', base_stem.lower()))
                assert src is not None, 'missing png for ' + mat
                tex_rel = 'Textures/' + mat + '.png'
            elif tex_norm.startswith('texfx/sky/'):
                src = png_index.get(('Sky', base_stem.lower()))
                assert src is not None, 'missing sky png for ' + mat
                tex_rel = 'Textures/' + mat + '.png'
            elif tex_norm.startswith('map2/'):
                src = png_index.get(('RECOVERED_MAP2', base_stem.lower()))
                if src is None:
                    src = png_index.get(('MISSING_MAP2', base_stem.lower()))
                    from_placeholder = True
                assert src is not None, 'missing recovered/placeholder png for ' + mat
                tex_rel = 'Textures/' + mat + '.png'
            else:
                raise RuntimeError('unmapped texture for material ' + mat + ': ' + tex_raw)
            if args.copy_to is not None and tex_rel:
                dst = args.copy_to / tex_rel
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(src, dst)
            flags = 0
            if mat.lower().startswith('eaglesky'):
                flags |= 1
            if invisible:
                flags |= 8   # 只进碰撞网格，不渲染（无贴图碰撞面 / 透明 ALPHA 遮罩）
            if mat == 'untextured':
                flags |= 2
            if from_placeholder:
                flags |= 4   # 仍在使用 MISSING_MAP2 占位图
            nb = mat.encode('utf-8'); tb = tex_rel.encode('utf-8')
            f.write(struct.pack('<H', len(nb)) + nb)
            f.write(struct.pack('<H', len(tb)) + tb)
            f.write(struct.pack('<B', flags))
            f.write(struct.pack('<I', len(new_verts)))
            for x, y, z, u, v in new_verts:
                f.write(struct.pack('<5f', x, y, z, u, v))
            f.write(struct.pack('<I', len(new_tris)))
            for a, b, c in new_tris:
                f.write(struct.pack('<3I', a, b, c))
            materials_out.append({'name': mat, 'texture': tex_rel, 'flags': flags, 'vertices': len(new_verts), 'triangles': len(new_tris), 'texture_source': tex_raw})
    if args.copy_to is not None:
        shutil.copyfile(bin_path, args.copy_to / 'rf205_mesh.bin')
    # 点位 JSON
    points = {
        'scale': SCALE,
        'raw_center_x': cx,
        'raw_min_y': min_y,
        'raw_center_z': cz,
        'raw_bounds': bounds,
        'unity_bounds': out_bounds,
        'spawn_points': [],
        'c4_areas': [],
        'special_fx': [],
        'lights': [],
        'static_sun_light': [],
        'sky_world_model': [],
    }
    for sp in meta['spawn_points']:
        points['spawn_points'].append({'name': sp['name'], 'position': tx_point(sp['position']), 'raw_position': sp['position'], 'rotation_raw': sp.get('rotation')})
    for c4 in meta['c4_areas']:
        points['c4_areas'].append({'name': c4['name'], 'position': tx_point(c4['position']), 'raw_position': c4['position']})
    for sfx in meta['special_fx']:
        points['special_fx'].append({'name': sfx['name'], 'position': tx_point(sfx['position']), 'fx_name': sfx.get('fx_name')})
    for lt in meta['lights']:
        points['lights'].append({'name': lt['name'], 'position': tx_point(lt['position']), 'raw_position': lt['position'], 'color': lt.get('color')})
    for s in meta['static_sun_light']:
        points['static_sun_light'].append({'name': s['name'], 'position': tx_point(s['position']), 'rotation': s.get('rotation')})
    for s in meta['sky_world_model']:
        points['sky_world_model'].append({'name': s['name'], 'position': tx_point(s['position'])})
    points_path = out_dir / 'map_points.json'
    points_path.write_text(json.dumps(points, ensure_ascii=False, indent=2), encoding='utf-8')
    if args.copy_to is not None:
        shutil.copyfile(points_path, args.copy_to / 'map_points.json')
    # 简单二进制描述（便于报告引用）
    (out_dir / 'materials.json').write_text(json.dumps(materials_out, ensure_ascii=False, indent=2), encoding='utf-8')
    report = []
    report.append('# 缩放标定报告')
    report.append('')
    report.append('- 依据：用户授权按原地图比例换算；参照 UCF 1.7 实测地图（运输船）网格包围盒约 185.3 × 57.7 × 55.8 Unity 单位，角色身高约 1.8 单位的量级。')
    report.append('- 换算规则：1 CF 单位 = 0.01 Unity 单位（1 厘米）；原始地面最低点移到 Y=0，X/Z 以包围盒中心居中。')
    report.append('- 原始顶点包围盒：min=(%.2f, %.2f, %.2f)，max=(%.2f, %.2f, %.2f)，尺寸=(%.2f, %.2f, %.2f) CF 单位。' % (mn[0], mn[1], mn[2], mx[0], mx[1], mx[2], mx[0]-mn[0], mx[1]-mn[1], mx[2]-mn[2]))
    report.append('- 缩放后 Unity 包围盒：min=(%.3f, %.3f, %.3f)，max=(%.3f, %.3f, %.3f)，尺寸=(%.3f, %.3f, %.3f) Unity 单位。' % (out_bounds['min'][0], out_bounds['min'][1], out_bounds['min'][2], out_bounds['max'][0], out_bounds['max'][1], out_bounds['max'][2], out_bounds['size'][0], out_bounds['size'][1], out_bounds['size'][2]))
    report.append('- 变换公式：x_u=(x-%.3f)*0.01，y_u=(y-(%.3f))*0.01，z_u=(z-%.3f)*0.01。' % (cx, min_y, cz))
    report.append('- 说明：0.01 是按原图建筑/门洞与自己内部比例选取的初始缩放系数；如游戏内角色相对门洞过小或过大，可在 prepare_unity_data.py 顶部 SCALE 调整后重跑。')
    report.append('')
    report.append('## 出生点换算（Unity 坐标）')
    report.append('')
    report.append('| 名称 | Unity X | Unity Y | Unity Z |')
    report.append('| --- | ---: | ---: | ---: |')
    for sp in points['spawn_points']:
        p = sp['position']
        report.append('| `%s` | %.3f | %.3f | %.3f |' % (sp['name'], p[0], p[1], p[2]))
    report.append('')
    report.append('## C4 区域换算')
    report.append('')
    report.append('| 名称 | Unity X | Unity Y | Unity Z |')
    report.append('| --- | ---: | ---: | ---: |')
    for c4 in points['c4_areas']:
        p = c4['position']
        report.append('| `%s` | %.3f | %.3f | %.3f |' % (c4['name'], p[0], p[1], p[2]))
    report.append('')
    report.append('## 网格分组')
    report.append('')
    report.append('- 材质分组数：%d；顶点总数：%d；三角面总数：%d。' % (len(materials_out), sum(m['vertices'] for m in materials_out), sum(m['triangles'] for m in materials_out)))
    rep_path = args.report
    rep_path.parent.mkdir(parents=True, exist_ok=True)
    rep_path.write_text('\n'.join(report) + '\n', encoding='utf-8')
    print('written', bin_path, points_path, rep_path, 'materials', len(materials_out), 'verts', sum(m['vertices'] for m in materials_out), 'tris', sum(m['triangles'] for m in materials_out))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
