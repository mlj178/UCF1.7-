#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把 Unity 构建出的 sharedassets0 原样原地补丁成 sharedassets12：不重排文件结构。

补丁内容（全部保持文件字节数不变）：
  1) external[0] Resources/unity_builtin_extra -> Resources/../resources.assets（29 字节等长，指向 UCF resources.assets）
  2) external[1] Library/unity default resources -> ./././././/sharedassets1.assets（31 字节等长，指向 UCF sharedassets1.assets）
  3) MAT_* 材质 m_Shader PPtr -> raw fileID=1, pathID=4153（UCF resources.assets 的 URP/Lit）
  4) RF205_SKYBOX 材质 m_Shader PPtr -> raw fileID=2, pathID=86（UCF sharedassets1.assets 的 Skybox/6 Sided）
  5) 内置 TempLit Shader 的 m_Dependencies 和 PreloadData.m_Assets 中的跨文件 PPtr 清零，避免旧内置资源索引错指崩溃
  6) Texture2D m_StreamData 路径 sharedassets0.assets.resS -> sharedassets12.assets.resS（32 字节槽内改长度）
"""
import argparse
import json
import shutil
import struct
from pathlib import Path
import UnityPy

OLD_EXT0 = b'Resources/unity_builtin_extra'
NEW_EXT0 = b'Resources/../resources.assets'
OLD_EXT1 = b'Library/unity default resources'
NEW_EXT1 = b'./././././/sharedassets1.assets'
URP_LIT_FILE_ID = 1
URP_LIT_PATH_ID = 4153
SKYBOX_FILE_ID = 2
SKYBOX_SHADER_PATH_ID = 86
ZERO_PPTR = {'m_FileID': 0, 'm_PathID': 0}


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('--src-assets', type=Path, required=True)
    ap.add_argument('--src-ress', type=Path, required=True)
    ap.add_argument('--out-assets', type=Path, required=True)
    ap.add_argument('--out-ress', type=Path, required=True)
    ap.add_argument('--map-json', type=Path, default=None)
    args = ap.parse_args()
    src = args.src_assets.read_bytes()
    data = bytearray(src)
    for old, new, label in ((OLD_EXT0, NEW_EXT0, 'external[0]'), (OLD_EXT1, NEW_EXT1, 'external[1]')):
        if len(old) != len(new):
            raise RuntimeError('%s alias length mismatch %d vs %d' % (label, len(old), len(new)))
        if data.count(old) != 1:
            raise RuntimeError('%s expected 1 occurrence, got %d' % (label, data.count(old)))
        data = bytearray(data.replace(old, new, 1))
    env = UnityPy.load(str(args.src_assets))
    sf = None
    for k, v in env.files.items():
        if hasattr(v, 'objects'):
            sf = v
            break
    if sf is None:
        raise RuntimeError('cannot load built assets')
    mats = {}
    meshes = {}
    texs = {}
    skybox_pid = None
    minimap_mat_pid = None
    skydome_mat_pid = None
    patched_mats = 0
    patched_shaders = 0
    patched_preload = 0
    for pid, o in sf.objects.items():
        if o.type.name == 'Material':
            t = o.read_typetree()
            name = t.get('m_Name', '')
            mats[name] = pid
            raw = o.get_raw_data()
            start = o.byte_start
            if data[start:start + len(raw)] != raw:
                raise RuntimeError('material raw mismatch at %d for %s' % (start, name))
            target = None
            if name.startswith('MAT_'):
                target = (URP_LIT_FILE_ID, URP_LIT_PATH_ID)
            elif name == 'RF205_SKYBOX':
                target = (SKYBOX_FILE_ID, SKYBOX_SHADER_PATH_ID)
                skybox_pid = pid
            elif name == 'RF205_MINIMAP_MAT':
                target = (URP_LIT_FILE_ID, URP_LIT_PATH_ID)
                minimap_mat_pid = pid
            elif name == 'RF205_SKYDOME_MAT':
                target = (URP_LIT_FILE_ID, URP_LIT_PATH_ID)
                skydome_mat_pid = pid
            if target is not None:
                sh = t.get('m_Shader', {})
                oldpat = struct.pack('<iq', int(sh.get('m_FileID', 0)), int(sh.get('m_PathID', 0)))
                if raw.count(oldpat) != 1:
                    raise RuntimeError('shader PPtr not unique for %s (%d)' % (name, raw.count(oldpat)))
                newpat = struct.pack('<iq', target[0], target[1])
                patched = raw.replace(oldpat, newpat, 1)
                data[start:start + len(patched)] = patched
                if name.startswith('MAT_'):
                    patched_mats += 1
        elif o.type.name == 'Mesh':
            t = o.read_typetree()
            meshes[t.get('m_Name', '')] = pid
        elif o.type.name == 'Texture2D':
            try: texs[o.peek_name() or ''] = pid
            except Exception: pass
        elif o.type.name == 'Shader':
            t = o.read_typetree()
            deps = t.get('m_Dependencies') or []
            if deps:
                before = o.get_raw_data()
                start = o.byte_start
                if data[start:start + len(before)] != before:
                    raise RuntimeError('shader object raw mismatch at %d' % start)
                t['m_Dependencies'] = [dict(ZERO_PPTR) for _ in deps]
                after = o.save_typetree(t)
                if len(after) != len(before):
                    raise RuntimeError('shader dependency patch changed object size')
                data[start:start + len(after)] = after
                patched_shaders += 1
        elif o.type.name == 'PreloadData':
            t = o.read_typetree()
            assets = t.get('m_Assets') or []
            before = o.get_raw_data()
            start = o.byte_start
            if data[start:start + len(before)] != before:
                raise RuntimeError('PreloadData raw mismatch at %d' % start)
            t['m_Assets'] = [dict(ZERO_PPTR) for _ in assets]
            after = o.save_typetree(t)
            if len(after) != len(before):
                raise RuntimeError('PreloadData patch changed object size')
            data[start:start + len(after)] = after
            patched_preload += 1
    if patched_mats == 0:
        raise RuntimeError('no MAT_* materials patched')
    if skybox_pid is None:
        raise RuntimeError('RF205_SKYBOX material missing')
    if minimap_mat_pid is None or 'RF205_MINIMAP' not in texs:
        raise RuntimeError('minimap material/texture missing in build')
    if skydome_mat_pid is None or 'RF205_SKYDOME' not in texs:
        raise RuntimeError('skydome material/texture missing in build')
    # resS path (32-byte slot: i32 length + path + zero pad)
    oldp = b'sharedassets0.assets.resS'
    newp = b'sharedassets12.assets.resS'
    idx = 0
    fixed = 0
    while True:
        i = data.find(oldp, idx)
        if i < 0:
            break
        if i < 4 or struct.unpack_from('<i', data, i - 4)[0] != len(oldp):
            raise RuntimeError('unexpected resS path prefix at %d' % i)
        slot = 4 + len(newp)
        if slot > 32:
            raise RuntimeError('new resS path too long')
        data[i - 4:i - 4 + 32] = struct.pack('<i', len(newp)) + newp + b'\x00' * (32 - slot)
        fixed += 1
        idx = i - 4 + 32
    if fixed == 0:
        raise RuntimeError('no resS path occurrences found')
    args.out_assets.parent.mkdir(parents=True, exist_ok=True)
    args.out_assets.write_bytes(bytes(data))
    shutil.copyfile(args.src_ress, args.out_ress)
    # 重新读取验证
    env2 = UnityPy.load(str(args.out_assets))
    sf2 = None
    for k, v in env2.files.items():
        if hasattr(v, 'objects'):
            sf2 = v
            break
    mats2 = {}
    meshes2 = {}
    texs2 = {}
    bad = []
    shaders_checked = []
    preloads_checked = []
    for pid, o in sf2.objects.items():
        if o.type.name == 'Material':
            t = o.read_typetree()
            nm = t.get('m_Name', '')
            mats2[nm] = pid
            sh = t.get('m_Shader', {})
            if nm.startswith('MAT_'):
                if sh.get('m_FileID') != URP_LIT_FILE_ID or sh.get('m_PathID') != URP_LIT_PATH_ID:
                    bad.append((nm, sh))
            elif nm == 'RF205_SKYBOX':
                if sh.get('m_FileID') != SKYBOX_FILE_ID or sh.get('m_PathID') != SKYBOX_SHADER_PATH_ID:
                    bad.append((nm, sh))
        elif o.type.name == 'Mesh':
            meshes2[o.read_typetree().get('m_Name', '')] = pid
        elif o.type.name == 'Texture2D':
            try: texs2[o.peek_name() or ''] = pid
            except Exception: pass
        elif o.type.name == 'Shader':
            t = o.read_typetree()
            deps = [(d.get('m_FileID'), d.get('m_PathID')) for d in (t.get('m_Dependencies') or [])]
            shaders_checked.append((pid, t.get('m_Name'), deps))
            if any(fid or pid2 for fid, pid2 in deps):
                bad.append(('shader_deps', pid, deps))
        elif o.type.name == 'PreloadData':
            t = o.read_typetree()
            assets = [(d.get('m_FileID'), d.get('m_PathID')) for d in (t.get('m_Assets') or [])]
            preloads_checked.append(assets)
            if any(fid or pid2 for fid, pid2 in assets):
                bad.append(('preload_assets', pid, assets))
    print('patched materials:', patched_mats, 'skybox:', skybox_pid, 'minimap material/texture:', minimap_mat_pid, texs2.get('RF205_MINIMAP'), 'skydome material/texture:', skydome_mat_pid, texs2.get('RF205_SKYDOME'), 'shaders:', patched_shaders, 'preload:', patched_preload, 'resS fixed:', fixed, 'size same:', len(data) == len(src))
    if 'RF205_MINIMAP' not in texs2:
        raise RuntimeError('RF205_MINIMAP texture missing after patch')
    if 'RF205_SKYDOME' not in texs2:
        raise RuntimeError('RF205_SKYDOME texture missing after patch')
    print('externals:', [(i, e.path) for i, e in enumerate(sf2.externals)])
    print('shaders checked:', shaders_checked)
    print('preload assets:', preloads_checked)
    print('bad refs:', len(bad), bad[:5])
    if args.map_json is not None:
        args.map_json.parent.mkdir(parents=True, exist_ok=True)
        args.map_json.write_text(json.dumps({'materials': mats2, 'meshes': meshes2, 'textures': texs2, 'skybox_material': skybox_pid, 'minimap_material': minimap_mat_pid, 'minimap_texture': texs2.get('RF205_MINIMAP'), 'skydome_material': skydome_mat_pid, 'skydome_texture': texs2.get('RF205_SKYDOME')}, ensure_ascii=False, indent=2), encoding='utf-8')
    if bad:
        raise RuntimeError('asset patch verification failed')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
