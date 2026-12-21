#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""R12: split only knife_downtd_02 into the inner pipe wall (radius~6.91m, y42..152) and the outer walls.
All original vertices/UVs/triangles preserved exactly once. No other material changed.
Output: work/unity/input/rf035_mesh.bin; source archive backup remains rf035_mesh_unpartitioned.bin.
"""
import math,struct
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]; IN=ROOT/'work/unity/input/rf035_mesh_unpartitioned.bin'; OUT=ROOT/'work/unity/input/rf035_mesh.bin'
def read(path):
    b=path.read_bytes(); assert b[:4]==b'RFM1'; p=4; n=struct.unpack_from('<I',b,p)[0]; p+=4; out=[]
    for _ in range(n):
        l=struct.unpack_from('<H',b,p)[0]; p+=2; name=b[p:p+l].decode(); p+=l; l=struct.unpack_from('<H',b,p)[0]; p+=2; tex=b[p:p+l].decode(); p+=l; fl=b[p]; p+=1; vc=struct.unpack_from('<I',b,p)[0]; p+=4; vs=[struct.unpack_from('<5f',b,p+i*20) for i in range(vc)]; p+=vc*20; tc=struct.unpack_from('<I',b,p)[0]; p+=4; ts=[struct.unpack_from('<3I',b,p+i*12) for i in range(tc)]; p+=tc*12; out.append((name,tex,fl,vs,ts))
    assert p==len(b); return out
def write(groups,path):
    with path.open('wb') as f:
        f.write(b'RFM1'); f.write(struct.pack('<I',len(groups)))
        for name,tex,fl,vs,ts in groups:
            a=name.encode(); t=tex.encode(); f.write(struct.pack('<H',len(a))+a+struct.pack('<H',len(t))+t+bytes([fl])); f.write(struct.pack('<I',len(vs)))
            for v in vs: f.write(struct.pack('<5f',*v))
            f.write(struct.pack('<I',len(ts)))
            for tr in ts: f.write(struct.pack('<3I',*tr))
def subset(tex,fl,vs,ts,sel):
    remap={}; nv=[]; nt=[]
    for ti in sel:
        tri=[]
        for vi in ts[ti]:
            if vi not in remap: remap[vi]=len(nv); nv.append(vs[vi])
            tri.append(remap[vi])
        nt.append(tuple(tri))
    return nv,nt
def main():
    groups=read(IN); out=[]; report=[]
    for name,tex,fl,vs,ts in groups:
        if name!='knife_downtd_02': out.append((name,tex,fl,vs,ts)); report.append((name,len(ts))); continue
        pipe=[]; outer=[]
        for i,(a,b,c) in enumerate(ts):
            pts=[vs[k] for k in (a,b,c)]; cy=sum(q[1] for q in pts)/3; rr=[math.hypot(q[0],q[2]) for q in pts];
            inner=(all(6.35<r<7.45 for r in rr) and 35.0<cy<165.0)
            (pipe if inner else outer).append(i)
        assert len(pipe)==124 and len(outer)==440,(len(pipe),len(outer))
        nv,nt=subset(tex,fl,vs,ts,pipe); out.append(('knife_downtd_02__pipe',tex,fl,nv,nt)); report.append(('knife_downtd_02__pipe',len(nt)))
        nv,nt=subset(tex,fl,vs,ts,outer); out.append(('knife_downtd_02__outer',tex,fl,nv,nt)); report.append(('knife_downtd_02__outer',len(nt)))
    write(out,OUT); print('groups in',len(groups),'out',len(out),'visible',sum(1 for g in out if not g[2]&8)); print(report)
if __name__=='__main__': main()
