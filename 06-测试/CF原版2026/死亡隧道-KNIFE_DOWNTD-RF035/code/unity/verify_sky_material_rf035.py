#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R28 静态回归：RF035 天空穹顶材质必须引用包内可用的 RF035/TempLit，不能指向悬空 Shader。"""
import argparse
import hashlib
import os
import sys
from pathlib import Path
import UnityPy

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_ASSET = ROOT / 'output/game/UnityCrossFire_Data/sharedassets13.assets'
DEFAULT_BROKEN = ROOT / 'backup/target_before_R28_skyfix/sharedassets13.assets'
EXPECTED_MAT_SHA = '786889209043'
EXPECTED_MAT_BYTES = 276


def sha(data):
    return hashlib.sha256(data).hexdigest()


def load_objects(path):
    env = UnityPy.load(str(path))
    return {o.path_id: o for o in env.objects}


def verify_asset(path, broken=None):
    errors = []
    path = Path(path)
    objs = load_objects(path)
    counts = {}
    for o in objs.values():
        counts[o.type.name] = counts.get(o.type.name, 0) + 1
    expected_counts = {'Material': 26, 'Mesh': 25, 'Shader': 4, 'Texture2D': 31, 'PreloadData': 1}
    if counts != expected_counts:
        errors.append('对象数量异常 %r' % counts)
    shaders = {}
    for pid, o in objs.items():
        if o.type.name == 'Shader':
            t = o.read_typetree()
            shaders[pid] = ((t.get('m_ParsedForm') or {}).get('m_Name') or '', sha(o.get_raw_data())[:12])
    texs = {pid: o.peek_name() for pid, o in objs.items() if o.type.name == 'Texture2D'}
    mat = objs.get(27)
    raw = b''
    sky = None
    sky_shader_name = '?'
    sky_shader_pid = 0
    if mat is None or mat.type.name != 'Material':
        errors.append('缺少路径 ID 27 的 Material')
    else:
        sky = mat.read_typetree()
        raw = mat.get_raw_data()
        sh = sky.get('m_Shader') or {}
        if sky.get('m_Name') != 'RF035_SKYDOME_MAT':
            errors.append('路径 ID 27 不是 RF035_SKYDOME_MAT')
        sky_shader_pid = int(sh.get('m_PathID') or 0)
        sky_shader_name = shaders.get(sky_shader_pid, ('?', ''))[0]
        if sh.get('m_FileID') != 0 or sky_shader_name != 'RF035/TempLit':
            errors.append('穹顶材质 Shader 未解析到本地 RF035/TempLit: %r' % sh)
        if sha(raw)[:12] != EXPECTED_MAT_SHA or len(raw) != EXPECTED_MAT_BYTES:
            errors.append('穹顶材质属性布局与 R25 实机正常/TempLit 修复版不一致: %d %s' % (len(raw), sha(raw)[:12]))
        props = sky.get('m_SavedProperties') or {}
        texenv = {k: v for k, v in props.get('m_TexEnvs', [])}
        bm = ((texenv.get('_BaseMap') or {}).get('m_Texture') or {})
        lm = ((texenv.get('_LightMap') or {}).get('m_Texture') or {})
        if bm.get('m_FileID') != 0 or bm.get('m_PathID') != 39 or texs.get(39) != 'RF035_SKYDOME':
            errors.append('_BaseMap 未绑定原版天空全景 RF035_SKYDOME: %r' % bm)
        if lm.get('m_FileID') != 0 or lm.get('m_PathID') != 0:
            errors.append('_LightMap 应保持空引用以便 TempLit 使用白色照明: %r' % lm)
        floats = {k: v for k, v in props.get('m_Floats', [])}
        for k, v in {'_Cull': 0.0, '_DstBlend': 0.0, '_SrcBlend': 1.0, '_ZWrite': 1.0}.items():
            if abs(float(floats.get(k, -999)) - v) > 1e-6:
                errors.append('材质浮点属性 %s=%r，期望 %r' % (k, floats.get(k), v))
        colors = {k: v for k, v in props.get('m_Colors', [])}
        bc = colors.get('_BaseColor') or {}
        if any(abs(float(bc.get(c, 0.0)) - 1.0) > 1e-6 for c in ('r', 'g', 'b', 'a')):
            errors.append('_BaseColor 不是白色: %r' % bc)
    # 与损坏的 R27 相比只允许 Material27 的对象载荷改变，其余网格/贴图/碰撞逐字节一致。
    if broken and Path(broken).is_file():
        old = load_objects(broken)
        if set(old) != set(objs):
            errors.append('修复前后对象 ID 集合不同')
        else:
            changed = []
            for pid in old:
                if old[pid].type.name != objs[pid].type.name or old[pid].get_raw_data() != objs[pid].get_raw_data():
                    changed.append(pid)
            if changed != [27]:
                errors.append('应只改变天空材质对象27，实际 payload 变化: %r' % changed)
            oldsky = old[27].read_typetree()
            if (oldsky.get('m_Shader') or {}) != {'m_FileID': 1, 'm_PathID': 4153}:
                errors.append('回滚基线不是预期的 R27 悬空 Shader 资产')
    if errors:
        raise AssertionError('; '.join(errors))
    return {'file': str(path), 'bytes': path.stat().st_size, 'sha256': sha(path.read_bytes()),
            'material_raw_sha12': sha(raw)[:12], 'material_shader': '%s (local pid %d)' % (sky_shader_name, sky_shader_pid),
            'skydome_texture': texs.get(39), 'counts': counts}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('assets', nargs='*', default=[str(DEFAULT_ASSET)], help='待校验的 sharedassets13.assets')
    ap.add_argument('--broken', default=str(DEFAULT_BROKEN), help='R27 损坏基线，仅作逐对象差异比较')
    a = ap.parse_args()
    # 构建源码必须保持同样的修法，防止下次 Unity 重建再次把穹顶指到 URP_LIT。
    cs = (ROOT / 'code/unity/RF035Migration/unity/Assets/Editor/RF035Build.cs').read_text(encoding='utf-8-sig')
    ba = (ROOT / 'code/unity/build_assets_rf035.py').read_text(encoding='utf-8-sig')
    src_errors = []
    if 'Material domeMat=new Material(shader);' not in cs or 'new Material(domeShader)' in cs:
        src_errors.append('RF035Build.cs 穹顶未改用本地编译 TempLit')
    if "if nm=='RF035_MINIMAP_MAT': target=URP_LIT" not in ba or "nm in ('RF035_MINIMAP_MAT','RF035_SKYDOME_MAT')" in ba:
        src_errors.append('build_assets_rf035.py 仍把穹顶材质重定向到外部 URP_LIT')
    if "sky_shader_name!='RF035/TempLit'" not in ba:
        src_errors.append('build_assets_rf035.py 缺少穹顶本地 TempLit 校验')
    if src_errors:
        raise AssertionError('; '.join(src_errors))
    print('OK  构建源码：RF035Build.cs 创建穹顶使用同一份本地编译 TempLit；资产后处理保留本地 Shader 并校验名称')
    for p in a.assets:
        info = verify_asset(p, a.broken)
        print('OK  %s' % info['file'])
        print('    %d bytes sha256=%s' % (info['bytes'], info['sha256']))
        print('    材质27 raw=%d sha=%s -> %s；_BaseMap=Texture2D[39]=%s；其余86个对象与损坏R27逐字节一致' %
              (EXPECTED_MAT_BYTES, info['material_raw_sha12'], info['material_shader'], info['skydome_texture']))
    return 0


if __name__ == '__main__':
    sys.exit(main())
