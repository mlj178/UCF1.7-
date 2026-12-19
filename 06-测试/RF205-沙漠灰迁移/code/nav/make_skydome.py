#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""把源包 6 张 EagleSky DTX 转出的 PNG 重投影为一张等距柱状全景图（赤道全景），
供真实的椭球天空罩网格使用；边界处双面混合，消除立方体六个矩形面的硬接缝。"""
import argparse, math, os
from PIL import Image
FACES=('FR','BK','RT','LF','UP','BOTTOM')
def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--tex-dir',required=True); ap.add_argument('--out',required=True); ap.add_argument('--width',type=int,default=1024); ap.add_argument('--height',type=int,default=512); ap.add_argument('--blend',type=float,default=0.16); args=ap.parse_args()
    imgs={}; W=H=512
    for f in FACES:
        im=Image.open(os.path.join(args.tex_dir,'EAGLESKY_'+f+'.png')).convert('RGB'); W,H=im.size; raw=im.tobytes(); imgs[f]=raw
    OW,OH=args.width,args.height; out=bytearray(OW*OH*3); BAND=args.blend
    def bil(face,u,v):
        # u,v in [0,1]; clamp; bilinear RGB
        u=max(0.0,min(W-1.001,u*(W-1))); v=max(0.0,min(H-1.001,v*(H-1)))
        x0=int(u); y0=int(v); x1=min(W-1,x0+1); y1=min(H-1,y0+1); fx=u-x0; fy=v-y0; raw=imgs[face]; i00=(y0*W+x0)*3; i10=(y0*W+x1)*3; i01=(y1*W+x0)*3; i11=(y1*W+x1)*3
        return tuple((raw[i00+c]*(1-fx)+raw[i10+c]*fx)*(1-fy)+(raw[i01+c]*(1-fx)+raw[i11+c]*fx)*fy for c in range(3))
    def face_sample(axis,sgn,x,y,z):
        if axis=='Z':
            az=abs(z); a=az
            if sgn>0: return bil('FR',(x/a+1)*.5,(1-y/a)*.5)
            return bil('BK',(-x/a+1)*.5,(1-y/a)*.5)
        if axis=='X':
            ax=abs(x); a=ax
            if sgn>0: return bil('RT',(z/a+1)*.5,(1-y/a)*.5)
            return bil('LF',(-z/a+1)*.5,(1-y/a)*.5)
        ay=abs(y); a=ay
        if sgn>0: return bil('UP',(x/a+1)*.5,(1-z/a)*.5)
        return bil('BOTTOM',(x/a+1)*.5,(1+z/a)*.5)
    for py in range(OH):
        phi=(0.5-(py+0.5)/OH)*math.pi; cph=math.cos(phi); sy=math.sin(phi)
        row=py*OW*3
        for px in range(OW):
            theta=((px+0.5)/OW*2.0-1.0)*math.pi; x=cph*math.sin(theta); z=cph*math.cos(theta); y=sy
            axes=sorted((('X',x),('Y',y),('Z',z)),key=lambda t:-abs(t[1]))
            (a1,v1),(a2,v2),_=axes; m1=abs(v1); m2=abs(v2)
            c1=face_sample(a1,1 if v1>=0 else -1,x,y,z)
            if m2>0 and m1>0 and (m1-m2)<BAND*m1:
                c2=face_sample(a2,1 if v2>=0 else -1,x,y,z); k=0.5+0.5*(m1-m2)/(BAND*m1)
                col=tuple(int(c1[i]*k+c2[i]*(1-k)) for i in range(3))
            else: col=tuple(int(v) for v in c1)
            i=row+px*3; out[i]=max(0,min(255,col[0])); out[i+1]=max(0,min(255,col[1])); out[i+2]=max(0,min(255,col[2]))
    os.makedirs(os.path.dirname(args.out),exist_ok=True); Image.frombytes('RGB',(OW,OH),bytes(out)).save(args.out); print('saved',args.out,OW,OH)
if __name__=='__main__': main()
