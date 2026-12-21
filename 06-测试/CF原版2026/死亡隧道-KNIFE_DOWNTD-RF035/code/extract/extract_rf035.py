#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""RF035 死亡隧道：只读取料、分类导出、纹理解码、Unity 构建输入。"""
import collections
import hashlib
import json
import math
import struct
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
import rez_compat
import dat_base
import dtx_rf035

SRC_REZ = Path(r'D:\Program Files\CF(2)\rez')
WORK = ROOT / 'work'
EXTRACTED = WORK / 'extracted'
RAW = EXTRACTED / 'raw'
PNGDIR = WORK / 'textures' / 'png' / 'Final'
INPUT = WORK / 'unity' / 'input'
GEOM = WORK / 'geometry'
SCALE = 0.01
LIGHTANIM = 'LightAnim_BASE'


def sha(b): return hashlib.sha256(b).hexdigest()


def arch_entries(name):
    p = SRC_REZ / name
    h, ds, ents = rez_compat.parse_archive(p)
    return p, {e['path'].lower().replace('\\', '/'): e for e in ents}


def read_entry(p, e):
    with p.open('rb') as fp:
        fp.seek(e['data_offset'])
        return fp.read(e['size'])


def write_mesh_group(out, name, reltex, flags, verts, tris):
    nb = name.encode('utf-8'); tb = reltex.encode('utf-8')
    out.write(struct.pack('<H', len(nb)) + nb + struct.pack('<H', len(tb)) + tb + struct.pack('<B', flags))
    out.write(struct.pack('<I', len(verts)))
    for x, y, z, u, v in verts:
        out.write(struct.pack('<5f', x, y, z, u, v))
    out.write(struct.pack('<I', len(tris)))
    for a, b, c in tris:
        out.write(struct.pack('<3I', a, b, c))


