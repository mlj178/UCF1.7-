#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""解析 RF205 MEXICO_AIBOT_TD.DAT (LithTech World v85)，导出 OBJ/MTL、map_meta.json 和报告。"""
import argparse
import json
import math
import struct
from pathlib import Path

LIGHTANIM_NAME = 'LightAnim_BASE'


class DatReader:
    def __init__(self, data: bytes, pos: int = 0):
        self.data = data
        self.pos = pos

    def u32(self):
        v = struct.unpack_from('<I', self.data, self.pos)[0]
        self.pos += 4
        return v

    def i32(self):
        v = struct.unpack_from('<i', self.data, self.pos)[0]
        self.pos += 4
        return v

    def u16(self):
        v = struct.unpack_from('<H', self.data, self.pos)[0]
        self.pos += 2
        return v

    def f32(self):
        v = struct.unpack_from('<f', self.data, self.pos)[0]
        self.pos += 4
        return v

    def skip(self, n):
        self.pos += n

    def rstr(self):
        n = self.u16()
        s = self.data[self.pos:self.pos + n].decode('cp949', errors='replace').rstrip('\x00')
        self.pos += n
        return s


def choose_texture(t0, t1):
    for t in (t0, t1):
        if t is not None:
            s = t.strip().strip('"').strip("'").strip()
            if s:
                return s
    return ''


def normalize_tex(name: str) -> str:
    return name.strip().replace('\\', '/').strip('/').lower()


def make_material_name(tex_name: str) -> str:
    if not tex_name:
        return 'untextured'
    base = tex_name.replace('\\', '/').split('/')[-1]
    stem = base.rsplit('.', 1)[0] if '.' in base else base
    out = ''.join(c if (c.isalnum() or c in '_-') else '_' for c in stem)
    return out or 'untextured'


def read_render_node(r: DatReader, name: str, is_sky: bool = False):
    cx, cy, cz, hx, hy, hz = [r.f32() for _ in range(6)]
    section_count = r.u32()
    sections = []
    for i in range(section_count):
        t0 = r.rstr()
        t1 = r.rstr()
        shader = r.data[r.pos]
        r.pos += 1
        tri_count = r.u32()
        tex_effect = r.rstr()
        lm_w = r.u32()
        lm_h = r.u32()
        lm_size = r.u32()
        r.skip(lm_size)
        sections.append({
            'index': i,
            'texture0': t0,
            'texture1': t1,
            'texture': choose_texture(t0, t1),
            'shader': shader,
            'triangle_count': tri_count,
            'tex_effect': tex_effect,
            'lightmap_width': lm_w,
            'lightmap_height': lm_h,
            'lightmap_bytes': lm_size,
        })
    vertex_count = r.u32()
    vertices = []
    for i in range(vertex_count):
        x, y, z, u, v = struct.unpack_from('<5f', r.data, r.pos)
        vertices.append((x, y, z, u, v))
        r.skip(68)
    tri_count = r.u32()
    triangles = []
    for i in range(tri_count):
        a, b, c, poly = struct.unpack_from('<4I', r.data, r.pos)
        triangles.append((a, b, c, poly))
        r.skip(16)
    sky_portal_count = r.u32()
    for i in range(sky_portal_count):
        cnt = r.data[r.pos]
        r.pos += 1 + cnt * 12 + 16
    occluder_count = r.u32()
    for i in range(occluder_count):
        cnt = r.data[r.pos]
        r.pos += 1 + cnt * 12 + 20
    light_group_count = r.u32()
    for i in range(light_group_count):
        r.rstr()
        r.skip(12)
        intensity_size = r.u32()
        r.skip(intensity_size)
        section_lm_count = r.u32()
        for j in range(section_lm_count):
            sub_count = r.u32()
            for k in range(sub_count):
                r.skip(16)
                data_len = r.u32()
                r.skip(data_len)
    r.skip(1 + 8)  # child flags + two child node indices
    return {
        'name': name,
        'is_sky': is_sky,
        'center': [cx, cy, cz],
        'half': [hx, hy, hz],
        'sections': sections,
        'vertices': vertices,
        'triangles': triangles,
        'vertex_count': vertex_count,
        'triangle_count': tri_count,
    }


