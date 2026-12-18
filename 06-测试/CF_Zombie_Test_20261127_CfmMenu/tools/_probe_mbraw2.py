import UnityPy, sys, struct, binascii
sys.stdout.reconfigure(encoding="utf-8")
p=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data\resources.assets"
e=UnityPy.load(p)
for o in e.objects:
    if o.type.name=="MonoBehaviour" and o.byte_size>200:
        raw=o.get_raw_data(); h=o.parse_monobehaviour_head()
        print("name len",len(h.m_Name),"text",h.m_Name)
        for off in range(0,140,4):
            b=raw[off:off+4]; print(f"{off:3} {b.hex(' ')} u32={struct.unpack('<I',b)[0]:>10} f={struct.unpack('<f',b)[0]!r}")
        break
for name in ["CFWeaponMotion","CFSourceNode","CFSourceAnimation","CFSourceChannel"]:
    print("====",name)
    import pathlib
    q=pathlib.Path(r"D:\trae_project\ucf1.7-modifier\06-测试\CF_Zombie_Test_20261127_CfmMenu\evidence\decompiled\Assembly-CSharp")/name
    for pp in q.parent.glob(name+".cs"): print(pp.read_text(encoding="utf-8"))