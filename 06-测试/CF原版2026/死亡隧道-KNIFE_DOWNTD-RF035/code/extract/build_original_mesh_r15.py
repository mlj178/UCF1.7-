#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R15: 从原 DAT 重新导出 RFM2 网格，保留原引擎逐顶点法线与 BGRA 顶点色。"""
import sys, json, struct, math, collections, hashlib
from pathlib import Path
HERE = Path(__file__).resolve().parent; ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE)); import dat_light
SCALE=0.01
def main():
    raw=(ROOT/"work/extracted/raw/KNIFE_DOWNTD.DAT").read_bytes(); full=dat_light.parse_full(raw); nodes=full["nodes"]
    meta=json.loads((ROOT/"work/geometry/map_meta.json").read_text(encoding="utf-8")); cx=meta["raw_center_x"]; cz=meta["raw_center_z"]; miny=meta["raw_bounds_normal15"]["min"][1]
    def tx(p): return ((p[0]-cx)*SCALE,(p[1]-miny)*SCALE,(p[2]-cz)*SCALE)
    groups=collections.OrderedDict()
    def grp(name,flags,texture):
        if name not in groups: groups[name]={"name":name,"flags":flags,"texture":texture,"verts":[],"vmap":{},"tris":[]}
        return groups[name]
    def add(name,flags,texture,node,start,tc):
        g=grp(name,flags,texture)
        for t in node["triangles"][start:start+tc]:
            ids=[]
            for vi in t["abc"]:
                k=(node["name"],vi)
                if k not in g["vmap"]:
                    v=node["vertices"][vi]; x,y,z,u,vv=v["xyzuv"]; p=tx((x,y,z)); tail=v["tail"]; nx,ny,nz=struct.unpack_from("<3f",tail,12); b,gg,r,a=tail[8:12]
                    g["vmap"][k]=len(g["verts"]); g["verts"].append((p[0],p[1],p[2],u,vv,nx,ny,nz,r,gg,b,a))
                ids.append(g["vmap"][k])
            g["tris"].append(tuple(ids))
    for ni,n in enumerate(nodes[:15]):
        start=0
        for s in n["sections"]:
            tc=s["triangle_count"]
            if s["texture0"]=="LightAnim_BASE": start+=tc; continue
            key=s["texture0"].replace("\\","/").lower().split("/")[-1].rsplit(".",1)[0]
            if key=="alpha": add("alpha_mask",8,"",n,start,tc)
            else: add(key,16 if key=="knife_downtd_13" else 0,"Textures/"+key+".png",n,start,tc)
            start+=tc
    wm=full["world_models"][0]["nodes"][0]; total=0
    for s in wm["sections"]:
        if s["texture0"]=="LightAnim_BASE": continue
        add("knife_downtd_21",32,"Textures/knife_downtd_21.png",wm,total,s["triangle_count"]); total+=s["triangle_count"]
    # R15b: preserve R12 visual calibration by splitting only _02 into inner pipe and outer walls.
    rebuilt=collections.OrderedDict()
    for name,g in groups.items():
        if name!="knife_downtd_02": rebuilt[name]=g; continue
        pipe=[]; outer=[]
        for ti,(a,b,c) in enumerate(g["tris"]):
            pts=[g["verts"][k] for k in (a,b,c)]; cy=sum(q[1] for q in pts)/3.0; rr=[math.hypot(q[0],q[2]) for q in pts]
            (pipe if all(6.35<r<7.45 for r in rr) and 35.0<cy<165.0 else outer).append(ti)
        assert (len(pipe),len(outer))==(124,440),(len(pipe),len(outer))
        for nm,sel in (("knife_downtd_02__pipe",pipe),("knife_downtd_02__outer",outer)):
            remap={}; nv=[]; nt=[]
            for ti in sel:
                tri=[]
                for vi in g["tris"][ti]:
                    if vi not in remap: remap[vi]=len(nv); nv.append(g["verts"][vi])
                    tri.append(remap[vi])
                nt.append(tuple(tri))
            rebuilt[nm]={"name":nm,"flags":g["flags"],"texture":g["texture"],"verts":nv,"vmap":{},"tris":nt}
    groups=rebuilt
    out=ROOT/"work/unity/input/rf035_mesh_r15.bin"; out.parent.mkdir(parents=True,exist_ok=True)
    stats=[]
    with out.open("wb") as f:
        f.write(b"RFM2"); f.write(struct.pack("<I",len(groups)))
        for g in groups.values():
            nb=g["name"].encode(); tb=g["texture"].encode(); f.write(struct.pack("<H",len(nb))+nb+struct.pack("<H",len(tb))+tb+struct.pack("<B",g["flags"])+struct.pack("<I",len(g["verts"])))
            badn=0
            for v in g["verts"]:
                f.write(struct.pack("<8f4B",*v)); nlen=math.sqrt(v[5]*v[5]+v[6]*v[6]+v[7]*v[7]); badn+=abs(nlen-1.0)>0.02
            f.write(struct.pack("<I",len(g["tris"])));
            for t in g["tris"]: f.write(struct.pack("<3I",*t))
            stats.append({"name":g["name"],"flags":g["flags"],"texture":g["texture"],"vertices":len(g["verts"]),"triangles":len(g["tris"]),"nonunit_normals":badn})
    visible=sum(s["triangles"] for s in stats if not s["flags"]&8); print("groups",len(stats),"visible",visible,"collision",sum(s["triangles"] for s in stats if not s["flags"]&32),"bytes",out.stat().st_size,"sha",hashlib.sha256(out.read_bytes()).hexdigest()[:16]); print([(s["name"],s["triangles"],s["nonunit_normals"]) for s in stats])
    rep={"format":"RFM2","source":"work/extracted/raw/KNIFE_DOWNTD.DAT","vertex_layout":"pos3 uv2 normal3 color RGBA8 (source vertex 68-byte layout, normals at tail+12, BGRA at tail+8)","groups":stats,"visible_triangles":visible,"sha256":hashlib.sha256(out.read_bytes()).hexdigest()}
    (ROOT/"work/geometry/r15_mesh_report.json").write_text(json.dumps(rep,ensure_ascii=False,indent=2),encoding="utf-8")
if __name__=="__main__": main()