def parse_dat(data: bytes):
    version = struct.unpack_from('<I', data, 0)[0]
    if version != 85:
        raise ValueError('unsupported DAT version: %d' % version)
    header_offsets = [struct.unpack_from('<I', data, off)[0] for off in range(4, 28, 4)]
    render_pos = header_offsets[5]
    r = DatReader(data, render_pos)
    nodes = []
    n_render = r.u32()
    for i in range(n_render):
        nodes.append(read_render_node(r, 'RenderNode %d' % (i + 1), False))
    n_world_models = r.u32()
    world_models = []
    for i in range(n_world_models):
        wm_name = r.rstr()
        child_count = r.u32()
        wm_nodes = []
        for j in range(child_count):
            node = read_render_node(r, '%s #%d' % (wm_name, j + 1), True)
            wm_nodes.append(node)
        r.skip(4)  # noChildFlag
        world_models.append({'name': wm_name, 'nodes': wm_nodes})
    world_light_group_count = r.u32()
    for i in range(world_light_group_count):
        r.rstr()
        r.skip(12 + 12)
        sx, sy, sz = r.f32(), r.f32(), r.f32()
        r.skip(int(round(sx)) * int(round(sy)) * int(round(sz)))
    if r.pos != len(data):
        raise ValueError('DAT render parse ended at %d, file length %d' % (r.pos, len(data)))
    for wm in world_models:
        nodes.extend(wm['nodes'])
    return {
        'version': version,
        'header_offsets': header_offsets,
        'render_pos': render_pos,
        'nodes': nodes,
        'world_models': [{'name': wm['name'], 'node_count': len(wm['nodes'])} for wm in world_models],
    }


def decode_prop_value(ptype, data: bytes):
    size = len(data)
    if ptype == 0:
        if size >= 2:
            n = struct.unpack_from('<H', data, 0)[0]
            if n <= size - 2:
                return data[2:2 + n].decode('cp949', errors='replace').rstrip('\x00')
        return data.hex()
    if ptype == 1 and size == 12:
        return list(struct.unpack('<3f', data))
    if ptype == 2 and size == 12:
        return list(struct.unpack('<3f', data))
    if ptype == 7 and size == 16:
        return list(struct.unpack('<4f', data))
    if ptype == 3 and size == 4:
        return struct.unpack('<f', data)[0]
    if ptype == 6 and size == 4:
        return struct.unpack('<i', data)[0]
    if size == 1:
        return data[0]
    if size == 4:
        return struct.unpack('<I', data)[0]
    return {'hex': data.hex(), 'size': size}


def parse_object_block(data: bytes):
    # 对象区起点由文件头偏移 4 给出；本文件实测 1217311。
    obj_pos = struct.unpack_from('<I', data, 4)[0]
    if obj_pos <= 0 or obj_pos >= len(data):
        raise ValueError('invalid object section offset: %d' % obj_pos)
    count = struct.unpack_from('<I', data, obj_pos)[0]
    extra = struct.unpack_from('<H', data, obj_pos + 4)[0]
    pos = obj_pos + 6
    r = DatReader(data, pos)
    objects = []
    for idx in range(count):
        obj_id = None
        if idx > 0:
            obj_id = r.u16()
        cls_len = r.u16()
        cls_name = data[r.pos:r.pos + cls_len].decode('latin1')
        r.pos += cls_len
        prop_count = r.u32()
        props = {}
        prop_list = []
        for pi in range(prop_count):
            nlen = r.u16()
            pname = data[r.pos:r.pos + nlen].decode('latin1')
            r.pos += nlen
            ptype = r.u16()
            flags = r.u16()
            unk = r.data[r.pos]
            r.pos += 1
            size = r.u16()
            pdata = data[r.pos:r.pos + size]
            r.pos += size
            value = decode_prop_value(ptype, pdata)
            item = {'name': pname, 'type': ptype, 'flags': flags, 'size': size, 'value': value}
            prop_list.append(item)
            props[pname] = value
        objects.append({'index': idx, 'object_id': obj_id, 'class': cls_name, 'props': props, 'prop_list': prop_list})
    end_pos = r.pos
    return {'count': count, 'extra': extra, 'start_offset': obj_pos, 'end_offset': end_pos, 'objects': objects}


