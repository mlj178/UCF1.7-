import UnityPy, sys, struct, binascii
sys.stdout.reconfigure(encoding="utf-8")
D=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data"
e=UnityPy.load(D+r"\resources.assets")
for pid in [85043]:
    o=[x for x in e.objects if x.path_id==pid][0]
    raw=o.get_raw_data(); h=o.parse_monobehaviour_head(); hdr=32+((len(h.m_Name)+3)//4*4) if h.m_Name else 32
    print("pid",pid,"len",len(raw),"name",repr(h.m_Name),"header",hdr,"script",h.m_Script.m_PathID)
    b=raw[hdr:]
    for i in range(0,min(len(b),260),4):
        chunk=b[i:i+4]; u=struct.unpack("<I",chunk)[0]; f=struct.unpack("<f",chunk)[0]
        asc="".join(chr(c) if 32<=c<127 else "." for c in chunk)
        print(f"{i:4} {chunk.hex(' ')} u={u:<11} f={f:<12.5g} {asc}")