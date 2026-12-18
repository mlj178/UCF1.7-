import csv,sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
D=Path(__file__).resolve().parent.parent/"data"
w=list(csv.DictReader(open(D/"weapons_all_resources.csv",encoding="utf-8-sig")))
print("cols",list(w[0].keys()))
for r in w:
    print(r["path_id"],r["display_name"],"|",r["category"],"|",r["shoot_style"],r["shoot_method"],"| fire_rate",r["fire_rate"],"dmg",r["damage_per_bullet"],"melee",r["damage_per_hit"],"mag",r["magazine_size"],"burst",r["bullets_per_fire"],"range",r["bullet_range"],"reload",r["reload_time"],"icon",r["icon"],"special",r["special_kind"],"weaponObj",r["weapon_object_name"],"world",r["world_model"],"audio",r["arrow_audio_shooting_count"],r["arrow_audio_fields"])