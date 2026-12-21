#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Build RF035 512x512 top-down radar texture from the exported real geometry."""
import math, struct, sys
from pathlib import Path
from PIL import Image, ImageDraw
ROOT = Path(__file__).resolve().parents[2]
mesh = ROOT/'work/unity/input/rf035_mesh.bin'
out = ROOT/'work/minimap/RF035_MINIMAP.png'
SIZE=512; PX_PER_M=8.5
raw=mesh.read_bytes(); p=0
assert raw[:4]==b'RFM1'; p=4; n=struct.unpack_from('<I',raw,p)[0]; p+=4
polys=[]; ymin=1e9; ymax=-1e9
for _ in range(n):
    ln=struct.unpack_from('<H',raw,p)[0]; p+=2; name=raw[p:p+ln].decode(); p+=ln
    lt=struct.unpack_from('<H',raw,p)[0]; p+=2; tex=raw[p:p+lt].decode(); p+=lt
    flags=raw[p]; p+=1
    vc=struct.unpack_from('<I',raw,p)[0]; p+=4
    verts=[]
    for i in range(vc):
        x,y,z,u,v=struct.unpack_from('<5f',raw,p); p+=20; verts.append((x,y,z))
    tc=struct.unpack_from('<I',raw,p)[0]; p+=4
    tris=[]
    for i in range(tc):
        a,b,c=struct.unpack_from('<3I',raw,p); p+=12
        if flags & (8|32): continue
        va,vb,vc2=verts[a],verts[b],verts[c]
        cy=(va[1]+vb[1]+vc2[1])/3.0
        polys.append((cy,name,[(v[0],v[2]) for v in (va,vb,vc2)]))
        ymin=min(ymin,cy); ymax=max(ymax,cy)
# painter: low first, high last
polys.sort(key=lambda x:x[0])
bg=(20,29,45,255); img=Image.new('RGBA',(SIZE,SIZE),bg)
# faint grid every 10 m
ov=Image.new('RGBA',(SIZE,SIZE),(0,0,0,0)); dr=ImageDraw.Draw(ov)
for m in range(-40,41,10):
    q=SIZE/2+m*PX_PER_M
    if 0<=q<SIZE: dr.line([(q,0),(q,SIZE)],fill=(80,110,150,35),width=1); dr.line([(0,q),(SIZE,q)],fill=(80,110,150,35),width=1)
img=Image.alpha_composite(img,ov)
dr=ImageDraw.Draw(img,'RGBA')
for cy,name,pts in polys:
    t=(cy-ymin)/max(1e-6,ymax-ymin)
    # low deep blue -> high pale steel; subtle material tint
    h=sum(ord(ch) for ch in name)
    r=int(42+100*t+(h%7)); g=int(70+110*t+(h%5)); b=int(108+100*t+(h%3))
    dr.polygon([(SIZE/2+x*PX_PER_M,SIZE/2+z*PX_PER_M) for x,z in pts],fill=(min(255,r),min(255,g),min(255,b),255))
# border
dr.rectangle((0,0,SIZE-1,SIZE-1),outline=(140,176,214,255),width=2)
img.convert('RGB').save(out)
(ROOT/'work/minimap/report.txt').write_text('RF035_MINIMAP 512x512, origin=(0,0,0) Unity world, %.2f px/m, bounds X/Z +-%.2f m, y range %.2f..%.2f, polys=%d\n'%(PX_PER_M,SIZE/2/PX_PER_M,ymin,ymax,len(polys)),encoding='utf-8')
print('written',out,'polys',len(polys),'y',ymin,ymax)
