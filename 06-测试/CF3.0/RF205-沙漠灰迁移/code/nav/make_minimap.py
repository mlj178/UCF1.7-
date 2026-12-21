#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""生成沙漠灰205 的 UCF 512x512 俯视小地图（蓝灰工程图风格，叠真实贴图细节）。
世界->像素：px = 256 + x * PIXEL_PER_METER, py = 256 + z * PIXEL_PER_METER；
MapManager.radarOriginPos=(0,0,0)，pixelPerDistance=PIXEL_PER_METER。"""
import argparse, math, os, struct
from array import array
from PIL import Image, ImageDraw
PIXEL_PER_METER=2.30
SS=2
BG=(82,99,100); GRID=(61,78,79); GRID2=(91,110,110)

def load_mesh(path):
    b=open(path,'rb').read(); off=4
    if b[:4]!=b'RFM1': raise RuntimeError('RFM1 missing')
    n=struct.unpack_from('<I',b,off)[0]; off+=4; out=[]
    for gi in range(n):
        ln=struct.unpack_from('<H',b,off)[0]; off+=2; name=b[off:off+ln].decode(); off+=ln
        lt=struct.unpack_from('<H',b,off)[0]; off+=2; tex=b[off:off+lt].decode(); off+=lt
        flags=struct.unpack_from('<B',b,off)[0]; off+=1
        nv=struct.unpack_from('<I',b,off)[0]; off+=4
        vals=struct.unpack_from('<%df'%(nv*5),b,off); off+=nv*20
        nt=struct.unpack_from('<I',b,off)[0]; off+=4
        idx=struct.unpack_from('<%dI'%(nt*3),b,off); off+=nt*12
        verts=[(vals[i*5],vals[i*5+1],vals[i*5+2],vals[i*5+3],vals[i*5+4]) for i in range(nv)]
        out.append({'name':name,'tex':tex,'flags':flags,'v':verts,'t':idx,'nt':nt})
    return out

def make_bg(size):
    im=Image.new('RGB',(size,size),BG); d=ImageDraw.Draw(im)
    # 仿 UCF 原生小地图：细斜格网(周期6px) + 每隔30px一条稍亮线
    for k in range(-size,size*2,6):
        d.line([(k,0),(k+size,size)],fill=GRID,width=1)
        d.line([(k,size),(k+size,0)],fill=GRID,width=1)
    for k in range(-size,size*2,30):
        d.line([(k,0),(k+size,size)],fill=GRID2,width=1)
        d.line([(k,size),(k+size,0)],fill=GRID2,width=1)
    return im

def main():
    ap=argparse.ArgumentParser(); ap.add_argument('--root',default=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..'))); ap.add_argument('--out',required=True); args=ap.parse_args()
    root=args.root; mesh=os.path.join(root,'work','unity','input','rf205_mesh.bin'); groups=load_mesh(mesh)
    # 贴图索引
    texs={}
    for sub in ('DUST','RECOVERED_MAP2'):
        d=os.path.join(root,'work','textures','png',sub)
        if os.path.isdir(d):
            for fn in os.listdir(d):
                if fn.lower().endswith('.png'): texs[os.path.splitext(fn)[0].lower()]=os.path.join(d,fn)
    OUT=512*SS; CX=CY=(OUT-1)/2.0; SCALE=PIXEL_PER_METER*SS
    z=array('f',[-1e9])*(OUT*OUT); cov=bytearray(OUT*OUT); img=array('I',[0])*(OUT*OUT)
    tris=0; sampled=0
    for g in groups:
        if g['flags'] & 1 or g['flags'] & 8: continue   # skip sky / collision-only / ALPHA
        # texture
        key=g['tex'].replace('\\','/').split('/')[-1].rsplit('.',1)[0].lower()
        tp=texs.get(key)
        tx=None; tw=th=0; lum=None
        if tp:
            im=Image.open(tp).convert('RGB'); tw,th=im.size; raw=im.tobytes()
            # 亮度表（按原像素）
            lum=bytearray(tw*th)
            for i in range(tw*th):
                r=raw[i*3]; gg=raw[i*3+1]; bb=raw[i*3+2]
                lum[i]=min(255,int(0.299*r+0.587*gg+0.114*bb))
        V=g['v']; T=g['t']
        for k in range(g['nt']):
            a=V[T[k*3]]; b=V[T[k*3+1]]; c=V[T[k*3+2]]
            ax=CX+a[0]*SCALE; ay=CY+a[2]*SCALE; bx=CX+b[0]*SCALE; by=CY+b[2]*SCALE; cx=CX+c[0]*SCALE; cy=CY+c[2]*SCALE
            den=(by-cy)*(ax-cx)+(cx-bx)*(ay-cy)
            if abs(den)<1e-4: continue
            # screen y (image downward) 对应 world z；重心与 projection 一致
            xmin=max(0,int(math.floor(min(ax,bx,cx)))); xmax=min(OUT-1,int(math.ceil(max(ax,bx,cx))))
            ymin=max(0,int(math.floor(min(ay,by,cy)))); ymax=min(OUT-1,int(math.ceil(max(ay,by,cy))))
            if xmin>xmax or ymin>ymax: continue
            tris+=1; inv=1.0/den
            ua,va=a[3],a[4]; ub,vb=b[3],b[4]; uc,vc=c[3],c[4]
            for py in range(ymin,ymax+1):
                yc=py+0.5; row=py*OUT
                for px in range(xmin,xmax+1):
                    xc=px+0.5
                    w0=((by-cy)*(xc-cx)+(cx-bx)*(yc-cy))*inv
                    if w0 < -0.001: continue
                    w1=((cy-ay)*(xc-cx)+(ax-cx)*(yc-cy))*inv
                    if w1 < -0.001: continue
                    w2=1.0-w0-w1
                    if w2 < -0.001: continue
                    yy=w0*a[1]+w1*b[1]+w2*c[1]
                    idx=row+px; sampled+=1
                    if yy>z[idx]:
                        z[idx]=yy; cov[idx]=1
                        if lum is not None:
                            uu=(w0*ua+w1*ub+w2*uc)%1.0; vv=(w0*va+w1*vb+w2*vc)%1.0
                            l=lum[int((1.0-vv)*(th-1))*tw+int(uu*(tw-1))]
                        else: l=150
                        # 亮度映射到浅蓝灰工程图色；高处略亮
                        gray=108.0+0.44*l+max(0.0,min(14.0,(yy-6.0)/28.0*10.0))
                        rr=int(max(0,min(255,gray*0.93))); gg=int(max(0,min(255,gray*0.995))); bb=int(max(0,min(255,gray*0.97)))
                        img[idx]=(rr<<16)|(gg<<8)|bb
    print('proj tris',tris,'samples',sampled,'covered hi',sum(cov),'of',OUT*OUT)
    # 下采样 RGBA + depth
    surf=Image.new('RGBA',(OUT//SS,OUT//SS),(0,0,0,0)); sp=surf.load()
    size=OUT//SS; depth=[-1e9]*(size*size); cover=[0.0]*(size*size)
    for py in range(size):
        for px in range(size):
            rs=gs=bs=cnt=0; ds=[]
            for dy in range(SS):
                for dx in range(SS):
                    idx=(py*SS+dy)*OUT+(px*SS+dx)
                    if cov[idx]:
                        rc=(img[idx]>>16)&255; gc=(img[idx]>>8)&255; bc=img[idx]&255; rs+=rc; gs+=gc; bs+=bc; cnt+=1; ds.append(z[idx])
            if cnt:
                k=py*size+px; cover[k]=cnt/(SS*SS); depth[k]=max(ds)
                sp[px,py]=(rs//cnt,gs//cnt,bs//cnt,int(255*cnt/(SS*SS)))
    bg=make_bg(size).convert('RGBA'); bg.alpha_composite(surf); arr=bytearray(bg.convert('RGB').tobytes())
    # 轮廓与高程断层描边
    def get(x,y):
        if x<0 or y<0 or x>=size or y>=size: return 0.0,-1e9
        k=y*size+x; return cover[k],depth[k]
    for y in range(size):
        for x in range(size):
            k=y*size+x
            if cover[k]<=0.15: continue
            edge=False; dcov=0.0
            for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)):
                nc,nd=get(x+dx,y+dy)
                if nc<0.45: edge=True
                elif abs(depth[k]-nd)>1.05: dcov=max(dcov,min(1.0,abs(depth[k]-nd)/3.0))
            if edge or dcov>0:
                o=k*3; strength=0.78 if edge else 0.45*dcov
                for c in range(3):
                    arr[o+c]=int(arr[o+c]*(1-strength)+ (42,57,57)[c]*strength)
    out=Image.frombytes('RGB',(size,size),bytes(arr));
    # 屏幕坐标系：上方 = 世界 +Z（与 UCF HUD_Radar 的 anchoredPosition 方向一致）；
    # 前面按图片 y 向下=+Z 栅格化，这里上下翻转，成品 PNG 顶行对应世界 +Z。
    out=out.transpose(Image.FLIP_TOP_BOTTOM); os.makedirs(os.path.dirname(args.out),exist_ok=True); out.save(args.out)
    print('saved',args.out,out.size)
if __name__=='__main__': main()
