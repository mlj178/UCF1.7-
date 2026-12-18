#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Minimal reader for Unity 6 Mono serialized fields (schema-driven, read-only)."""
import struct, io, json, csv
from pathlib import Path
import UnityPy
GAME = Path(r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu")
DATA_DIR = GAME / "CrossFire_Data"
DOC = Path(__file__).resolve().parent.parent
DATA = DOC / "data"

class R:
    def __init__(self, b): self.b=b; self.p=0
    def i32(self): v=struct.unpack_from("<i",self.b,self.p)[0]; self.p+=4; return v
    def u32(self): v=struct.unpack_from("<I",self.b,self.p)[0]; self.p+=4; return v
    def i64(self): v=struct.unpack_from("<q",self.b,self.p)[0]; self.p+=8; return v
    def f32(self): v=struct.unpack_from("<f",self.b,self.p)[0]; self.p+=4; return v
    def boolean(self):
        # Unity bool fields are 1 byte and are followed by natural alignment of next member; handled by caller if needed
        v=struct.unpack_from("<I",self.b,self.p)[0]!=0; self.p+=4; return v
    def align(self,n=4): self.p=(self.p+n-1)//n*n
    def string(self):
        n=self.i32()
        if n<0 or self.p+n>len(self.b): raise ValueError(f"bad string len {n} at {self.p-4}")
        s=self.b[self.p:self.p+n].decode("utf-8",errors="replace"); self.p+=n; self.align(4); return s
    def sarr(self):
        n=self.i32(); return [self.string() for _ in range(n)]
    def pptr(self):
        fid=self.i32(); pid=self.i64(); return (fid,pid)
    def pptrarr(self):
        n=self.i32(); return [self.pptr() for _ in range(n)]
    def iarr(self):
        n=self.i32(); return [self.i32() for _ in range(n)]
    def farr(self):
        n=self.i32(); return [self.f32() for _ in range(n)]
    def barr(self):
        n=self.i32(); return bytes(self.take(n))
    def take(self,n): v=self.b[self.p:self.p+n]; self.p+=n; return v
    def vec3(self): return [self.f32() for _ in range(3)]
    def vec2(self): return [self.f32() for _ in range(2)]
    def color(self): return [self.f32() for _ in range(4)]
    def rest(self): return len(self.b)-self.p

_env=None; _by_pid=None
def res_objects():
    global _env,_by_pid
    if _env is None:
        _env=UnityPy.load(str(DATA_DIR/"resources.assets"))
        _by_pid={o.path_id:o for o in _env.objects}
    return _env,_by_pid
def raw_obj(pid, fname="resources.assets"):
    global _env,_by_pid
    if fname=="resources.assets":
        _,m=res_objects(); o=m[pid]
    else:
        e=UnityPy.load(str(DATA_DIR/fname)); o=[x for x in e.objects if x.path_id==pid][0]
    raw=o.get_raw_data(); h=o.parse_monobehaviour_head(); name=h.m_Name or ""
    nb=name.encode("utf-8"); hdr=32+((len(nb)+3)//4*4) if nb else 32
    return raw[hdr:]

_idx=None
def index():
    global _idx
    if _idx is None:
        _idx={}
        with open(DATA/"unity_object_index.csv",encoding="utf-8-sig") as f:
            for r in csv.DictReader(f): _idx[r["source_file"]+"#"+r["path_id"]]=r
    return _idx
def pptr_str(p, src="resources.assets"):
    fid,pid=p
    if pid==0: return ""
    r=index().get(f"{src}#{pid}")
    if not r: return f"({fid},{pid})"
    tn=r["type"]; nm=r["name"]
    if tn=="MonoBehaviour": nm=r["script_class"]
    elif not nm: nm="?"
    return f"{tn}:{nm}#{pid}"
def dump_json(obj, outname):
    (DATA/outname).write_text(json.dumps(obj,ensure_ascii=False,indent=1),encoding="utf-8")