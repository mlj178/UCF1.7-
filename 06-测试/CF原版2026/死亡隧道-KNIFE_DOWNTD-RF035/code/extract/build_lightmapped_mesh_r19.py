#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R19: decode original LightAnim pages, atlas them, export RFM3 with per-corner original lightmap UVs."""
import sys,json,struct,math,collections,hashlib
from pathlib import Path
import numpy as np
from PIL import Image
HERE=Path(__file__).resolve().parent; ROOT=HERE.parents[1]; sys.path.insert(0,str(HERE)); import dat_light
SCALE=.01
def dec(b):
    i=0; out=bytearray()
    while i<len(b):
        c=b[i]; i+=1; n=(c&127)+1 if c&128 else c+1
        if c&128: out+=b[i:i+3]*n; i+=3
        else: out+=b[i:i+3*n]; i+=3*n
    return bytes(out)
def main():
    full=dat_light.parse_full((ROOT/"work/extracted/raw/KNIFE_DOWNTD.DAT").read_bytes()); meta=json.loads((ROOT/"work/geometry/map_meta.json").read_text(encoding="utf-8")); cx=meta["raw_center_x"]; cz=meta["raw_center_z"]; miny=meta["raw_bounds_normal15"]["min"][1]
    def tx(p): return ((p[0]-cx)*SCALE,(p[1]-miny)*SCALE,(p[2]-cz)*SCALE)
    pages=[]
    for ni,n in enumerate(full["nodes"][:15]):
        cur=0
        for s in n["sections"]:
            tris=n["triangles"][cur:cur+s["triangle_count"]]; cur+=s["triangle_count"]
            if s["texture0"]!="LightAnim_BASE": continue
            raw=dec(s["lm_data"]); a=np.frombuffer(raw,np.uint8).reshape(s["lm_h"],s["lm_w"],3); pages.append({"node":ni,"sec":s["index"],"w":s["lm_w"],"h":s["lm_h"],"rgb":a,"tris":tris})
    # shelf pack, top-left reserved white alpha0 texel; pages raw rows are top-down
    order=sorted(range(len(pages)),key=lambda i:-pages[i]["h"]); AW=1024; x=1; y=1; rowh=0; pos={}
    for i in order:
        p=pages[i]
        if x+p["w"]+1>AW: x=1; y+=rowh+1; rowh=0
        pos[i]=(x,y); x+=p["w"]+1; rowh=max(rowh,p["h"])
    AH=1
    while AH<y+rowh+1: AH*=2
    atlas=np.zeros((AH,AW,4),np.uint8); atlas[0,0]=(255,255,255,0)
    for i,p in enumerate(pages):
        px,py=pos[i]; atlas[py:py+p["h"],px:px+p["w"],:3]=p["rgb"]; atlas[py:py+p["h"],px:px+p["w"],3]=255; p["px"]=px; p["py"]=py; p["idx"]=i
    outdir=ROOT/"work/original_light"; Image.fromarray(atlas,"RGBA").save(outdir/"rf035_lightanim_atlas.png"); Image.fromarray(atlas,"RGBA").save(ROOT/"code/unity/RF035Migration/unity/Assets/RF035Input/Textures/rf035_lightanim_atlas.png")
    def lmuv(p,u,v):
        # raw row r=(1-v)*h, atlas top-down py+r; Unity v from bottom after PNG import
        xb=p["px"]+min(max(u,0),1)*p["w"]; yb=AH-1-(p["py"]+min(max(v,0),1)*p["h"]); return (xb/AW,yb/AH)
    groups=collections.OrderedDict()
    def add(name,flags,texture,pos3,uv0,norm,col,lm):
        g=groups.setdefault(name,{"name":name,"flags":flags,"texture":texture,"verts":[],"tris":[]}); base=len(g["verts"]); g["verts"].append((*pos3,*uv0,*norm,*col,*lm)); return base
    for ni,n in enumerate(full["nodes"][:15]):
        lmidx=collections.defaultdict(list)
        for p in pages:
            if p["node"]!=ni: continue
            for t in p["tris"]:
                pp=[tuple(round(x,2) for x in n["vertices"][v]["xyzuv"][:3]) for v in t["abc"]]; uv=[tuple(n["vertices"][v]["xyzuv"][3:5]) for v in t["abc"]]; lmidx[frozenset(pp)].append((pp,uv,p))
        cur=0
        for s in n["sections"]:
            tris=n["triangles"][cur:cur+s["triangle_count"]]; cur+=s["triangle_count"]
            if s["texture0"]=="LightAnim_BASE": continue
            key=s["texture0"].replace("\\","/").lower().split("/")[-1].rsplit(".",1)[0]
            if key=="alpha": name="alpha_mask"; flags=8; tex=""
            else: name=key; flags=16 if key=="knife_downtd_13" else 0; tex="Textures/"+key+".png"
            for t in tris:
                pp=[tuple(round(x,2) for x in n["vertices"][v]["xyzuv"][:3]) for v in t["abc"]]
                lm=None
                if s["shader"]==4:
                    cand=lmidx.get(frozenset(pp));
                    if not cand: raise RuntimeError("no LM for "+name+" "+str(pp))
                    lm=cand[0]
                ids=[]
                for ci,v in enumerate(t["abc"]):
                    q=n["vertices"][v]; x,y,z,u,vv=q["xyzuv"]; tail=q["tail"]; nx,ny,nz=struct.unpack_from("<3f",tail,12); b,gg,r,a=tail[8:12]
                    if lm is not None:
                        target=pp[ci]; luv=None
                        for j in range(3):
                            if lm[0][j]==target: luv=lmuv(lm[2],lm[1][j][0],lm[1][j][1]); break
                        if luv is None: raise RuntimeError("LM corner missing")
                    else: luv=(0.5/AW,1.0-0.5/AH)
                    if name=="alpha_mask": ids.append(add(name,flags,tex,tx((x,y,z)),(0.0,0.0),(0.0,1.0,0.0),(0,0,0,0),(0.5/AW,1.0-0.5/AH)))
                    else: ids.append(add(name,flags,tex,tx((x,y,z)),(u,vv),(nx,ny,nz),(r,gg,b,a),luv))
                groups[name]["tris"].append(tuple(ids))
    # split _02 into inner pipe / outer like R12
    rebuilt=collections.OrderedDict()
    for name,g in groups.items():
        if name!="knife_downtd_02": rebuilt[name]=g; continue
        pipe=[]; outer=[]
        for ti,(a,b,c) in enumerate(g["tris"]):
            pts=[g["verts"][k] for k in (a,b,c)]; cy=sum(q[1] for q in pts)/3; rr=[math.hypot(q[0],q[2]) for q in pts]; (pipe if all(6.35<r<7.45 for r in rr) and 35<cy<165 else outer).append(ti)
        for nm,sel in (("knife_downtd_02__pipe",pipe),("knife_downtd_02__outer",outer)):
            remap={}; vs=[]; ts=[]
            for ti in sel:
                tri=[]
                for vi in g["tris"][ti]:
                    if vi not in remap: remap[vi]=len(vs); vs.append(g["verts"][vi])
                    tri.append(remap[vi])
                ts.append(tuple(tri))
            rebuilt[nm]={"name":nm,"flags":g["flags"],"texture":g["texture"],"verts":vs,"tris":ts}
    groups=rebuilt
    # append WorldModel0 _21 from its own original vertex colors, no LM
    wm=full["world_models"][0]["nodes"][0]; g={"name":"knife_downtd_21","flags":32,"texture":"Textures/knife_downtd_21.png","verts":[],"tris":[]}
    for t in wm["triangles"]:
        ids=[]
        for v in t["abc"]:
            q=wm["vertices"][v]; x,y,z,u,vv=q["xyzuv"]; tail=q["tail"]; nx,ny,nz=struct.unpack_from("<3f",tail,12); b,gg,r,a=tail[8:12]; ids.append(len(g["verts"])); g["verts"].append((*tx((x,y,z)),u,vv,nx,ny,nz,r,gg,b,a,0.5/AW,1-0.5/AH))
        g["tris"].append(tuple(ids))
    groups["knife_downtd_21"]=g
    out=ROOT/"work/unity/input/rf035_mesh_r19.bin"
    with out.open("wb") as f:
        f.write(b"RFM3"+struct.pack("<I",len(groups)))
        for g in groups.values():
            nb=g["name"].encode(); tb=g["texture"].encode(); f.write(struct.pack("<H",len(nb))+nb+struct.pack("<H",len(tb))+tb+bytes([g["flags"]])+struct.pack("<I",len(g["verts"])))
            for v in g["verts"]: f.write(struct.pack("<8f4B2f",*v[:8],*v[8:12],v[12],v[13]))
            f.write(struct.pack("<I",len(g["tris"])))
            for t in g["tris"]: f.write(struct.pack("<3I",*t))
    print("atlas",AW,AH,"groups",len(groups),"verts",sum(len(g["verts"]) for g in groups.values()),"tris",sum(len(g["tris"]) for g in groups.values()),"bytes",out.stat().st_size)
if __name__=="__main__": main()