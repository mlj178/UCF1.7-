import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
rows=list(csv.DictReader(open(D/"heroes_catalog.csv",encoding="utf-8-sig")))
for r in rows: print(r["kind"],r["enumName"],"zh",r["zh_label"],"female",r["female"],"ranged",r["ranged"],"altRanged",r["alternateRanged"],"sniper",r["sniper"],"magic",r["magic"],"dmg",r["damage_profile"],r["heavyDamage_profile"],"gun",r["gunDamage_profile"],"int",round(float(r["fireInterval"]),3),"cap",r["capacity"],"pellets",r["pellets"],"rate",round(float(r["normalRate"]),2),round(float(r["heavyRate"]),2),"cd",r["cooldown_profile"],"HP",r["effective_HP_default_originalRules"],"wpn",r["weapon_SO"],"alt",r["alternateWeapon_SO"])
print("--- weapons summary ---")
w=list(csv.DictReader(open(D/"weapons_all_resources.csv",encoding="utf-8-sig")))
for r in w: print(r["path_id"],r["display_name"],"|",r["category"],"|",r["shoot_style"],r["shoot_method"],"| dmg",r["damage_per_bullet"],"melee",r["damage_per_hit"],"mag",r["magazine_size"],"burst",r["bullets_per_fire"],"range",r["bullet_range"],"rate",round(float(r["fire_rate"]),3),"reload",r["reload_time"],"spread",r["spread_amount"],"pen",r["penetration_amount"],"icon",r["icon"],"special",r["special_kind"])