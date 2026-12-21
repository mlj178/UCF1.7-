#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Reproject corrected original NClear cube faces into one 1024x512 equirect RGB panorama.
Ray directions derived from source DAT inward normals:
  +X -> nclearsky03, -X -> nclearsky01, +Z -> nclearsky04, -Z -> nclearsky02, +Y -> nclear_up.
Source sixth face is empty; steep down rays sample the side faces' existing water colour.
"""
import math
from pathlib import Path
from PIL import Image
ROOT=Path(__file__).resolve().parents[2]
SRC=ROOT/'work/textures/png/Final'
OUT=ROOT/'work/sky/RF035_SKYDOME.png'
OUT.parent.mkdir(parents=True,exist_ok=True)
OW,OH=1024,512
# keys follow RF205 make_skydome conventions: FR=+Z BK=-Z RT=+X LF=-X UP=+Y
face_files={'FR':'nclearsky04.png','BK':'nclearsky02.png','RT':'nclearsky03.png','LF':'nclearsky01.png','UP':'nclear_up.png'}
imgs={}; W=H=512
for k,fn in face_files.items():
    im=Image.open(SRC/fn).convert('RGB'); W,H=im.size; imgs[k]=im.tobytes()
water=imgs['FR']; WATER_COL=tuple(sum(water[((H-8)*W+x)*3+c] for x in range(W))//W for c in range(3))
def bil(face,u,v):
    u=max(0.0,min(W-1.001,u*(W-1))); v=max(0.0,min(H-1.001,v*(H-1)))
    x0=int(u); y0=int(v); x1=min(W-1,x0+1); y1=min(H-1,y0+1); fx=u-x0; fy=v-y0; raw=imgs[face]
    i00=(y0*W+x0)*3; i10=(y0*W+x1)*3; i01=(y1*W+x0)*3; i11=(y1*W+x1)*3
    return tuple((raw[i00+c]*(1-fx)+raw[i10+c]*fx)*(1-fy)+(raw[i01+c]*(1-fx)+raw[i11+c]*fx)*fy for c in range(3))
def sample(axis,sgn,x,y,z):
    if axis=='Z':
        a=abs(z)
        if sgn>0: return bil('FR',(x/a+1)*.5,(1-y/a)*.5)
        return bil('BK',(-x/a+1)*.5,(1-y/a)*.5)
    if axis=='X':
        a=abs(x)
        if sgn>0: return bil('RT',(z/a+1)*.5,(1-y/a)*.5)
        return bil('LF',(-z/a+1)*.5,(1-y/a)*.5)
    a=abs(y)
    if sgn>0: return bil('UP',(x/a+1)*.5,(1-z/a)*.5)
    # source bottom face is empty: use water tone from sides as harmless nadir fill
    k=0.92+0.08*max(0.0,min(1.0,(z/a+1)*.5))
    return (WATER_COL[0]*k,WATER_COL[1]*k,WATER_COL[2]*k)
out=bytearray(OW*OH*3); BAND=0.12
for py in range(OH):
    phi=(0.5-(py+0.5)/OH)*math.pi; cph=math.cos(phi); sy=math.sin(phi); row=py*OW*3
    for px in range(OW):
        theta=((px+0.5)/OW*2.0-1.0)*math.pi; x=cph*math.sin(theta); z=cph*math.cos(theta); y=sy
        axes=sorted((('X',x),('Y',y),('Z',z)),key=lambda t:-abs(t[1])); (a1,v1),(a2,v2),_=axes
        m1=abs(v1); m2=abs(v2)
        c1=sample(a1,1 if v1>=0 else -1,x,y,z)
        if m2>0 and m1>0 and (m1-m2)<BAND*m1:
            c2=sample(a2,1 if v2>=0 else -1,x,y,z); k=0.5+0.5*(m1-m2)/(BAND*m1); col=tuple(int(c1[i]*k+c2[i]*(1-k)) for i in range(3))
        else: col=tuple(int(v) for v in c1)
        i=row+px*3; out[i]=max(0,min(255,col[0])); out[i+1]=max(0,min(255,col[1])); out[i+2]=max(0,min(255,col[2]))
Image.frombytes('RGB',(OW,OH),bytes(out)).save(OUT)
print('saved',OUT,OW,OH,'water nadir',WATER_COL)
