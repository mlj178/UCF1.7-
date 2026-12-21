#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""从 RF205 迁移后的真实碰撞网格生成 UCF 点图路线（node add / edge add）。
不依赖车测，不修改场景；输出供人工复核后再写入地图 edit/output。"""
import argparse, json, math, os, struct, sys, time
from collections import defaultdict, deque

BIN='work/unity/input/rf205_mesh.bin'
POINTS='work/unity/input/map_points.json'

class Tri:
    __slots__=('a','b','c','xmin','xmax','zmin','zmax','ny','area','mat','floor')
    def __init__(self,a,b,c,mat,floor):
        self.a,self.b,self.c=a,b,c; self.mat=mat; self.floor=floor
        self.xmin=min(a[0],b[0],c[0]); self.xmax=max(a[0],b[0],c[0])
        self.zmin=min(a[2],b[2],c[2]); self.zmax=max(a[2],b[2],c[2])
        ux,uy,uz=b[0]-a[0],b[1]-a[1],b[2]-a[2]; vx,vy,vz=c[0]-a[0],c[1]-a[1],c[2]-a[2]
        nx=uy*vz-uz*vy; ny=uz*vx-ux*vz; nz=ux*vy-uy*vx; ln=math.sqrt(nx*nx+ny*ny+nz*nz)
        self.ny=abs(ny)/ln if ln>1e-12 else 0.0; self.area=ln/2

def load_mesh(root,BIN):
    path=os.path.join(root,BIN); b=open(path,'rb').read(); off=4
    if b[:4]!=b'RFM1': raise RuntimeError('not RFM1')
    n=struct.unpack_from('<I',b,off)[0]; off+=4
    tris=[]; names=[]
    for gi in range(n):
        ln=struct.unpack_from('<H',b,off)[0]; off+=2; name=b[off:off+ln].decode('utf-8'); off+=ln
        lt=struct.unpack_from('<H',b,off)[0]; off+=2; tex=b[off:off+lt].decode('utf-8'); off+=lt
        flags=struct.unpack_from('<B',b,off)[0]; off+=1
        nv=struct.unpack_from('<I',b,off)[0]; off+=4
        vals=struct.unpack_from('<%df'%(nv*5),b,off); off+=nv*20
        nt=struct.unpack_from('<I',b,off)[0]; off+=4
        idx=struct.unpack_from('<%dI'%(nt*3),b,off); off+=nt*12
        if flags & 1: continue
        names.append((name,flags,nt))
        V=[(vals[i*5],vals[i*5+1],vals[i*5+2]) for i in range(nv)]
        include = (not (flags & 8)) or name=='ALPHA'
        for k in range(nt):
            a,bb,c=V[idx[k*3]],V[idx[k*3+1]],V[idx[k*3+2]]
            t=Tri(a,bb,c,name,include)
            if include:
                tris.append(t)
    return tris,names

FLOOR_NY=0.58
BIN_W=4.0

def build_bins(tris):
    bins=defaultdict(list)
    for i,t in enumerate(tris):
        for gx in range(int(math.floor(t.xmin/BIN_W)),int(math.floor(t.xmax/BIN_W))+1):
            for gz in range(int(math.floor(t.zmin/BIN_W)),int(math.floor(t.zmax/BIN_W))+1):
                bins[(gx,gz)].append(i)
    return bins

def col_hits(tris,bins,px,pz):
    """返回该竖直线上所有三角面交点 [(y,ny,area,mat)]，按 y 合并 0.005m 内重复。"""
    raw=[]
    for ti in bins.get((int(math.floor(px/BIN_W)),int(math.floor(pz/BIN_W))),()):
        t=tris[ti]
        if px<t.xmin-1e-6 or px>t.xmax+1e-6 or pz<t.zmin-1e-6 or pz>t.zmax+1e-6: continue
        a,bb,c=t.a,t.b,t.c
        den=(bb[2]-c[2])*(a[0]-c[0])+(c[0]-bb[0])*(a[2]-c[2])
        if abs(den)<1e-10: continue
        u=((bb[2]-c[2])*(px-c[0])+(c[0]-bb[0])*(pz-c[2]))/den
        v=((c[2]-a[2])*(px-c[0])+(a[0]-c[0])*(pz-c[2]))/den
        w=1-u-v
        if min(u,v,w)>=-1e-6:
            raw.append((u*a[1]+v*bb[1]+w*c[1],t.ny,t.area,t.mat))
    raw.sort(key=lambda z:z[0]); out=[]
    for y,ny,area,mat in raw:
        if out and abs(y-out[-1][0])<0.012:
            if ny>out[-1][1]: out[-1]=(out[-1][0],ny,area,mat)
        else: out.append((y,ny,area,mat))
    return out

def seg_tri(p0,p1,a,b,c):
    """Möller–Trumbore，线段 t in (0,1) 相交返回 True。"""
    eps=1e-7
    d=(p1[0]-p0[0],p1[1]-p0[1],p1[2]-p0[2])
    e1=(b[0]-a[0],b[1]-a[1],b[2]-a[2]); e2=(c[0]-a[0],c[1]-a[1],c[2]-a[2])
    h=(d[1]*e2[2]-d[2]*e2[1],d[2]*e2[0]-d[0]*e2[2],d[0]*e2[1]-d[1]*e2[0])
    det=e1[0]*h[0]+e1[1]*h[1]+e1[2]*h[2]
    if abs(det)<eps: return False
    inv=1.0/det
    s=(p0[0]-a[0],p0[1]-a[1],p0[2]-a[2])
    u=(s[0]*h[0]+s[1]*h[1]+s[2]*h[2])*inv
    if u<-eps or u>1+eps: return False
    q=(s[1]*e1[2]-s[2]*e1[1],s[2]*e1[0]-s[0]*e1[2],s[0]*e1[1]-s[1]*e1[0])
    v=(d[0]*q[0]+d[1]*q[1]+d[2]*q[2])*inv
    if v<-eps or u+v>1+eps: return False
    t=(e2[0]*q[0]+e2[1]*q[1]+e2[2]*q[2])*inv
    return 0.025 < t < 0.975

def main():
    ap=argparse.ArgumentParser()
    ap.add_argument('--root',default=os.path.abspath(os.path.join(os.path.dirname(__file__),'..','..')))
    ap.add_argument('--out',required=True)
    ap.add_argument('--json',required=True)
    # 2026-12-20：人机到达半径 1.5 m、每 0.25~0.5 s 从最近节点重算路径。边长超过 3 m
    # 时半边长已大于到达半径，人机会在起点节点附近反复被拉回、绕圈。默认对齐原版运输船：
    # 2.0 m 网格、只连上下左右，边 2.0 m；--diagonals 仅保留给离线对照，不用于人机图。
    ap.add_argument('--spacing',type=float,default=2.0)
    ap.add_argument('--max-edge',type=float,default=2.5)
    ap.add_argument('--diagonals',action='store_true',help='额外连网格对角边（默认关闭；人机跟路图不要开）')
    ap.add_argument('--max-slope',type=float,default=0.60)
    ap.add_argument('--max-dy',type=float,default=1.55)
    ap.add_argument('--support-tol',type=float,default=0.42)
    ap.add_argument('--clearance',type=float,default=1.70)
    ap.add_argument('--no-spawns',action='store_true')
    args=ap.parse_args(); root=args.root; GS=args.spacing
    t0=time.time(); tris,names=load_mesh(root,BIN)
    print('floor tris',len(tris),'included names',len(names),'load+floor',round(time.time()-t0,2),'s')
    bins=build_bins(tris); print('bins',len(bins),'setup',round(time.time()-t0,2),'s')
    pts=json.load(open(os.path.join(root,POINTS),encoding='utf-8'))
    xmin=min(t.xmin for t in tris)-0.1; xmax=max(t.xmax for t in tris)+0.1
    zmin=min(t.zmin for t in tris)-0.1; zmax=max(t.zmax for t in tris)+0.1
    nx=int((xmax-xmin)/GS); nz=int((zmax-zmin)/GS)
    nodes=[]; bycol=defaultdict(list); hit_cache={}
    def get_hits(x,z):
        k=(round(x,3),round(z,3)); v=hit_cache.get(k)
        if v is None: v=col_hits(tris,bins,x,z); hit_cache[k]=v
        return v
    # 1) 2D 网格落点：每个可站表面层一个节点
    for ix in range(nx):
        x=xmin+(ix+0.5)*GS
        for iz in range(nz):
            z=zmin+(iz+0.5)*GS
            hs=get_hits(x,z)
            if not hs: continue
            cand=[]
            for y,ny,area,mat in hs:
                if ny<FLOOR_NY or y<0.35 or y>33.2: continue
                # 站立点净空：上方 0.25~clearance 内不得有楼板/屋檐/顶棚
                if any(y+0.25 < h[0] < y+args.clearance for h in hs): continue
                if cand and abs(y-cand[-1][0])<0.10: continue
                cand.append((y,mat))
            for y,mat in cand:
                nid=len(nodes); nodes.append({'x':x,'y':y+0.06,'z':z,'rawy':y,'ix':ix,'iz':iz,'mat':mat,'spawn':[]})
                bycol[(ix,iz)].append(nid)
    grid_n=len(nodes); print('grid',nx,nz,'grid nodes',grid_n,'t',round(time.time()-t0,2))
    # 2) 16 个源出生点脚下节点（源 DAT GameStartPoint，转 Unity 后脚下真实地面）
    spawn_nodes=[]; spawns=pts['spawn_points']
    if not args.no_spawns:
        for si,sp in enumerate(spawns):
            sx,sy,sz=sp['position']; hs=get_hits(sx,sz)
            fl=[h for h in hs if h[1]>=FLOOR_NY and h[2]>=0.025 and h[0]<sy-0.35]
            if not fl:
                print('WARN spawn no floor below',si,sx,sy,sz); spawn_nodes.append(None); continue
            y=max(h[0] for h in fl)
            # 已有近邻则直接复用
            found=None
            for nid,n in enumerate(nodes):
                if abs(n['x']-sx)<=1.2 and abs(n['z']-sz)<=1.2 and abs(n['rawy']-y)<=0.55: found=nid; break
            if found is None:
                if any(y+0.25<h[0]<y+args.clearance for h in hs): print('WARN spawn headroom',si)
                found=len(nodes); nodes.append({'x':sx,'y':y+0.06,'z':sz,'rawy':y,'ix':-1,'iz':-1,'mat':'SPAWN','spawn':[si]})
            else: nodes[found]['spawn'].append(si)
            spawn_nodes.append(found)
        print('spawn nodes',spawn_nodes)
    N0=len(nodes)
    # 3) 相邻列候选对 + 视线/落脚检查
    adj=defaultdict(set); edge_info={}
    def try_edge(ia,ib,info=''):
        if ia==ib: return False
        key=(ia,ib) if ia<ib else (ib,ia)
        if key in edge_info: return edge_info[key]
        A=nodes[ia]; B=nodes[ib]; dx=B['x']-A['x']; dz=B['z']-A['z']; dh=math.hypot(dx,dz); dy=B['y']-A['y']
        ok=False
        if 0.35<=dh<=args.max_edge and abs(dy)<=min(args.max_dy,max(0.48,args.max_slope*dh)):
            ok=True
            # 垂直净空/落脚连续性检查
            steps=max(2,int(math.ceil(dh/0.55)))
            tol=args.support_tol*(1.0+0.10*dh)
            for k in range(1,steps):
                tt=k/steps; px=A['x']+dx*tt; pz=A['z']+dz*tt; ey=A['y']+(B['y']-A['y'])*tt
                hs=get_hits(px,pz)
                if not any(abs(h[0]-ey)<=tol for h in hs): ok=False; break
                if any(ey+0.38 < h[0] < ey+args.clearance-0.05 for h in hs): ok=False; break
            # 人形高度撞墙检查（脚上 0.55m 与 1.15m 两条直线）
            if ok:
                for lift in (0.55,1.15):
                    p0=(A['x'],A['y']+lift,A['z']); p1=(B['x'],B['y']+lift,B['z'])
                    xlo=min(p0[0],p1[0]); xhi=max(p0[0],p1[0]); zlo=min(p0[2],p1[2]); zhi=max(p0[2],p1[2])
                    seen=set()
                    for gx in range(int(math.floor(xlo/BIN_W)),int(math.floor(xhi/BIN_W))+1):
                        for gz in range(int(math.floor(zlo/BIN_W)),int(math.floor(zhi/BIN_W))+1):
                            for ti in bins.get((gx,gz),()):
                                if ti in seen: continue
                                seen.add(ti); t=tris[ti]
                                if seg_tri(p0,p1,t.a,t.b,t.c): ok=False; break
                            if not ok: break
                        if not ok: break
                    if not ok: break
        edge_info[key]=ok
        if ok: adj[ia].add(ib); adj[ib].add(ia)
        return ok
    checked=0; made=0
    # 3a 网格节点的 4 邻域（默认）；--diagonals 才加 8 邻域的两条斜向候选
    grid_dirs=[(1,0),(0,1)] + ([(1,1),(1,-1)] if args.diagonals else [])
    for (ix,iz),ids in bycol.items():
        for ia in ids:
            for dix,diz in grid_dirs:
                for ib in bycol.get((ix+dix,iz+diz),()):
                    checked+=1
                    if try_edge(ia,ib,'grid'): made+=1
    # 3b 网格节点补桥：若节点无邻边或需要跨越一格空隙，检查近邻（按3m分桶）
    BUCKET=3.0; buckets=defaultdict(list)
    for i,n in enumerate(nodes):
        buckets[(int(math.floor(n['x']/BUCKET)),int(math.floor(n['z']/BUCKET)))].append(i)
    def nb_candidates(i,r=2):
        n=nodes[i]; bx=int(math.floor(n['x']/BUCKET)); bz=int(math.floor(n['z']/BUCKET)); out=[]
        for dxb in range(-r,r+1):
            for dzb in range(-r,r+1):
                for j in buckets.get((bx+dxb,bz+dzb),()):
                    if j==i: continue
                    dx=nodes[j]['x']-n['x']; dz=nodes[j]['z']-n['z']; dh=math.hypot(dx,dz)
                    if dh<=args.max_edge: out.append((dh,j))
        out.sort(); return [j for _,j in out]
    # 对边界/孤立/出生点补桥：仅当候选与原邻域列差超过1或在出生点，或度<2
    for i in range(N0):
        if i>=grid_n or len(adj[i])<2 or nodes[i]['spawn']:
            for j in nb_candidates(i):
                if j in adj[i]: continue
                # 避免跨越几何上不相关的对角远邻：距离限制 < max_edge，由 try_edge 把关
                checked+=1
                if try_edge(i,j,'bridge'): made+=1
    # 确保所有节点都有机会连到附近（去孤点用）
    for i in range(grid_n):
        if not adj[i]:
            for j in nb_candidates(i):
                checked+=1
                if try_edge(i,j,'island'): made+=1
    print('edges checked',checked,'made',made,'t',round(time.time()-t0,2))
    # 4) 连通分量：找含出生点的分量
    comp={}; comps=[]
    for i in range(len(nodes)):
        if i in comp: continue
        cid=len(comps); q=deque([i]); comp[i]=cid; mem=[]
        while q:
            u=q.popleft(); mem.append(u)
            for v in adj[u]:
                if v not in comp: comp[v]=cid; q.append(v)
        comps.append(mem)
    spawn_comp={comp[s] for s in spawn_nodes if s is not None}
    print('components',len(comps),'sizes top',sorted([len(c) for c in comps],reverse=True)[:15])
    print('spawn components',[(c,len(comps[c]),[i for i,s in enumerate(spawn_nodes) if s is not None and comp[s]==c]) for c in sorted(spawn_comp)])
    # 5) 仅保留含出生点的最大连通分量（默认）；统计
    cid_main=max(comps,key=len); cid_main=comp[next(s for s in spawn_nodes if s is not None)] if False else cid_main
    # 如果最大分量不含全部出生点，报告；先保留含最多出生点的最大分量
    sc_counts=[(sum(1 for s in spawn_nodes if s is not None and comp[s]==c),len(comps[c]),c) for c in spawn_comp]
    sc_counts.sort(reverse=True)
    keep_c=sc_counts[0][2] if sc_counts else cid_main
    kept=comps[keep_c]; remap={old:new for new,old in enumerate(kept)}
    deg=defaultdict(int)
    for ia in kept:
        for ib in adj[ia]:
            if ib in remap: deg[ia]+=1
    meta={'params':vars(args),'grid':[nx,nz],'grid_nodes':grid_n,'total_nodes_before_prune':len(nodes),'kept':len(kept),'components':[len(c) for c in sorted(comps,key=len,reverse=True)],'spawn':[{'index':i,'node':remap.get(s),'raw':spawns[i]} for i,s in enumerate(spawn_nodes)],'nodes':[dict(nodes[old],new=remap[old],degree=deg[old],old=old) for old in kept]}
    edges=[]
    for ia in kept:
        for ib in sorted(adj[ia]):
            if ib in remap and ia<ib: edges.append([remap[ia],remap[ib]])
    meta['edge_count']=len(edges); meta['edges']=edges
    jp=os.path.join(root,args.json); os.makedirs(os.path.dirname(jp),exist_ok=True)
    with open(jp,'w',encoding='utf-8') as f: json.dump(meta,f,ensure_ascii=False,indent=1)
    # 输出 UCF 文本
    lines=['# ucf-navedit v1 fp=n0-0000000000000205','grow']
    for old in kept:
        n=nodes[old]; lines.append('node add %.3f %.3f %.3f'%(n['x'],n['y'],n['z']))
    for a,b in edges:
        na=nodes[kept[a]]; nb=nodes[kept[b]]; lines.append('edge add %.3f %.3f %.3f %.3f %.3f %.3f'%(na['x'],na['y'],na['z'],nb['x'],nb['y'],nb['z']))
    out=os.path.join(root,args.out); os.makedirs(os.path.dirname(out),exist_ok=True); open(out,'w',encoding='utf-8',newline='\n').write('\n'.join(lines)+'\n')
    print('OUT',out,'nodes',len(kept),'edges',len(edges),'degree min/max',min(deg.values()) if deg else 0,max(deg.values()) if deg else 0)
    print('spawns',meta['spawn'])
if __name__=='__main__': main()