def main():
    for d in (RAW, PNGDIR, INPUT, GEOM, WORK / 'minimap'):
        d.mkdir(parents=True, exist_ok=True)
    # ---- read RF035.REZ ----
    p, idx = arch_entries('RF035.REZ')
    assert list(idx) == ['knife_downtd.dat'], idx
    ent = idx['knife_downtd.dat']; dat = read_entry(p, ent)
    assert len(dat) == 2981588 and hashlib.md5(dat).hexdigest() == ent['stored_md5']
    (RAW / 'KNIFE_DOWNTD.DAT').write_bytes(dat)
    src_info = {'RF035.REZ': {'bytes': p.stat().st_size, 'sha256': sha(p.read_bytes())},
                'KNIFE_DOWNTD.DAT': {'bytes': len(dat), 'md5': hashlib.md5(dat).hexdigest(), 'sha256': sha(dat)}}
    # ---- parse DAT ----
    rd = dat_base.parse_dat(dat)
    nodes = rd['nodes']
    objblock = dat_base.parse_object_block(dat)
    objs = objblock['objects']
    assert len(nodes) == 19 and len(objs) == 95
    normal_nodes = nodes[:15]
    wm = {n['name']: n for n in nodes[15:]}
    assert set(wm) == {'WorldModel0 #1', 'CNullObject0 #1', 'Sky1100.DemoSkyWorldModel0 #1', 'CSubGravityZone13 #1'}
    # ---- referenced textures ----
    refs = {}
    for n in nodes:
        for s in n['sections']:
            t = s['texture']
            if t and t != LIGHTANIM:
                norm = t.replace('\\', '/').strip('/').lower()
                refs.setdefault(norm, 0); refs[norm] += 1
    archives = {'rf044': ('rf044.rez', 'map15/knife_downtd/'), 'rf020': ('rf020.rez', 'texfx/sky/'), 'rf008': ('rf008.rez', 'map2/alpha.dtx')}
    loaded = {}; tex_records = []; material_to_png = {}
    rawtex_dir = EXTRACTED / 'textures_raw'
    for norm, nsec in sorted(refs.items()):
        stem = 'rf008' if norm == 'map2/alpha.dtx' else ('rf020' if norm.startswith('texfx/sky/') else 'rf044')
        if stem not in loaded: loaded[stem] = arch_entries(archives[stem][0])
        ap, ai = loaded[stem]
        if norm not in ai: raise RuntimeError('missing texture ' + norm)
        e = ai[norm]; raw = read_entry(ap, e)
        assert hashlib.md5(raw).hexdigest() == e['stored_md5']
        d = rawtex_dir / stem; d.mkdir(parents=True, exist_ok=True)
        (d / Path(norm).name).write_bytes(raw)
        key = Path(norm).stem.lower()
        img, h = dtx_rf035.decode_bytes(raw)
        outpng = PNGDIR / (key + '.png'); img.save(outpng)
        hist = img.getchannel('A').histogram() if img.mode == 'RGBA' else None
        nonfull = sum(hist[:255]) if hist else 0
        rec = {'key': key, 'dat_ref': norm, 'archive': ap.name, 'entry': e['path'], 'raw_bytes': len(raw), 'raw_md5': hashlib.md5(raw).hexdigest(),
               'sha256_raw': sha(raw), 'wrapper': h['wrapper'], 'decoded_bytes': h['decoded_bytes'], 'version': h['version'], 'width': h['width'], 'height': h['height'],
               'bpp': h['bpp'], 'flags': h['flags'], 'mipmaps': h['mipmaps'], 'alpha_min': img.getchannel('A').getextrema()[0] if img.mode=='RGBA' else None,
               'alpha_max': img.getchannel('A').getextrema()[1] if img.mode=='RGBA' else None, 'pixels_not_alpha255': nonfull,
               'png': str(outpng.relative_to(ROOT)).replace('\\','/'), 'png_sha256': sha(outpng.read_bytes())}
        tex_records.append(rec)
        if stem == 'rf044': material_to_png[key] = outpng
    material_to_png['alpha'] = PNGDIR / 'alpha.png'
    utex = INPUT.parent.parent / 'RF035Input' / 'Textures'
    utex.mkdir(parents=True, exist_ok=True)
    for png in sorted(PNGDIR.glob('*.png')): (utex / png.name).write_bytes(png.read_bytes())
    # ---- transform ----
    def bounds(ns):
        mn = [float('inf')]*3; mx = [float('-inf')]*3
        for n in ns:
            for x,y,z,u,v in n['vertices']:
                if not all(math.isfinite(q) for q in (x,y,z)): continue
                for i,q in enumerate((x,y,z)):
                    mn[i] = min(mn[i], q); mx[i] = max(mx[i], q)
        return {'min': mn, 'max': mx, 'size': [mx[i]-mn[i] for i in range(3)]}
    rb = bounds(normal_nodes); cx=(rb['min'][0]+rb['max'][0])/2; cz=(rb['min'][2]+rb['max'][2])/2; miny=rb['min'][1]
    def txp(p): return [round((p[0]-cx)*SCALE,6), round((p[1]-miny)*SCALE,6), round((p[2]-cz)*SCALE,6)]
    ub = {'min': txp(rb['min']), 'max': txp(rb['max'])}; ub['size'] = [round(ub['max'][i]-ub['min'][i],6) for i in range(3)]
    # ---- groups ----
    groups = collections.OrderedDict()
    def grp(mat, flags, reltex):
        if mat not in groups: groups[mat] = {'name':mat,'texture':reltex,'flags':flags,'verts':[],'tris':[],'vmap':{}}
        return groups[mat]
    def add_node(n, ni, mat, flags, reltex, start, tc):
        g = grp(mat, flags, reltex); nt = 0
        for a,b,c,_ in n['triangles'][start:start+tc]:
            ids=[]
            for vi in (a,b,c):
                k=(ni,vi)
                if k not in g['vmap']:
                    g['vmap'][k]=len(g['verts']); x,y,z,u,v=n['vertices'][vi]; g['verts'].append((*txp((x,y,z)),u,v))
                ids.append(g['vmap'][k])
            g['tris'].append(tuple(ids)); nt += 1
        assert nt == tc
    anyalpha = {r['key']: r['pixels_not_alpha255'] > 0 for r in tex_records}
    for ni,n in enumerate(normal_nodes):
        start=0
        for s in n['sections']:
            tc=s['triangle_count']
            if s['texture'] == LIGHTANIM:
                start += tc; continue
            norm=s['texture'].replace('\\','/').strip('/').lower(); key=Path(norm).stem.lower()
            if norm == 'map2/alpha.dtx':
                g=grp('alpha_mask', 8, '')
                for a,b,c,_ in n['triangles'][start:start+tc]:
                    base=len(g['verts'])
                    for vi in (a,b,c):
                        x,y,z,u,v=n['vertices'][vi]; g['verts'].append((*txp((x,y,z)),0.0,0.0))
                    g['tris'].append((base,base+1,base+2))
                start += tc; continue
            assert key in material_to_png, key
            flags = 16 if anyalpha.get(key) else 0
            add_node(n,ni,key,flags,'Textures/'+key+'.png',start,tc)
            start += tc
    wm0=wm['WorldModel0 #1']; add_node(wm0,15,'knife_downtd_21',32,'Textures/knife_downtd_21.png',0,48)
    binpath = INPUT / 'rf035_mesh.bin'; render_stats=[]
    with binpath.open('wb') as f:
        f.write(b'RFM1'); f.write(struct.pack('<I', len(groups)))
        for g in groups.values():
            assert len(g['verts']) > 0 and len(g['tris']) > 0
            write_mesh_group(f,g['name'],g['texture'],g['flags'],g['verts'],g['tris'])
            render_stats.append({'name':g['name'],'texture':g['texture'],'flags':g['flags'],'vertices':len(g['verts']),'triangles':len(g['tris'])})
    # ---- objects metadata ----
    def props(cls): return [o for o in objs if o['class']==cls]
    spawns=[]
    for o in props('GameStartPoint'):
        nm=o['props']['Name']; idx=int(nm.replace('GameStartPoint',''))
        rawrot=o['props'].get('Rotation',[0,0,0,0]); yaw=rawrot[1] if len(rawrot)>1 else 0.0
        spawns.append({'index':idx,'name':nm,'position':txp(o['props']['Pos']),'raw_position':o['props']['Pos'],'raw_yaw_rad':yaw,'unity_yaw_deg':round(yaw*180.0/math.pi,4),'side':'pos_z' if o['props']['Pos'][2]>0 else 'neg_z'})
    spawns.sort(key=lambda s:s['index']); assert len(spawns)==16
    lights=[]
    for o in props('Light'):
        pr=o['props']; rv=pr.get('LightRadius',0)
        if isinstance(rv,int): rv=struct.unpack('<f',struct.pack('<I',rv & 0xffffffff))[0]
        lights.append({'name':pr.get('Name'),'position':txp(pr['Pos']),'raw_position':pr['Pos'],'color':pr.get('LightColor'),'radius':round(rv,4),'brightness':pr.get('BrightScale'),'size':pr.get('Size')})
    suns=[]
    for o in props('StaticSunLight'):
        pr=o['props']; suns.append({'name':pr.get('Name'),'position':txp(pr['Pos']),'raw_position':pr['Pos'],'raw_rotation':pr.get('Rotation'),'color':pr.get('InnerColor'),'brightness':pr.get('BrightScale')})
    def hexf(pr,key):
        val=pr.get(key); raw=bytes.fromhex(val['hex'])
        return [round(x,4) for x in struct.unpack('<%df'%(len(raw)//4),raw)]
    pg=props('PolyGrid')[0]; pgp=pg['props']; pgdims=hexf(pgp,'Dims')
    water={'position':txp(pgp['Pos']),'raw_position':pgp['Pos'],'dims':pgdims,'color1':pgp.get('Color1'),'color2':pgp.get('Color2'),'alpha':pgp.get('Alpha'),'type':pgp.get('PolyGridType'),'fresnel':pgp.get('Fresnel'),'backface_cull':pgp.get('BackfaceCull'),'surface_type':pgp.get('SurfaceType'),'base_reflection':pgp.get('BaseReflection'),'volume_i_o_r':pgp.get('VolumeIOR'),'num_polies_x':pgp.get('NumPoliesX'),'num_polies_y':pgp.get('NumPoliesY'),'env_map':pgp.get('EnvMapName'),'sprite_surface':pgp.get('SpriteSurfaceName'),'source_bounds_unity': {'center':txp(pgp['Pos']),'size':[round(x*SCALE,4) for x in pgdims[:3]]}}
    mod=props('PolyGridModifier')[0]['props']; water_mod={'position':txp(mod['Pos']),'raw_position':mod['Pos'],'dims':hexf(mod,'Dims'),'accel_amount':mod.get('AccelAmount'),'start_enabled':mod.get('StartEnabled')}
    grav=props('CSubGravityZone')[0]['props']; gravity={'name':grav.get('Name'),'position':txp(grav['Pos']),'raw_position':grav['Pos'],'gravity':grav.get('Gravity'),'accelation':grav.get('Accelation'),'water':grav.get('bWater'),'zone_priority':grav.get('fZonePriority'),'decision':'user confirmed no felt gravity effect in original; normal falling; do not implement custom physics'}
    sky={}; n=wm['Sky1100.DemoSkyWorldModel0 #1']; start=0
    for s in n['sections']:
        nx=ny=nz=0.0
        for a,b,c,_ in n['triangles'][start:start+s['triangle_count']]:
            va,vb,vc=n['vertices'][a],n['vertices'][b],n['vertices'][c]
            ux,uy,uz=vb[0]-va[0],vb[1]-va[1],vb[2]-va[2]; vx,vy,vz=vc[0]-va[0],vc[1]-va[1],vc[2]-va[2]
            nx+=uy*vz-uz*vy; ny+=uz*vx-ux*vz; nz+=ux*vy-uy*vx
        L=math.sqrt(nx*nx+ny*ny+nz*nz) or 1
        sky[s['texture'].replace('\\','/').split('/')[-1].lower()]={'normal_raw':[round(nx/L,3),round(ny/L,3),round(nz/L,3)],'triangles':s['triangle_count']}
        start += s['triangle_count']
    meta={'source':src_info,'dat_version':rd['version'],'header_offsets':rd['header_offsets'],'render_pos':rd['render_pos'],'object_block':{'start':objblock['start_offset'],'end':objblock['end_offset'],'count':objblock['count'],'extra':objblock['extra']},
          'raw_bounds_normal15':rb,'unity_bounds':ub,'scale':SCALE,'raw_center_x':cx,'raw_min_y':miny,'raw_center_z':cz,
          'node_counts':[{'index':i,'name':n['name'],'vertices':n['vertex_count'],'triangles':n['triangle_count'],'sections':len(n['sections'])} for i,n in enumerate(nodes)],
          'spawns':spawns,'lights':lights,'static_sun':suns,'water_polygrid':water,'water_modifier':water_mod,'gravity_zone':gravity,'sky_faces':sky,
          'object_classes':dict(collections.Counter(o['class'] for o in objs)),'groups':render_stats,'textures':tex_records}
    (GEOM/'map_meta.json').write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding='utf-8')
    points={'scale':SCALE,'raw_center_x':cx,'raw_min_y':miny,'raw_center_z':cz,'raw_bounds':rb,'unity_bounds':ub,'spawn_points':spawns,'lights':lights,'static_sun_light':suns,'water_polygrid':water,'water_modifier':water_mod,'gravity_zone':gravity,'sky_faces':sky}
    txt=json.dumps(points,ensure_ascii=False,indent=2)
    (INPUT/'map_points.json').write_text(txt,encoding='utf-8'); (INPUT/'map_meta.json').write_text(txt,encoding='utf-8')
    matrecs=[{'name':g['name'],'texture':g['texture'],'flags':g['flags'],'vertices':len(g['verts']),'triangles':len(g['tris'])} for g in groups.values()]
    (INPUT/'materials.json').write_text(json.dumps(matrecs,ensure_ascii=False,indent=2),encoding='utf-8')
    r=[]; r+=['# RF035 导出报告','',f'- 源 DAT 版本 {rd["version"]}，{len(dat)} 字节，SHA256 {sha(dat)}。',f'- 普通 15 节点包围盒 raw min={rb["min"]} max={rb["max"]}。',f'- 缩放 {SCALE}，Unity 包围盒 min={ub["min"]} max={ub["max"]}，尺寸 {ub["size"]}。',f'- 节点 {len(nodes)} 个，对象 {len(objs)} 个。',f'- 渲染分组 {len(render_stats)} 个（含 1 个不可见 ALPHA 碰撞组），合计顶点 {sum(x["vertices"] for x in render_stats)}，三角面 {sum(x["triangles"] for x in render_stats)}。','', '| 分组 | 贴图 | flags | 顶点 | 三角面 |','| --- | --- | ---: | ---: | ---: |']
    for x in render_stats: r.append(f'| {x["name"]} | {x["texture"]} | {x["flags"]} | {x["vertices"]} | {x["triangles"]} |')
    r+=['','- flags：16 = 透明混合（_13）；32 = 半透明长模型（_21，Alpha 0.9）；8 = 仅碰撞、不渲染（ALPHA 全透明）。']
    (GEOM/'export_report.md').write_text('\n'.join(r)+'\n',encoding='utf-8')
    tr=['# RF035 纹理解码报告','', '| 文件 | 来源归档 | 包装 | 编码 | 尺寸 | alpha 最小-最大 | 非全不透明像素 | PNG SHA256 前12位 |','| --- | --- | --- | --- | --- | --- | ---: | --- |']
    for x in tex_records: tr.append(f'| {x["key"]} | {x["archive"]} | {x["wrapper"]} | bpp{x["bpp"]} flags{x["flags"]} | {x["width"]}x{x["height"]} | {x["alpha_min"]}-{x["alpha_max"]} | {x["pixels_not_alpha255"]} | {x["png_sha256"][:12]} |')
    (WORK/'textures'/'texture_report.md').write_text('\n'.join(tr)+'\n',encoding='utf-8')
    print('DAT',len(dat),'nodes',len(nodes),'objects',len(objs),'textures',len(tex_records),'groups',len(render_stats),'verts',sum(x['vertices'] for x in render_stats),'tris',sum(x['triangles'] for x in render_stats))
    for x in render_stats: print(' ',x)
    print('spawns',[(s['name'],s['position'],s['unity_yaw_deg']) for s in spawns])
    print('water',water['position'],water['source_bounds_unity'],'sky',sky)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