def build_texture_index(rez_dir: Path):
    index = {}
    if rez_dir is None or not rez_dir.exists():
        return index
    for p in rez_dir.rglob('*'):
        if p.is_file():
            rel = p.relative_to(rez_dir).as_posix().lower()
            index[rel] = p
    return index


def export_obj(meta_nodes, out_obj: Path, out_mtl: Path):
    # 收集每个贴图材质对应的三角面（只保留非 LightAnim 段，坏 UV 三角面跳过）。
    mat_faces = {}
    mat_order = []
    mat_tex = {}
    dropped_bad_uv = 0
    dropped_bad_pos = 0
    collision_only_tris = 0
    dropped_invalid_index = 0
    dropped_lightanim = 0
    untextured_tri = 0
    used_vertices = {}
    v_lines = []
    vt_lines = []
    f_lines_by_mat = {}
    total_exported_tris = 0
    exported_verts = 0
    for node in meta_nodes:
        secs = node['sections']
        tris = node['triangles']
        verts = node['vertices']
        # 预计算每个顶点是否可用于 UV 输出
        bad_uv_vertex = [False] * len(verts)
        bad_pos_vertex = [False] * len(verts)
        for i, (x, y, z, u, v) in enumerate(verts):
            if not (math.isfinite(u) and math.isfinite(v)):
                bad_uv_vertex[i] = True
            if not (math.isfinite(x) and math.isfinite(y) and math.isfinite(z)):
                bad_pos_vertex[i] = True
        start = 0
        for sec in secs:
            tc = sec['triangle_count']
            if sec['texture'] == LIGHTANIM_NAME:
                dropped_lightanim += tc
                start += tc
                continue
            tex = sec['texture']
            collision_only = not tex.strip()
            mat = 'collision_only' if collision_only else make_material_name(tex)
            if mat not in mat_tex:
                mat_tex[mat] = tex
                mat_order.append(mat)
                f_lines_by_mat[mat] = []
            if not tex:
                untextured_tri += tc
            for ti in range(start, min(start + tc, len(tris))):
                a, b, c, _poly = tris[ti]
                if a >= len(verts) or b >= len(verts) or c >= len(verts):
                    dropped_invalid_index += 1
                    continue
                if bad_pos_vertex[a] or bad_pos_vertex[b] or bad_pos_vertex[c]:
                    dropped_bad_pos += 1
                    continue
                if not collision_only and (bad_uv_vertex[a] or bad_uv_vertex[b] or bad_uv_vertex[c]):
                    dropped_bad_uv += 1
                    continue
                indices = []
                for vi in (a, b, c):
                    key = (node['name'], vi)
                    if key not in used_vertices:
                        x, y, z, u, v = verts[vi]
                        if collision_only:
                            u, v = 0.0, 0.0
                        exported_verts += 1
                        # 写 v 和 vt 两个索引都使用同一个序号，便于 OBJ/Blender 导入
                        v_lines.append('v %.6f %.6f %.6f' % (x, y, z))
                        vt_lines.append('vt %.6f %.6f' % (u, v))
                        used_vertices[key] = exported_verts
                    indices.append(used_vertices[key])
                # 保持原三角面绕序
                f_lines_by_mat[mat].append('f %d/%d %d/%d %d/%d' % (indices[0], indices[0], indices[1], indices[1], indices[2], indices[2]))
                total_exported_tris += 1
                if collision_only:
                    collision_only_tris += 1
            start += tc
        if start < len(tris):
            # 理论上 section 覆盖全部三角形；留下多余索引记录异常
            dropped_invalid_index += len(tris) - start
    out_obj.parent.mkdir(parents=True, exist_ok=True)
    with out_obj.open('w', encoding='utf-8', newline='\n') as f:
        f.write('# RF205 MEXICO_AIBOT_TD.DAT exported geometry\n')
        f.write('mtllib %s\n' % out_mtl.name)
        f.write('o MEXICO_AIBOT_TD\n')
        for line in v_lines:
            f.write(line + '\n')
        for line in vt_lines:
            f.write(line + '\n')
        for mat in mat_order:
            faces = f_lines_by_mat.get(mat, [])
            if not faces:
                continue
            f.write('usemtl %s\n' % mat)
            for line in faces:
                f.write(line + '\n')
    with out_mtl.open('w', encoding='utf-8', newline='\n') as f:
        f.write('# RF205 materials (texture paths mapped in map_meta.json)\n')
        for mat in mat_order:
            f.write('newmtl %s\nKd 0.8 0.8 0.8\nKs 0.0 0.0 0.0\nNs 10.0\n\n' % mat)
    stats = {
        'exported_vertices': exported_verts,
        'exported_triangles': total_exported_tris,
        'dropped_lightanim_triangles': dropped_lightanim,
        'dropped_bad_uv_triangles': dropped_bad_uv,
        'dropped_bad_pos_triangles': dropped_bad_pos,
        'collision_only_triangles': collision_only_tris,
        'dropped_invalid_index_triangles': dropped_invalid_index,
        'untextured_triangles': untextured_tri,
        'materials': mat_order,
        'material_texture_map': mat_tex,
    }
    return stats


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('dat', type=Path)
    ap.add_argument('--rez-dir', type=Path, default=None, help='已解包的 REZ 目录，用于检查贴图是否存在')
    ap.add_argument('--out-dir', type=Path, required=True)
    ap.add_argument('--obj-name', default='mexico.obj')
    args = ap.parse_args()
    data = args.dat.read_bytes()
    render = parse_dat(data)
    objects = parse_object_block(data)
    nodes = render['nodes']
    # 统计渲染数据
    standard_nodes = [n for n in nodes if not n['is_sky']]
    all_vertices = sum(n['vertex_count'] for n in nodes)
    all_tris = sum(n['triangle_count'] for n in nodes)
    lightanim_tris = sum(s['triangle_count'] for n in nodes for s in n['sections'] if s['texture'] == LIGHTANIM_NAME)
    real_textured_tris = all_tris - lightanim_tris
    lightmap_sections = sum(1 for n in nodes for s in n['sections'] if s['texture'] == LIGHTANIM_NAME and s['lightmap_bytes'] > 0)
    lightmap_bytes = sum(s['lightmap_bytes'] for n in nodes for s in n['sections'] if s['texture'] == LIGHTANIM_NAME)
    section_total = sum(len(n['sections']) for n in nodes)
    # 顶点包围盒（普通地图节点）与天空
    def bounds_of(node_list):
        mn = [float('inf')] * 3
        mx = [float('-inf')] * 3
        for n in node_list:
            for x, y, z, u, v in n['vertices']:
                if not (math.isfinite(x) and math.isfinite(y) and math.isfinite(z)):
                    continue
                mn[0] = min(mn[0], x); mn[1] = min(mn[1], y); mn[2] = min(mn[2], z)
                mx[0] = max(mx[0], x); mx[1] = max(mx[1], y); mx[2] = max(mx[2], z)
        return {'min': mn, 'max': mx, 'size': [mx[i] - mn[i] for i in range(3)]}
    bounds = bounds_of(standard_nodes)
    sky_bounds = bounds_of([n for n in nodes if n['is_sky']])
    # 贴图存在性检查
    tex_index = build_texture_index(args.rez_dir)
    def tex_file_for(tex_name):
        norm = normalize_tex(tex_name)
        if norm in tex_index:
            return norm
        # DUST 贴图在包内路径为 MAP8/DUST/<name>.dtx，DAT 中写作 map8/dust/<name>.dtx；天空在 TEXFX/SKY
        alt = norm.replace('map8/', 'map8/')
        return alt if alt in tex_index else None
    mat_tex = {}
    mat_sections = {}
    mat_tris = {}
    for n in nodes:
        for s in n['sections']:
            if s['texture'] == LIGHTANIM_NAME:
                continue
            mat = make_material_name(s['texture'])
            mat_tex[mat] = s['texture']
            mat_sections[mat] = mat_sections.get(mat, 0) + 1
            mat_tris[mat] = mat_tris.get(mat, 0) + s['triangle_count']
    materials = []
    missing = []
    for mat in sorted(mat_tex, key=lambda m: mat_tex[m]):
        tex_raw = mat_tex[mat]
        norm = normalize_tex(tex_raw)
        if not tex_raw:
            present = None
        else:
            present = (norm in tex_index) if tex_index else None
        tex_file = norm if present else None
        rec = {
            'material': mat,
            'texture': tex_raw,
            'texture_normalized': norm,
            'present_in_rez': present,
            'sections': mat_sections[mat],
            'triangles': mat_tris[mat],
        }
        materials.append(rec)
        if present is False and tex_raw:
            missing.append(rec)
    # 对象分类
    objs = objects['objects']
    def by_class(cls, include_sub=None):
        return [o for o in objs if o['class'] == cls]
    def pval(o, name, default=None):
        return o['props'].get(name, default)
    def name_num(name):
        import re
        m = re.search(r'(\d+)$', name or '')
        return int(m.group(1)) if m else 999999
    spawn_objs = by_class('GameStartPoint')
    spawn_points = []
    c4_areas = []
    for o in spawn_objs:
        nm = pval(o, 'Name', '')
        rec = {
            'name': nm,
            'position': pval(o, 'Pos'),
            'rotation': pval(o, 'Rotation'),
            'render_group': pval(o, 'RenderGroup'),
        }
        if nm.startswith('C4Area'):
            c4_areas.append(rec)
        else:
            spawn_points.append(rec)
    spawn_points.sort(key=lambda x: name_num(x['name']))
    c4_areas.sort(key=lambda x: x['name'])
    lights = []
    for o in by_class('Light'):
        lights.append({
            'name': pval(o, 'Name', ''),
            'position': pval(o, 'Pos'),
            'color': pval(o, 'LightColor'),
            'radius_raw_hex': (o['prop_list'][-1] if False else None),
            'props': o['props'],
        })
    special_fx = []
    for o in by_class('SpecialFX'):
        special_fx.append({'name': pval(o, 'Name'), 'position': pval(o, 'Pos'), 'fx_name': pval(o, 'FxName'), 'props': o['props']})
    cameras = []
    for o in by_class('DefaultCamera'):
        cameras.append({'name': pval(o, 'Name'), 'position': pval(o, 'Pos'), 'rotation': pval(o, 'Rotation'), 'props': o['props']})
    world_endpoints = [{'name': pval(o, 'Name'), 'position': pval(o, 'Pos')} for o in by_class('WorldEndPoint')]
    sun = [{'name': pval(o, 'Name'), 'position': pval(o, 'Pos'), 'rotation': pval(o, 'Rotation'), 'props': o['props']} for o in by_class('StaticSunLight')]
    sky = [{'name': pval(o, 'Name'), 'position': pval(o, 'Pos'), 'props': o['props']} for o in by_class('DemoSkyWorldModel')]
    brushes = [{'name': pval(o, 'Name'), 'position': pval(o, 'Pos')} for o in by_class('Brush')]
    nulls = [{'name': pval(o, 'Name'), 'position': pval(o, 'Pos')} for o in by_class('CNullObject')]
    # 导出几何
    args.out_dir.mkdir(parents=True, exist_ok=True)
    obj_path = args.out_dir / args.obj_name
    mtl_path = obj_path.with_suffix('.mtl')
    geom_stats = export_obj(nodes, obj_path, mtl_path)
    meta = {
        'source_dat': str(args.dat),
        'dat_version': render['version'],
        'header_offsets': render['header_offsets'],
        'render_pos': render['render_pos'],
        'bounds': bounds,
        'sky_bounds': sky_bounds,
        'render_stats': {
            'standard_node_count': len(standard_nodes),
            'sky_node_count': len(nodes) - len(standard_nodes),
            'total_vertex_count': all_vertices,
            'total_triangle_count': all_tris,
            'lightanim_triangle_count': lightanim_tris,
            'textured_triangle_count': real_textured_tris,
            'lightmap_section_count': lightmap_sections,
            'lightmap_bytes': lightmap_bytes,
            'section_count': section_total,
            'world_models': render['world_models'],
        },
        'geometry_export': geom_stats,
        'materials': materials,
        'missing_textures': [m['texture'] for m in missing],
        'spawn_points': spawn_points,
        'c4_areas': c4_areas,
        'special_fx': special_fx,
        'lights': lights,
        'static_sun_light': sun,
        'default_cameras': cameras,
        'world_endpoints': world_endpoints,
        'sky_world_model': sky,
        'brushes': brushes,
        'null_objects': nulls,
        'object_block': {
            'start_offset': objects['start_offset'],
            'end_offset': objects['end_offset'],
            'count': objects['count'],
            'extra': objects['extra'],
            'classes': {c: len(by_class(c)) for c in sorted(set(o['class'] for o in objs))},
        },
        'objects': [{'index': o['index'], 'object_id': o['object_id'], 'class': o['class'], 'props': o['props']} for o in objs],
    }
    meta_path = args.out_dir / 'map_meta.json'
    meta_path.write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding='utf-8')
    # 报告
    bad_uv_nodes = []
    for n in nodes:
        bad = sum(1 for x, y, z, u, v in n['vertices'] if not (math.isfinite(u) and math.isfinite(v)))
        if bad:
            bad_uv_nodes.append((n['name'], bad))
    rep = []
    rep.append('# DAT 导出报告')
    rep.append('')
    rep.append('- 源文件: `%s`' % args.dat)
    rep.append('- DAT 版本: %d；renderDataPosition: %d' % (render['version'], render['render_pos']))
    rep.append('- 普通渲染节点: %d；天空节点: %d；节点总数: %d' % (len(standard_nodes), len(nodes) - len(standard_nodes), len(nodes)))
    rep.append('- 顶点总数(原值): %d；三角面总数: %d；带贴图三角面: %d；LightAnim_BASE 三角面: %d' % (all_vertices, all_tris, real_textured_tris, lightanim_tris))
    rep.append('- 渲染 section 总数: %d；带 lightmap 的 LightAnim_BASE section: %d；lightmap 字节: %d' % (section_total, lightmap_sections, lightmap_bytes))
    rep.append('- 导出顶点: %d；导出三角面: %d；丢弃 LightAnim 三角面: %d；丢弃坏 UV 三角面: %d；丢弃无效索引三角面: %d；空贴图三角面: %d' % (geom_stats['exported_vertices'], geom_stats['exported_triangles'], geom_stats['dropped_lightanim_triangles'], geom_stats['dropped_bad_uv_triangles'], geom_stats['dropped_invalid_index_triangles'], geom_stats['untextured_triangles']))
    rep.append('- 实际顶点包围盒: min=(%.2f, %.2f, %.2f) max=(%.2f, %.2f, %.2f)，尺寸=(%.2f, %.2f, %.2f)' % (bounds['min'][0], bounds['min'][1], bounds['min'][2], bounds['max'][0], bounds['max'][1], bounds['max'][2], bounds['size'][0], bounds['size'][1], bounds['size'][2]))
    rep.append('- 天空节点包围盒: min=%s max=%s' % (sky_bounds['min'], sky_bounds['max']))
    rep.append('- 对象数: %d；extra=%d；类分布: %s' % (objects['count'], objects['extra'], meta['object_block']['classes']))
    rep.append('- 出生点: %d 个；C4 区域: %d 个；灯光: %d 个；SpecialFX: %d 个；默认相机: %d 个；世界端点: %d 个；静态太阳: %d 个；天空模型: %d 个' % (len(spawn_points), len(c4_areas), len(lights), len(special_fx), len(cameras), len(world_endpoints), len(sun), len(sky)))
    rep.append('- 含非有限 UV 的节点: %s' % (bad_uv_nodes if bad_uv_nodes else '无'))
    rep.append('')
    rep.append('## 材质与贴图清单')
    rep.append('')
    rep.append('| 材质名 | DAT 贴图路径 | section | 三角面 | REZ 中存在 |')
    rep.append('| --- | --- | ---: | ---: | --- |')
    for m in materials:
        rep.append('| `%s` | `%s` | %d | %d | %s |' % (m['material'], m['texture'], m['sections'], m['triangles'], '是' if m['present_in_rez'] else ('否（缺失）' if m['present_in_rez'] is False else ('空贴图' if not m['texture'] else '未检查'))))
    rep.append('')
    rep.append('## 缺失贴图')
    rep.append('')
    rep.extend(['- `%s` : %d 个三角面 / %d 个 section' % (m['texture'], m['triangles'], m['sections']) for m in missing])
    rep.append('')
    (args.out_dir / 'export_report.md').write_text('\n'.join(rep) + '\n', encoding='utf-8')
    print('written:', obj_path, mtl_path, meta_path, args.out_dir / 'export_report.md')
    print('exported_triangles=%d exported_vertices=%d bad_uv_dropped=%d missing_textures=%d' % (geom_stats['exported_triangles'], geom_stats['exported_vertices'], geom_stats['dropped_bad_uv_triangles'], len(missing)))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
