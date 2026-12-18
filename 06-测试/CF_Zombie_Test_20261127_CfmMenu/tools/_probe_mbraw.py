import UnityPy, sys, binascii
sys.stdout.reconfigure(encoding="utf-8")
p=r"D:\BaiduNetdiskDownload\CF_Zombie_Test_20261127_CfmMenu\CF_Zombie_Test_20261127_CfmMenu\CrossFire_Data\resources.assets"
e=UnityPy.load(p)
n=0
for o in e.objects:
    if o.type.name=="MonoBehaviour" and o.byte_size>200:
        h=o.parse_monobehaviour_head(); pos=o.Position; raw=o.get_raw_data();
        print("pid",o.path_id,"size",o.byte_size,"pos_after_head",pos,"rel",pos-o.byte_start,"name",h.m_Name[:16],"script",h.m_Script.m_PathID)
        print(" first128",binascii.hexlify(raw[:128],sep=b" ").decode()[:400])
        n+=1
        if n>=4: break