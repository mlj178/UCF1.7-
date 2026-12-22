#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R15: 不重跑 Unity，直接把原 DAT 的逐顶点法线写回已构建的 RF035 Mesh 资产。"""
import sys, struct, json, hashlib, shutil
from pathlib import Path
import UnityPy
HERE=Path(__file__).resolve().parent; ROOT=HERE.parents[1]
def read_rfm2(path):
    raw=path.read_bytes(); assert raw[:4]==b"RFM2"; p=4; n=struct.unpack_from("<I",raw,p)[0]; p+=4; out={}
    for _ in range(n):
        ln=struct.unpack_from("<H",raw,p)[0]; p+=2; name=raw[p:p+ln].decode(); p+=ln
        lt=struct.unpack_from("<H",raw,p)[0]; p+=2+lt; flags=raw[p]; p+=1; vc=struct.unpack_from("<I",raw,p)[0]; p+=4; ns=[]
        for i in range(vc):
            vals=struct.unpack_from("<8f4B",raw,p); p+=36; ns.append((vals[0:3],vals[5:8]))
        tc=struct.unpack_from("<I",raw,p)[0]; p+=4+tc*12; out[name]=ns
    assert p==len(raw); return out
def lookup(pos,src):
    best=None; bd=1e9
    for sp,n in src:
        d=sum((pos[j]-sp[j])**2 for j in range(3))
        if d<bd: bd=d; best=n
    if bd>0.02**2: raise RuntimeError("nearest original vertex too far: %r d2=%g"%(pos,bd))
    return best

def main():
    meshbin=ROOT/"work/unity/input/rf035_mesh_r15.bin"; ns=read_rfm2(meshbin)
    ap=ROOT/"output/game/UnityCrossFire_Data/sharedassets13.assets"; backup=ROOT/"backup/R14_before_R15/sharedassets13.assets"
    if not backup.exists(): backup.parent.mkdir(parents=True,exist_ok=True); shutil.copyfile(ap,backup)
    data=bytearray(ap.read_bytes()); env=UnityPy.load(str(ap)); sf=next(v for v in env.files.values() if hasattr(v,"objects")); patched=[]; bad=[]
    for pid,o in sf.objects.items():
        if o.type.name!="Mesh": continue
        t=o.read_typetree(); nm=t.get("m_Name","")
        if not nm.startswith("MESH_knife_downtd_"): continue
        key=nm[5:]; group="knife_downtd_02" if key.startswith("knife_downtd_02__") else key; src=ns[group]; vd=t["m_VertexData"]; vc=vd["m_VertexCount"]; rawdata=vd["m_DataSize"]
        ch=vd["m_Channels"][1]; posch=vd["m_Channels"][0]; stride=len(rawdata)//vc
        if ch["format"]!=0 or ch["dimension"]!=3 or len(rawdata)!=vc*stride or ch["offset"]+12>stride: bad.append((nm,"layout",ch,stride)); continue
        buf=bytearray(rawdata); maxerr=0.0
        for i in range(vc):
            pos=struct.unpack_from("<3f",buf,i*stride+posch["offset"])
            n=lookup(pos,src); off=i*stride+ch["offset"]; old=struct.unpack_from("<3f",buf,off); struct.pack_into("<3f",buf,off,*n); maxerr=max(maxerr,max(abs(old[j]-n[j]) for j in range(3)))
        before=o.get_raw_data(); idx=before.find(rawdata)
        if idx<0 or before.find(rawdata,idx+1)>=0: bad.append((nm,"vertex blob not unique",idx)); continue
        after=before[:idx]+bytes(buf)+before[idx+len(rawdata):]
        if len(after)!=len(before): bad.append((nm,"size",len(before),len(after))); continue
        data[o.byte_start:o.byte_start+len(after)]=after; patched.append({"mesh":nm,"vertices":vc,"stride":stride,"max_normal_delta":round(maxerr,6)})
    if bad or len(patched)!=21: raise RuntimeError("patch failed bad=%r patched=%d"%(bad,len(patched)))
    tmp=ROOT/"work/unity/input/sharedassets13_r15_trial.assets"; tmp.write_bytes(bytes(data))
    env2=UnityPy.load(str(tmp)); sf2=next(v for v in env2.files.values() if hasattr(v,"objects")); checked=0
    for pid,o in sf2.objects.items():
        if o.type.name!="Mesh": continue
        t=o.read_typetree(); nm=t.get("m_Name","")
        if not nm.startswith("MESH_knife_downtd_"): continue
        key=nm[5:]; group="knife_downtd_02" if key.startswith("knife_downtd_02__") else key; src=ns[group]; vd=t["m_VertexData"]; rawdata=vd["m_DataSize"]; vc=vd["m_VertexCount"]; stride=len(rawdata)//vc; off=vd["m_Channels"][1]["offset"]
        for i in range(vc):
            pos=struct.unpack_from("<3f",rawdata,i*stride); n=lookup(pos,src); got=struct.unpack_from("<3f",rawdata,i*stride+off)
            if max(abs(got[j]-n[j]) for j in range(3))>1e-5: raise RuntimeError("readback mismatch "+nm+" vertex "+str(i))
        checked+=vc
    expected_vertices=sum(x["vertices"] for x in patched)
    if checked!=expected_vertices: raise RuntimeError("readback vertices "+str(checked)+" expected "+str(expected_vertices))
    ap.write_bytes(bytes(data)); sha=hashlib.sha256(data).hexdigest(); rep={"method":"in-place Mesh m_DataSize normals channel overwrite (no Unity rebuild)","meshes":patched,"readback_vertices":checked,"bytes":len(data),"sha256":sha}
    (ROOT/"work/geometry/r15_normals_patch_report.json").write_text(json.dumps(rep,ensure_ascii=False,indent=2),encoding="utf-8"); print("patched",len(patched),"readback",checked,"bytes",len(data),"sha256",sha[:16])
if __name__=="__main__": main()