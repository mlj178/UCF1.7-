#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Partition RF035 materials into compact axis-aligned spatial chunks (URP limits local lights per renderer).
Deterministic area-weighted median KD split on triangle centroids. Geometry/UV/materials unchanged.
66 visible chunks + water + dome = 68 enabled of 69 template renderer slots.
"""
import math, struct
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]; IN=ROOT/'work/unity/input/rf035_mesh_unpartitioned.bin'; OUT=ROOT/'work/unity/input/rf035_mesh.bin'
K={'knife_downtd_02':10,'knife_downtd_15':8,'knife_downtd_18':7,'knife_downtd_06':7,'knife_downtd_17':7,'knife_downtd_13':4,'knife_downtd_14':2,'knife_downtd_20':2,'lamp':8}
def readgroups(path):
    b=path.read_bytes(); assert b[:4]==b'RFM1'; p=4; n=struct.unpack_from('<I',b,p)[0]; p+=4; out=[]
    for _ in range(n):
        l=struct.unpack_from('<H',b,p)[0]; p+=2; name=b[p:p+l].decode(); p+=l; l=struct.unpack_from('<H',b,p)[0]; p+=2; tex=b[p:p+l].decode(); p+=l; fl=b[p]; p+=1; vc=struct.unpack_from('<I',b,p)[0]; p+=4; vs=[struct.unpack_from('<5f',b,p+i*20) for i in range(vc)]; p+=vc*20; tc=struct.unpack_from('<I',b,p)[0]; p+=4; ts=[struct.unpack_from('<3I',b,p+i*12) for i in range(tc)]; p+=tc*12; out.append((name,tex,fl,vs,ts))
    assert p==len(b); return out
def writegroups(groups,path):
    with path.open('wb') as f:
        f.write(b'RFM1'); f.write(struct.pack('<I',len(groups)))
        for name,tex,fl,vs,ts in groups:
            a=name.encode(); t=tex.encode(); f.write(struct.pack('<H',len(a))+a+struct.pack('<H',len(t))+t+bytes([fl])); f.write(struct.pack('<I',len(vs)))
            for v in vs: f.write(struct.pack('<5f',*v))
            f.write(struct.pack('<I',len(ts)))
            for tr in ts: f.write(struct.pack('<3I',*tr))
def tri_info(vs,ts):
    cs=[]; ws=[]
    for a,b,c in ts:
        x1,y1,z1=vs[a][:3]; x2,y2,z2=vs[b][:3]; x3,y3,z3=vs[c][:3]
        ux,uy,uz=x2-x1,y2-y1,z2-z1; vx,vy,vz=x3-x1,y3-y1,z3-z1; cx,cy,cz=uy*vz-uz*vy,uz*vx-ux*vz,ux*vy-uy*vx
        area=.5*math.sqrt(cx*cx+cy*cy+cz*cz); cs.append(((x1+x2+x3)/3,(y1+y2+y3)/3,(z1+z2+z3)/3)); ws.append(1.0)  # unweighted triangle-centroid median: area weighting let huge strips distort spatial balance
    return cs,ws
def kd_split(ids,cs,ws,k,depth=0):
    if k<=1 or len(ids)<=1: return [ids] if ids else []
    tot=sum(ws[i] for i in ids); mean=[sum(cs[i][d]*ws[i] for i in ids)/tot for d in range(3)]
    var=[sum(ws[i]*(cs[i][d]-mean[d])**2 for i in ids)/tot for d in range(3)]; axis=max(range(3),key=lambda d:var[d])
    order=sorted(ids,key=lambda i:(cs[i][axis],cs[i][(axis+1)%3],cs[i][(axis+2)%3],i))
    acc=0; cut=1
    for j,i in enumerate(order):
        acc+=ws[i]
        if acc>=tot*0.5: cut=j+1; break
    cut=max(1,min(len(order)-1,cut)); left=order[:cut]; right=order[cut:]; wl=sum(ws[i] for i in left); wr=tot-wl
    kl=max(1,min(k-1,int(round(k*wl/tot)))); kr=k-kl
    if kr<1: kr=1; kl=k-1
    return kd_split(left,cs,ws,kl,depth+1)+kd_split(right,cs,ws,kr,depth+1)
def main():
    groups=readgroups(IN); out=[]; report=[]
    for name,tex,fl,vs,ts in groups:
        k=K.get(name,1) if not (fl&8) else 1
        if k<=1 or len(ts)<k*4: out.append((name,tex,fl,vs,ts)); report.append((name,len(ts))); continue
        cs,ws=tri_info(vs,ts); leaves=kd_split(list(range(len(ts))),cs,ws,k)
        for c,sel in enumerate(leaves):
            remap={}; nv=[]; nt=[]
            for i in sel:
                tri=[]
                for vi in ts[i]:
                    if vi not in remap: remap[vi]=len(nv); nv.append(vs[vi])
                    tri.append(remap[vi])
                nt.append(tuple(tri))
            out.append((name+'__c%d'%c,tex,fl,nv,nt)); report.append((name+'__c%d'%c,len(nt)))
    writegroups(out,OUT); print('input groups',len(groups),'output groups',len(out),'visible chunk meshes',sum(1 for g in out if not g[2]&8))
    per={}
    for nm,nt in report:
        key=nm.split('__')[0]; per.setdefault(key,[0,0]); per[key][0]+=1; per[key][1]+=nt
    for k,v in sorted(per.items()): print('  %-20s chunks=%2d tris=%d'%(k,v[0],v[1]))
if __name__=='__main__': main()
