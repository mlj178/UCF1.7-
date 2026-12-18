import json,sys,csv
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
DOC=Path(__file__).resolve().parent.parent; D=DOC/"data"
# all weapons actual resources.assets via object index
rows=list(csv.DictReader(open(D/"unity_object_index.csv",encoding="utf-8-sig")))
ws={int(r["path_id"]):r for r in rows if r["source_file"]=="resources.assets" and r["type"]=="MonoBehaviour" and r["script_class"]=="cowsins.Weapon_SO"}
print("resources Weapon_SO",len(ws))
for pid,r in sorted(ws.items()):
    f=D/"mb_dump"/"Weapon_SO"/f"{pid}.json"
    if not f.exists(): print(pid,"MISSING"); continue
    d=json.loads(f.read_text(encoding="utf-8"))
    wid=d.get("weaponObject") or {}
    wname=""
    if wid.get("path_id"):
        wi=D/"mb_dump"/"WeaponIdentification"/f"{wid['path_id']}.json"
        if wi.exists():
            x=json.loads(wi.read_text(encoding="utf-8")); wname=(x.get("m_GameObject") or {}).get("name","")
    print(f"{pid} | m_Name={d.get('m_Name')} | _name={d.get('_name')} | desc={d.get('description')} | dmg={d.get('damagePerBullet')} melee={d.get('damagePerHit')} mag={d.get('magazineSize')} fire={d.get('fireRate')} style={d.get('shootStyle')} method={d.get('shootMethod')} preset={d.get('presetName')} icon={(d.get('icon') or {}).get('name')} wobj={wname}")
print("=== CFArsenalCatalog ===")
a=json.loads(next((D/"mb_dump"/"CFArsenalCatalog").glob("*.json")).read_text(encoding="utf-8"))
for i,e in enumerate(a["entries"]): print(i,e["name"],"|",e["category"],"|",e["weapon"]["path_id"],"|",e["evidence"])