#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Patch Unity RF035Build sharedassets0 into UCF sharedassets13 without reordering or resizing objects."""
import argparse, json, shutil, struct
from pathlib import Path
import UnityPy

OLD_EXT0=b'Resources/unity_builtin_extra'; NEW_EXT0=b'Resources/../resources.assets'
OLD_EXT1=b'Library/unity default resources'; NEW_EXT1=b'./././././/sharedassets1.assets'
URP_LIT=(1,4153); SKYBOX=(2,86); ZERO={'m_FileID':0,'m_PathID':0}

def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--src-assets',type=Path,required=True); ap.add_argument('--src-ress',type=Path,required=True); ap.add_argument('--out-assets',type=Path,required=True); ap.add_argument('--out-ress',type=Path,required=True); ap.add_argument('--map-json',type=Path,required=True); a=ap.parse_args()
    src=a.src_assets.read_bytes(); data=bytearray(src)
    # R16 source uses one external only: [0] Library/unity default resources. Redirect it to UCF resources.assets (fileID 1).
    if data.count(OLD_EXT0)==1 and data.count(OLD_EXT1)==0:
        data=bytearray(data.replace(OLD_EXT0,NEW_EXT0,1))
    elif data.count(OLD_EXT1)==1:
        padded=b'Resources/../resources.assets//'
        if len(OLD_EXT1)!=len(padded): raise RuntimeError('default resources path length mismatch')
        data=bytearray(data.replace(OLD_EXT1,padded,1))
    else: raise RuntimeError('unexpected externals layout builtin=%d default=%d'%(data.count(OLD_EXT0),data.count(OLD_EXT1)))
    env=UnityPy.load(str(a.src_assets)); sf=next(v for v in env.files.values() if hasattr(v,'objects'))
    mats={}; meshes={}; texs={}; shader_names={}; patched_mats=0; patched_shaders=0; patched_pre=0
    for pid,o in sf.objects.items():
        tn=o.type.name; raw=o.get_raw_data(); start=o.byte_start
        if data[start:start+len(raw)]!=raw: raise RuntimeError('raw mismatch at %d %s'%(start,tn))
        if tn=='Material':
            t=o.read_typetree(); nm=t.get('m_Name',''); mats[nm]=pid
            # R16: tunnel materials keep Unity-compiled RF035/TempLit (unlit, texture * original vertex baked color).
            # R28: sky dome also stays on local RF035/TempLit. Redirecting it to resources.assets URP/Lit PPtr(1,4153) is a dangling shader and turns the sky magenta in UCF.
            if nm=='RF035_MINIMAP_MAT': target=URP_LIT
            else: target=None
            if target is not None:
                sh=t.get('m_Shader',{}); old=struct.pack('<iq',int(sh.get('m_FileID',0)),int(sh.get('m_PathID',0)))
                if raw.count(old)!=1: raise RuntimeError('shader PPtr not unique '+nm)
                new=struct.pack('<iq',*target); patched=raw.replace(old,new,1); data[start:start+len(patched)]=patched; patched_mats+=1
        elif tn=='Shader':
            t=o.read_typetree(); deps=t.get('m_Dependencies') or []
            shader_names[pid]=(t.get('m_ParsedForm') or {}).get('m_Name','')
            if deps:
                t['m_Dependencies']=[dict(ZERO) for _ in deps]; after=o.save_typetree(t)
                if len(after)!=len(raw): raise RuntimeError('shader dependency patch changed size')
                data[start:start+len(after)]=after; patched_shaders+=1
        elif tn=='PreloadData':
            t=o.read_typetree(); assets=t.get('m_Assets') or []
            t['m_Assets']=[dict(ZERO) for _ in assets]; after=o.save_typetree(t)
            if len(after)!=len(raw): raise RuntimeError('PreloadData patch changed size')
            data[start:start+len(after)]=after; patched_pre+=1
        elif tn=='Mesh': meshes[o.read_typetree().get('m_Name','')]=pid
        elif tn=='Texture2D':
            try: texs[o.peek_name() or '']=pid
            except Exception: pass
    # R12: original material per texture, except _02 split into inner pipe wall + outer walls (22 visible + placeholder + minimap + dome + skybox = 26).
    if patched_mats!=1: raise RuntimeError('expected only RF035_MINIMAP_MAT redirected, got %d patched'%patched_mats)
    if 'RF035_SKYBOX' not in mats or 'RF035_MINIMAP_MAT' not in mats or 'RF035_SKYDOME_MAT' not in mats or 'MAT_knife_downtd_21' not in mats: raise RuntimeError('expected materials missing')
    oldp=b'sharedassets0.assets.resS'; newp=b'sharedassets13.assets.resS'; idx=0; fixed=0
    while True:
        i=data.find(oldp,idx)
        if i<0: break
        if i<4 or struct.unpack_from('<i',data,i-4)[0]!=len(oldp): raise RuntimeError('unexpected resS prefix at %d'%i)
        slot=4+len(newp)
        if slot>32: raise RuntimeError('resS path too long')
        data[i-4:i-4+32]=struct.pack('<i',len(newp))+newp+b'\x00'*(32-slot); fixed+=1; idx=i-4+32
    if fixed==0: raise RuntimeError('no resS path patched')
    a.out_assets.parent.mkdir(parents=True,exist_ok=True); a.out_assets.write_bytes(bytes(data)); shutil.copyfile(a.src_ress,a.out_ress)
    # verify reload
    env2=UnityPy.load(str(a.out_assets)); sf2=next(v for v in env2.files.values() if hasattr(v,'objects'))
    mats2={}; meshes2={}; texs2={}; shader_names2={}; material_shaders={}; bad=[]; sh_checked=[]; pre_checked=[]
    for pid,o in sf2.objects.items():
        tn=o.type.name
        if tn=='Material':
            t=o.read_typetree(); nm=t.get('m_Name',''); mats2[nm]=pid; sh=t.get('m_Shader',{}); shp=(sh.get('m_FileID'),sh.get('m_PathID')); material_shaders[nm]=shp
            if nm=='RF035_MINIMAP_MAT':
                if shp!=URP_LIT: bad.append((nm,shp))
            elif nm=='RF035_SKYBOX':
                if shp[0]!=0: bad.append((nm,'expected local compiled skybox',shp))
            elif nm.startswith('MAT_knife_downtd_') or nm in ('MAT_lamp','MAT_RF035_WATER_PLACEHOLDER'):
                if shp[0]!=0: bad.append((nm,'expected local compiled RF035/TempLit',shp))
        elif tn=='Mesh': meshes2[o.read_typetree().get('m_Name','')]=pid
        elif tn=='Texture2D':
            try: texs2[o.peek_name() or '']=pid
            except Exception: pass
        elif tn=='Shader':
            t=o.read_typetree(); shader_names2[pid]=(t.get('m_ParsedForm') or {}).get('m_Name',''); deps=[(d.get('m_FileID'),d.get('m_PathID')) for d in (t.get('m_Dependencies') or [])]; sh_checked.append((pid,deps))
            if any(f or p for f,p in deps): bad.append(('shader_deps',pid,deps))
        elif tn=='PreloadData':
            t=o.read_typetree(); assets=[(d.get('m_FileID'),d.get('m_PathID')) for d in (t.get('m_Assets') or [])]; pre_checked+=assets
            if any(f or p for f,p in assets): bad.append(('preload',assets))
    sky_ptr=material_shaders.get('RF035_SKYDOME_MAT'); sky_shader_name=shader_names2.get(sky_ptr[1]) if sky_ptr and sky_ptr[0]==0 else None
    if sky_ptr is None or sky_ptr[0]!=0 or sky_shader_name!='RF035/TempLit':
        bad.append(('skydome_shader',sky_ptr,sky_shader_name))
    required_meshes=['MESH_RF035_COLLISION','MESH_RF035_WATER','MESH_RF035_SKYDOME','MESH_knife_downtd_21','MESH_knife_downtd_13']+['MESH_knife_downtd_'+x for x in ['01','04','05','06','07','08','09','10','11','12','14','15','16','17','18','19','20']]+['MESH_knife_downtd_02__pipe','MESH_knife_downtd_02__outer']+['MESH_lamp']
    for n in required_meshes:
        if n not in meshes2: bad.append(('missing mesh',n))
    for n in ['RF035_MINIMAP','RF035_SKYDOME','knife_downtd_21','knife_downtd_13','nclear_up','nclearsky01','nclearsky02','nclearsky03','nclearsky04']:
        if n not in texs2: bad.append(('missing texture',n))
    if 'alpha' in texs2: bad.append(('unexpected alpha texture embedded',texs2['alpha']))
    out={'externals':[e.path for e in sf2.externals],'materials':mats2,'meshes':meshes2,'textures':texs2,'urp_lit':URP_LIT,'skybox_shader':SKYBOX,'skydome_shader':{'pptr':sky_ptr,'name':sky_shader_name},'patched_materials':patched_mats,'patched_shaders':patched_shaders,'patched_preload':patched_pre,'ress_paths_fixed':fixed,'size':len(data),'source_size':len(src),'size_same':len(data)==len(src),'shaders_checked':sh_checked,'preload_checked':pre_checked,'bad':bad}
    a.map_json.parent.mkdir(parents=True,exist_ok=True); a.map_json.write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
    print('patched materials',patched_mats,'shaders',patched_shaders,'preload',patched_pre,'resS paths',fixed,'size same',len(data)==len(src),'bytes',len(data),'resS',a.out_ress.stat().st_size)
    print('externals',out['externals']); print('materials',len(mats2),'meshes',len(meshes2),'textures',len(texs2),'bad',bad[:10])
    if bad: raise RuntimeError('verification failed')
    return 0
if __name__=='__main__': raise SystemExit(main())
