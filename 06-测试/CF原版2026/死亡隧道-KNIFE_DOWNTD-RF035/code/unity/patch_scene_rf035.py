#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build independent level13 from original level11 byte template for RF035.
Reuses only the level11 scene skeleton, replaces every map-specific renderer/mesh/material,
writes RF035 spawns and own minimap, and points water at UCF native Custom/Water material.
"""
import argparse, json, math, struct, sys
from pathlib import Path
import UnityPy
HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
from scene_compat import quat_to_mat, trs_to_affine, mat_mul, mat_inv, affine_to_trs, set_local_trs
NEW_FILE_ID=3          # level11 externals[2] sharedassets11.assets renamed sharedassets13.assets
RESOURCES_FILE_ID=2    # level11 externals[1] resources.assets
WATER_MATERIAL_PID=1148 # UCF native Material GrimReaperWater001, shader resources.assets pid4152 Custom/Water
MINIMAP_PX_PER_M=8.5

def apply_obj(objs,o,t):
    before=o.get_raw_data(); start=o.byte_start
    after=o.save_typetree(t)
    if len(after)!=len(before): raise RuntimeError('object size changed pid=%d %d -> %d'%(o.path_id,len(before),len(after)))
    return start,after

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--game-data',type=Path,required=True)
    ap.add_argument('--sharedassets13',type=Path,required=True)
    ap.add_argument('--map-points',type=Path,required=True)
    ap.add_argument('--out-scene',type=Path,required=True)
    ap.add_argument('--report',type=Path,default=None)
    args=ap.parse_args()
    orig=bytearray((args.game_data/'level11').read_bytes()); out=bytearray(orig)
    envA=UnityPy.load(str(args.sharedassets13)); sfA=next(v for v in envA.files.values() if hasattr(v,'objects'))
    mats={}; meshes={}; texs={}
    for pid,o in sfA.objects.items():
        if o.type.name=='Texture2D':
            try: texs[o.peek_name() or '']=pid
            except Exception: pass
        elif o.type.name=='Material': mats[o.read_typetree().get('m_Name','')]=pid
        elif o.type.name=='Mesh': meshes[o.read_typetree().get('m_Name','')]=pid
    groups=[]
    for name,pid in sorted(mats.items()):
        if name.startswith('MAT_knife_downtd_') or name=='MAT_lamp':
            key=name[4:]; mn='MESH_'+key
            if mn not in meshes: raise RuntimeError('missing mesh '+mn)
            groups.append((key,meshes[mn],pid))
    # R12: original materials, only _02 split into inner pipe wall + outer walls => 22 visible material groups.
    if len(groups)!=22: raise RuntimeError('expected 22 material groups (_02 pipe/outer split only) got %d'%len(groups))
    collision_pid=meshes.get('MESH_RF035_COLLISION'); water_pid=meshes.get('MESH_RF035_WATER'); water_mat_pid=mats.get('MAT_RF035_WATER_PLACEHOLDER'); sky_pid=mats.get('RF035_SKYBOX'); minimap_pid=texs.get('RF035_MINIMAP'); dome_mesh_pid=meshes.get('MESH_RF035_SKYDOME'); dome_mat_pid=mats.get('RF035_SKYDOME_MAT')
    for nm,val in [('collision mesh',collision_pid),('water mesh',water_pid),('skybox material',sky_pid),('minimap texture',minimap_pid),('dome mesh',dome_mesh_pid),('dome material',dome_mat_pid)]:
        if val is None: raise RuntimeError('missing '+nm)
    print('groups',len(groups),'collision',collision_pid,'water mesh',water_pid,'skybox',sky_pid,'minimap',minimap_pid)
    # R27: report the triangle count of the mesh actually referenced, instead of the old render-merged 7262 constant.
    _cm=sfA.objects[collision_pid].read_typetree()
    collision_tris_source=sum(int(s.get('indexCount',0)) for s in (_cm.get('m_SubMeshes') or []))//3
    # Analyze original level11 only (source is read-only)
    env=UnityPy.load(str(args.game_data/'level11')); sf=next(v for v in env.files.values() if hasattr(v,'objects')); objs=sf.objects
    ext_paths=[e.path for e in sf.externals]
    if ext_paths[2]!='sharedassets11.assets' or ext_paths[1]!='resources.assets': raise RuntimeError('unexpected level11 externals '+repr(ext_paths))
    type_of={pid:o.type.name for pid,o in objs.items()}
    go_name={}; go_tree={}
    for pid,o in objs.items():
        if o.type.name=='GameObject':
            t=o.read_typetree(); go_name[pid]=t.get('m_Name',''); go_tree[pid]=[c['component']['m_PathID'] for c in t.get('m_Component',[]) if c['component'].get('m_FileID',0)==0]
    transforms={pid:o.read_typetree() for pid,o in objs.items() if o.type.name=='Transform'}
    world_cache={}
    def world_of(tpid):
        if tpid in world_cache: return world_cache[tpid]
        t=transforms[tpid]; local=trs_to_affine(t); f=t['m_Father']['m_PathID']
        w=mat_mul(world_of(f),local) if f and f in transforms else local
        world_cache[tpid]=w; return w
    for tid in transforms: world_of(tid)
    info=[]
    for pid,o in objs.items():
        if o.type.name!='MeshRenderer': continue
        t=o.read_typetree(); gopid=t['m_GameObject']['m_PathID']; comps=go_tree.get(gopid,[])
        info.append({'mr':pid,'go':gopid,'tr':next((c for c in comps if type_of.get(c)=='Transform'),None),'mf':next((c for c in comps if type_of.get(c)=='MeshFilter'),None),'mc':next((c for c in comps if type_of.get(c)=='MeshCollider'),None)})
    info.sort(key=lambda r:(0 if r['mc'] else 1,r['go']))
    print('template renderer slots',len(info),'with original collider',sum(1 for r in info if r['mc']))
    if len(groups)+2>len(info): raise RuntimeError('not enough renderer slots')
    def write(o,t):
        s,after=apply_obj(objs,o,t); out[s:s+len(after)]=after
    # 1 disable inherited colliders and non-mesh renderers
    for pid,o in objs.items():
        if o.type.name=='BoxCollider':
            t=o.read_typetree(); t['m_Enabled']=False; write(o,t)
        elif o.type.name=='MeshCollider':
            t=o.read_typetree(); t['m_Enabled']=False; t['m_Mesh']={'m_FileID':0,'m_PathID':0}; write(o,t)
        elif o.type.name in ('ParticleSystemRenderer','TrailRenderer','LineRenderer','SpriteRenderer','SkinnedMeshRenderer'):
            t=o.read_typetree()
            if 'm_Enabled' in t: t['m_Enabled']=False
            write(o,t)
    def parent_world(pid):
        f=pid and transforms[pid]['m_Father']['m_PathID']
        return world_cache.get(f,[1,0,0,0,0,1,0,0,0,0,1,0]) if f else [1,0,0,0,0,1,0,0,0,0,1,0]
    def place_world_identity(r):
        tr=objs[r['tr']]; tt=dict(transforms[r['tr']]); local=mat_inv(parent_world(r['tr'])); set_local_trs(tt,affine_to_trs(local)); write(tr,tt)
    # 2 replace first 21 used slots with RF035 material groups
    used=info[:len(groups)]
    for i,(r,(key,mpid,matid)) in enumerate(zip(used,groups)):
        t=objs[r['mf']].read_typetree(); t['m_Mesh']={'m_FileID':NEW_FILE_ID,'m_PathID':mpid}; write(objs[r['mf']],t)
        t=objs[r['mr']].read_typetree(); old=t.get('m_Materials',[])
        if not old: raise RuntimeError('empty old material array')
        t['m_Materials']=[{'m_FileID':NEW_FILE_ID,'m_PathID':matid} for _ in old]; t['m_Enabled']=True; write(objs[r['mr']],t); place_world_identity(r)
        print('render slot',i,key,'go',go_name.get(r['go'],''))
    # 3 one combined collision MeshCollider on first used renderer that originally carries a MeshCollider
    carrier=next((r for r in used if r.get('mc')),None)
    if carrier is None: raise RuntimeError('no used renderer had a MeshCollider carrier')
    t=objs[carrier['mc']].read_typetree(); t['m_Enabled']=True; t['m_Convex']=False; t['m_Mesh']={'m_FileID':NEW_FILE_ID,'m_PathID':collision_pid}; write(objs[carrier['mc']],t)
    print('collision carrier go',go_name.get(carrier['go'],''),'collider pid',carrier['mc'])
    # 4 next slot becomes water surface, using UCF native reusable water material from resources.assets
    water_r=info[len(groups)]
    if not water_r['mf'] or not water_r['mr'] or not water_r['tr']: raise RuntimeError('water carrier incomplete')
    t=objs[water_r['mf']].read_typetree(); t['m_Mesh']={'m_FileID':NEW_FILE_ID,'m_PathID':water_pid}; write(objs[water_r['mf']],t)
    t=objs[water_r['mr']].read_typetree(); old=t.get('m_Materials',[]) or [{}]
    if water_mat_pid is None: raise RuntimeError('missing original water material')
    t['m_Materials']=[{'m_FileID':NEW_FILE_ID,'m_PathID':water_mat_pid} for _ in old]; t['m_Enabled']=True
    for k,v in [('m_CastShadows',0),('m_ReceiveShadows',True)]:
        if k in t: t[k]=v
    write(objs[water_r['mr']],t); place_world_identity(water_r); print('water carrier go',go_name.get(water_r['go'],''),'material external resources pid',WATER_MATERIAL_PID)
    # 4b next slot carries solid emissive ellipsoid skydome (replaces visible boxy six-sided projection)
    dome_r=info[len(groups)+1]
    if not dome_r['mf'] or not dome_r['mr'] or not dome_r['tr']: raise RuntimeError('dome carrier incomplete')
    t=objs[dome_r['mf']].read_typetree(); t['m_Mesh']={'m_FileID':NEW_FILE_ID,'m_PathID':dome_mesh_pid}; write(objs[dome_r['mf']],t)
    t=objs[dome_r['mr']].read_typetree(); old=t.get('m_Materials',[]) or [{}]
    t['m_Materials']=[{'m_FileID':NEW_FILE_ID,'m_PathID':dome_mat_pid} for _ in old]; t['m_Enabled']=True
    for k,v in [('m_CastShadows',0),('m_ReceiveShadows',False),('m_LightProbeUsage',0),('m_ReflectionProbeUsage',0)]:
        if k in t: t[k]=v
    write(objs[dome_r['mr']],t); place_world_identity(dome_r); print('dome carrier go',go_name.get(dome_r['go'],''),'mesh',dome_mesh_pid,'mat',dome_mat_pid)
    # 5 disable all remaining template renderers and clear references
    for r in info[len(groups)+2:]:
        t=objs[r['mf']].read_typetree(); t['m_Mesh']={'m_FileID':0,'m_PathID':0}; write(objs[r['mf']],t)
        t=objs[r['mr']].read_typetree(); t['m_Enabled']=False; t['m_Materials']=[{'m_FileID':0,'m_PathID':0} for _ in t.get('m_Materials',[])]; write(objs[r['mr']],t)
        tt=dict(transforms[r['tr']]); tt['m_LocalScale']={'x':0.0,'y':0.0,'z':0.0}; write(objs[r['tr']],tt)
    # 6 MapManager: spawn arrays, own minimap and calibration
    pts=json.loads(args.map_points.read_text(encoding='utf-8')); spawns=pts['spawn_points']
    if len(spawns)!=16: raise RuntimeError('need 16 spawns')
    mm_pid=None
    for pid,o in objs.items():
        if o.type.name!='MonoBehaviour': continue
        raw=o.get_raw_data()
        if len(raw)==392 and go_name.get(struct.unpack_from('<q',raw,4)[0])=='MapManager': mm_pid=pid; break
    if mm_pid is None: raise RuntimeError('MapManager not found')
    mm=objs[mm_pid]; raw=bytearray(mm.get_raw_data()); n1=struct.unpack_from('<i',raw,92)[0]; p1=96; p2=p1+n1*16; n2=struct.unpack_from('<i',raw,p2)[0]; p2+=4
    if (n1,n2)!=(8,8): raise RuntimeError('unexpected template spawn counts')
    def normdeg(d):
        d=round(d,2)
        if d<=-179.995: d+=360.0
        if d>180.0: d-=360.0
        return d
    first=[1,3,5,7,9,11,13,15]   # odd indices: Z negative, yaw near 0, BL / first array
    second=[0,2,4,6,8,10,12,14]  # even indices: Z positive, yaw near +-180, GR / second array
    for i,si in enumerate(first):
        s=spawns[si]; off=p1+i*16; x,y,z=s['position']; struct.pack_into('<4f',raw,off,x,y,z,normdeg(s['unity_yaw_deg']))
    for i,si in enumerate(second):
        s=spawns[si]; off=p2+i*16; x,y,z=s['position']; struct.pack_into('<4f',raw,off,x,y,z,normdeg(s['unity_yaw_deg']))
    if len(raw)!=392: raise RuntimeError('MapManager raw len changed %d'%len(raw))
    struct.pack_into('<iq',raw,364,NEW_FILE_ID,minimap_pid); struct.pack_into('<3f',raw,376,0.0,0.0,0.0); struct.pack_into('<f',raw,388,MINIMAP_PX_PER_M)
    s0=mm.byte_start; out[s0:s0+len(raw)]=raw
    # SpawnVel BL/GR moved to each spawn group centroid
    def centroid(idxs): return [sum(spawns[i]['position'][k] for i in idxs)/len(idxs) for k in range(3)]
    cBL=centroid(first); cGR=centroid(second)
    for pid,t in transforms.items():
        nm=go_name.get(t['m_GameObject']['m_PathID'],'')
        if nm in ('SpawnVel_BL','SpawnVel_GR'):
            c=cBL if nm=='SpawnVel_BL' else cGR
            f=t['m_Father']['m_PathID']; pw=world_cache.get(f,[1,0,0,0,0,1,0,0,0,0,1,0]) if f else [1,0,0,0,0,1,0,0,0,0,1,0]
            desired=[1,0,0,0,0,1,0,0,0,0,1,0]; desired[3],desired[7],desired[11]=c
            local=mat_mul(mat_inv(pw),desired); t2=dict(t); set_local_trs(t2,affine_to_trs(local)); write(objs[pid],t2)
            print('moved',nm,'to',c)
    # 7 RenderSettings and stale PPtr cleanup
    for pid,o in objs.items():
        if o.type.name=='RenderSettings':
            t=o.read_typetree(); t['m_SkyboxMaterial']={'m_FileID':NEW_FILE_ID,'m_PathID':sky_pid}; t['m_GeneratedSkyboxReflection']={'m_FileID':0,'m_PathID':0}; t['m_AmbientMode']=3; t['m_AmbientSkyColor']={'r':0.340,'g':0.305,'b':0.320,'a':1.0}; t['m_AmbientIntensity']=1.0; write(o,t); print('R7 skybox local',sky_pid,'ambient warm-neutral fill 0.340/0.305/0.320 (~2.1x R6): lift shadowed upper walls/faces toward lit concrete, keep beige-gray hue'); break
    for pid,o in objs.items():
        if o.type.name=='LightmapSettings':
            t=o.read_typetree(); t['m_LightProbes']={'m_FileID':0,'m_PathID':0}; write(o,t); break
    # 7b R5: source StaticSunLight Rotation is Euler XYZ radians [1.401499,0.523599,0,unused]. Previous R0-R4 left inherited DeathRing sun orientation untouched,
    # which cast hard shadows in wrong directions (user screenshot 3). Set the template root directional Light world rotation from source Euler (Unity order Z,X,Y).
    def _qm(a,b):
        ax,ay,az,aw=a; bx,by,bz,bw=b; return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)
    for pid,o in objs.items():
        if o.type.name=='Light':
            t=o.read_typetree(); t['m_Color']={'r':0.94,'g':0.82,'b':0.75,'a':1.0}; t['m_Intensity']=0.60; t['m_Shadows']['m_Type']=0; t['m_Shadows']['m_Strength']=0.82; write(o,t)  # R8 Shadows=None: remove misplaced silhouettes (runtime point lights already cast no shadows)
            sunrot=pts['static_sun_light'][0]['raw_rotation']; rx,ry,rz=sunrot[0],sunrot[1],sunrot[2]
            qx=(math.sin(rx/2.0),0.0,0.0,math.cos(rx/2.0)); qy=(0.0,math.sin(ry/2.0),0.0,math.cos(ry/2.0)); qz=(0.0,0.0,math.sin(rz/2.0),math.cos(rz/2.0)); q=_qm(_qm(qy,qx),qz)
            goid=o.read_typetree()['m_GameObject']['m_PathID']; trpid=next(c for c in go_tree[goid] if type_of.get(c)=='Transform'); tt=dict(transforms[trpid]); tt['m_LocalRotation']={'x':q[0],'y':q[1],'z':q[2],'w':q[3]}; write(objs[trpid],tt)
            print('R5 source StaticSun rotation applied EulerXYZ(rad)=',sunrot[:3],'quat=',[round(v,5) for v in q],'R8 color warm beige-gray 0.94/0.82/0.75 intensity0.60; directional shadows DISABLED (m_Type=0) to remove misplaced character silhouettes; fill unchanged R7'); break
    # 8 external path rename, equal length
    oldb=b'sharedassets11.assets'; newb=b'sharedassets13.assets'
    if len(oldb)!=len(newb): raise RuntimeError('external rename length mismatch')
    out=bytearray(bytes(out).replace(oldb,newb)); args.out_scene.parent.mkdir(parents=True,exist_ok=True); args.out_scene.write_bytes(bytes(out))
    if len(out)!=len(orig): raise RuntimeError('scene size changed')
    # 9 read-back static verification
    env2=UnityPy.load(str(args.out_scene)); sf2=next(v for v in env2.files.values() if hasattr(v,'objects')); objs2=sf2.objects
    expected_group_mats={pid for _,_,pid in groups}|{dome_mat_pid,water_mat_pid}; expected_group_meshes={pid for _,pid,_ in groups}|{dome_mesh_pid}
    seen_render=[]; enabled_colliders=[]; box=0; water_refs=0; bad=[]
    if collision_tris_source!=3278: bad.append(('collision source triangles',collision_tris_source))
    for pid,o in objs2.items():
        if o.type.name=='MeshRenderer':
            t=o.read_typetree(); ms=t.get('m_Materials',[])
            if t.get('m_Enabled'):
                if len(ms)!=1: bad.append(('material array len',pid,len(ms)))
                m=ms[0]; seen_render.append((m.get('m_FileID'),m.get('m_PathID')))
        elif o.type.name=='MeshCollider':
            t=o.read_typetree()
            if t.get('m_Enabled'): enabled_colliders.append((t['m_Mesh'].get('m_FileID'),t['m_Mesh'].get('m_PathID'),go_name.get(t['m_GameObject']['m_PathID'],'')))
        elif o.type.name=='BoxCollider' and o.read_typetree().get('m_Enabled'): box+=1
    local_seen={p for f,p in seen_render if f==NEW_FILE_ID}
    if local_seen!=expected_group_mats: bad.append(('render materials mismatch',sorted(expected_group_mats-local_seen),sorted(local_seen-expected_group_mats)))
    external_water=[(f,p) for f,p in seen_render if f!=NEW_FILE_ID]
    if external_water!=[]: bad.append(('unexpected external render refs',external_water))
    if len(seen_render)!=len(groups)+2: bad.append(('enabled renderer count',len(seen_render)))
    if enabled_colliders!=[(NEW_FILE_ID,collision_pid,go_name.get(carrier['go'],''))]: bad.append(('enabled colliders',enabled_colliders))
    # verify each local mesh renderer mesh is expected
    used_meshes=set()
    for pid,o in objs2.items():
        if o.type.name=='MeshFilter':
            t=o.read_typetree(); mm=t.get('m_Mesh',{})
            if mm.get('m_FileID')==NEW_FILE_ID: used_meshes.add(mm.get('m_PathID'))
    for m in expected_group_meshes:
        if m not in used_meshes: bad.append(('missing render mesh use',m))
    # check MapManager fields
    mm2=None
    for pid,o in objs2.items():
        if o.type.name=='MonoBehaviour':
            raw=o.get_raw_data()
            if len(raw)==392 and go_name.get(struct.unpack_from('<q',raw,4)[0])=='MapManager': mm2=raw; break
    if mm2 is None: bad.append(('MapManager missing after save',))
    else:
        sp=struct.unpack_from('<iq',mm2,364); org=struct.unpack_from('<3f',mm2,376); ppd=struct.unpack_from('<f',mm2,388)[0]
        if sp!=(NEW_FILE_ID,minimap_pid) or org!=(0.0,0.0,0.0) or abs(ppd-MINIMAP_PX_PER_M)>1e-6: bad.append(('MapManager minimap',sp,org,ppd))
    rsok=False
    for o in objs2.values():
        if o.type.name=='RenderSettings':
            t=o.read_typetree(); sm=t.get('m_SkyboxMaterial',{}); gr=t.get('m_GeneratedSkyboxReflection',{})
            rsok=(sm.get('m_FileID')==NEW_FILE_ID and sm.get('m_PathID')==sky_pid and gr.get('m_FileID')==0 and gr.get('m_PathID')==0)
    if not rsok: bad.append(('RenderSettings sky/reflection',))
    # report spawn raw readback
    spawn_readback=[]
    if mm2 is not None:
        for i in range(n1): spawn_readback.append(struct.unpack_from('<4f',mm2,p1+i*16))
        for i in range(n2): spawn_readback.append(struct.unpack_from('<4f',mm2,p2+i*16))
    report={'output':str(args.out_scene),'size':len(out),'objects':len(objs2),'externals':[(i,e.path) for i,e in enumerate(sf2.externals)],'render_groups':len(groups),'enabled_renderers':len(seen_render),'water_ref':external_water,'enabled_colliders':enabled_colliders,'box_enabled':box,'collision_tris_source':collision_tris_source,'minimap':{'texture_pid':minimap_pid,'origin':(0,0,0),'px_per_m':MINIMAP_PX_PER_M},'spawn_readback_bl':spawn_readback[:8],'spawn_readback_gr':spawn_readback[8:],'bad':bad}
    if args.report is not None:
        args.report.parent.mkdir(parents=True,exist_ok=True); args.report.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    print('saved',args.out_scene,'size',len(out),'objects',len(objs2),'enabled renderers',len(seen_render),'colliders',enabled_colliders,'box',box,'bad',bad)
    if bad: raise RuntimeError('scene verification failed')
    return 0
if __name__=='__main__': raise SystemExit(main())
