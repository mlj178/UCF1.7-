import sys,struct,binascii
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")
from unity_raw import *
b=raw_obj(85337); r=R(b); n=r.i32(); print("n",n); start=r.p
def mark(k): print(f" {k:<20} -> p={r.p}")
print("kind",r.i32()); mark("kind")
for k in ["label","source","pose","attackSuffix","skillClip","skillHint"]: print(k,repr(r.string())); mark(k)
for k in ["body","hands","held","sentry","arms","armMaterial","handMaterial","projectileSound","impactSound","utilitySound"]: print(k,pptr_str(r.pptr())); mark(k)
print("swings",r.pptrarr()); mark("swings")
for k in ["normalRate","heavyRate","damage","heavyDamage","cooldown"]: print(k,r.f32()); mark(k)
print("altHands",r.pptrarr()); mark("altHands")
print("altHeld",r.pptrarr()); mark("altHeld")
for k in ["skillHands","utilityHands","skillHeld","utilityHeld","projectileModel"]: print(k,pptr_str(r.pptr())); mark(k)
print("alternatePose",repr(r.string())); mark("altPose")
print("next bytes at",r.p,":",b[r.p:r.p+64].hex(" "))
for i in range(0,64,4):
    ch=b[r.p+i:r.p+i+4]; print("   +",i,ch.hex(" "),struct.unpack("<I",ch)[0],struct.unpack("<f",ch)[0])